using SurvivalGame.Combat;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace SurvivalGame.AI
{
    /// <summary>
    /// Dresses a mob's gray-box body as its creature, on the same CC0 mannequin the players wear
    /// (<see cref="MannequinTools.ModelPath"/>): Spartoi (bone-white warriors sprung from dragon's teeth, bronze helmet
    /// and sword), Hoplite (bone, crested Corinthian helmet, spear; the shield stays), Harpy (dusky violet with beating
    /// wings, airborne pose), Minotaur (dark hide, bull's head with horns, a great double axe) and Satyr (goat-legged,
    /// small horns, pointed ears, neutral). Hostile mobs carry red-orange glowing eyes (ART_DIRECTION.md).
    /// Looks only, every computer: the mob's own pose code (<see cref="MobVisuals"/>, <see cref="BossVisuals"/>) still
    /// leans, swings and tips the "Model", which carries this body; the right hand follows the "Arm" (the swing), and
    /// hitboxes are the mob's collider as before. Walking plays the library's walk and jog clips at the mob's speed.
    /// Placeholders `mob_spartoi`, `mob_hoplite`, `mob_harpy`, `mob_minotaur`, `mob_satyr`, `anim_mob_set`.
    /// </summary>
    [DefaultExecutionOrder(160)]
    public class MobLook : MonoBehaviour
    {
        private const int Idle = 0;
        private const int Walk = 1;
        private const int Jog = 2;
        private const int Air = 3;
        private const int Death = 4;
        private const float DeathBlend = 0.15f;
        private const float WalkClipSpeed = 1.4f;
        private const float JogClipSpeed = 3.4f;

        private static readonly Color Bone = new Color(0.9f, 0.87f, 0.79f);
        private static readonly Color BoneJoint = new Color(0.6f, 0.55f, 0.47f);
        private static readonly Color Bronze = new Color(0.78f, 0.55f, 0.25f);
        private static readonly Color Crest = new Color(0.78f, 0.13f, 0.1f);
        private static readonly Color EyeGlow = new Color(1f, 0.35f, 0.12f);

        private Transform _model;
        private Transform _arm;
        private Transform _root;
        private Transform _handR;
        private Transform _upperArmR;
        private Transform _lowerArmR;
        private Vector3 _gripLocal;
        private Transform[] _wings;
        private Quaternion[] _wingRest;
        private PlayableGraph _graph;
        private AnimationMixerPlayable _mixer;
        private readonly AnimationClipPlayable[] _clips = new AnimationClipPlayable[5];
        private readonly float[] _lengths = new float[5];
        private Health _health;
        private float _deadTime;
        private bool _hasDeathClip;
        private bool _carrying;
        private Quaternion _armInHand;
        private Vector3 _armInHandPosition;
        private Vector3 _lastPosition;
        private float _speed;
        private float _scale = 1f;
        private string _kind;
        private bool _ready;

        private void Start()
        {
            if (!enabled || Application.isBatchMode || !MannequinTools.Enabled)
            {
                enabled = false;
                return;
            }

            _ready = Build();
            if (!_ready)
            {
                if (_root != null)
                {
                    Destroy(_root.gameObject);
                }

                enabled = false;
            }
        }

        /// <summary>True when this creature falls with the library's death animation (so the old tip-over is skipped).</summary>
        public bool PlaysDeath => _ready && _hasDeathClip;

        /// <summary>The creature body's root (null until built, or when it could not be).</summary>
        public Transform Root => _ready ? _root : null;

        /// <summary>Takes the creature body away for good (the silver stag borrows a Harpy and draws its own body).</summary>
        public void Remove()
        {
            _ready = false;
            if (_root != null)
            {
                Destroy(_root.gameObject);
                _root = null;
            }

            enabled = false;
        }

        private void OnDestroy()
        {
            if (_graph.IsValid())
            {
                _graph.Destroy();
            }
        }

        private static string KindOf(string name)
        {
            return name.Contains("Hoplite") ? "hoplite" : name.Contains("Harpy") ? "harpy" :
                name.Contains("Minotaur") ? "minotaur" : name.Contains("Satyr") ? "satyr" :
                name.Contains("Spartoi") ? "spartoi" : null;
        }

        private bool Build()
        {
            _kind = KindOf(name);
            _model = transform.Find("Model");
            GameObject prefab = Resources.Load<GameObject>(MannequinTools.ModelPath);
            if (_kind == null || _model == null || prefab == null)
            {
                return false;
            }

            _arm = MannequinTools.FindIn(_model, "Arm");
            float height = Height();

            _root = Instantiate(prefab, _model, false).transform;
            _root.name = "Creature Body";
            _root.localPosition = Vector3.zero;
            MannequinTools.SetLayer(_root, _model.gameObject.layer);
            Transform toeL = Find("ball_l");
            Transform footL = Find("foot_l");
            Transform head = Find("Head");
            Transform neck = Find("neck_01");
            Transform chest = Find("spine_03");
            _upperArmR = Find("upperarm_r");
            _lowerArmR = Find("lowerarm_r");
            _handR = Find("hand_r");
            if (toeL == null || footL == null || head == null || neck == null || chest == null || _handR == null ||
                _upperArmR == null || _lowerArmR == null)
            {
                return false;
            }

            if (_model.InverseTransformDirection(toeL.position - footL.position).z < 0f)
            {
                _root.localRotation = Quaternion.Euler(0f, 180f, 0f) * _root.localRotation;
            }

            // The top of the head (the head bone plus a skull) meets the mob's height.
            float top = _model.InverseTransformPoint(head.position).y + 0.2f;
            _scale = height / Mathf.Max(0.5f, top);
            _root.localScale *= _scale;

            HideBoxes();
            Restyle();
            Dress(head, neck, chest);
            if (!BuildGraph())
            {
                return false;
            }

            _lastPosition = transform.position;
            return true;
        }

        // As tall as the gray-box body it replaces (its top over the feet), so it fits the hitbox it always had.
        private float Height()
        {
            float top = 0f;
            foreach (Renderer part in _model.GetComponentsInChildren<Renderer>(true))
            {
                if (!part.enabled || part is ParticleSystemRenderer || part.GetComponentInParent<Canvas>() != null)
                {
                    continue;
                }

                Bounds bounds = part.bounds;
                top = Mathf.Max(top, bounds.max.y - _model.position.y);
            }

            if (top < 0.5f)
            {
                CapsuleCollider capsule = GetComponent<CapsuleCollider>();
                top = capsule != null ? capsule.height : 2f;
            }

            // In the model's own units (the Minotaur's model is drawn 1.9 times larger).
            top /= Mathf.Max(0.01f, _model.lossyScale.y);
            return _kind == "harpy" ? top * 0.9f : top;
        }

        // The gray-box parts go (the shield stays: it is the Hoplite's, and it blocks).
        private void HideBoxes()
        {
            foreach (Renderer part in _model.GetComponentsInChildren<Renderer>(true))
            {
                if (part.transform.IsChildOf(_root) || part.name.StartsWith("Shield"))
                {
                    continue;
                }

                part.enabled = false;
            }
        }

        private void Restyle()
        {
            Color skin;
            Color joint;
            switch (_kind)
            {
                case "harpy":
                    skin = new Color(0.5f, 0.38f, 0.58f);
                    joint = new Color(0.86f, 0.7f, 0.3f);
                    break;
                case "minotaur":
                    skin = new Color(0.38f, 0.25f, 0.18f);
                    joint = new Color(0.24f, 0.16f, 0.11f);
                    break;
                case "satyr":
                    skin = new Color(0.84f, 0.64f, 0.48f);
                    joint = new Color(0.42f, 0.28f, 0.17f);
                    break;
                default:
                    skin = Bone;
                    joint = BoneJoint;
                    break;
            }

            Material skinMaterial = SurvivalGame.World.StylizedShader.Make(skin, _kind + " skin");
            Material jointMaterial = SurvivalGame.World.StylizedShader.Make(joint, _kind + " joints");
            foreach (SkinnedMeshRenderer mesh in _root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                Material[] materials = mesh.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    bool isJoint = materials[i] != null && materials[i].name.Contains("Joint");
                    materials[i] = isJoint ? jointMaterial : skinMaterial;
                }

                mesh.sharedMaterials = materials;
            }
        }

        // ---------- Dressing (built in the bind pose, so model axes are the bones' world axes) ----------

        private void Dress(Transform head, Transform neck, Transform chest)
        {
            Vector3 up = _model.up;
            Vector3 forward = _model.forward;
            // Dress parts are sized in world meters: the body's scale times the model's own.
            float s = _scale * _model.lossyScale.y;
            Vector3 skull = head.position + up * (0.1f * s);

            switch (_kind)
            {
                case "spartoi":
                    Eyes(head, skull, s, true);
                    Helmet(head, skull, s, false);
                    Weapon(s, false);
                    break;
                case "hoplite":
                    Eyes(head, skull, s, true);
                    Helmet(head, skull, s, true);
                    Weapon(s, true);
                    break;
                case "harpy":
                    Eyes(head, skull, s, true);
                    Wings(chest, s);
                    Grip(0.5f);
                    break;
                case "minotaur":
                    // The mannequin's head folds away inside a bull's head built on the neck.
                    head.localScale = Vector3.one * 0.001f;
                    BullHead(neck, neck.position + up * (0.22f * s) + forward * (0.04f * s), s);
                    Labrys(s);
                    break;
                case "satyr":
                    Eyes(head, skull, s, false);
                    Transform horns = Holder(head, skull);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        Part(horns, PrimitiveType.Capsule, new Vector3(side * 0.07f, 0.1f, -0.02f) * s, Quaternion.Euler(-25f, 0f, side * -25f),
                            new Vector3(0.035f, 0.07f, 0.035f) * s, new Color(0.35f, 0.27f, 0.2f));
                        Part(horns, PrimitiveType.Cube, new Vector3(side * 0.11f, 0.02f, -0.01f) * s, Quaternion.Euler(0f, 0f, side * -50f),
                            new Vector3(0.09f, 0.03f, 0.02f) * s, new Color(0.8f, 0.6f, 0.45f));
                    }

                    break;
            }
        }

        private void Eyes(Transform head, Vector3 skull, float s, bool glow)
        {
            Transform eyes = Holder(head, skull);
            Color color = glow ? EyeGlow : new Color(0.12f, 0.09f, 0.07f);
            for (int side = -1; side <= 1; side += 2)
            {
                Renderer eye = Part(eyes, PrimitiveType.Sphere, new Vector3(side * 0.04f, 0.01f, 0.1f) * s, Quaternion.identity,
                    new Vector3(0.03f, 0.028f, 0.02f) * s, color);
                if (glow)
                {
                    eye.material = new Material(eye.sharedMaterial);
                    SurvivalGame.World.GlowMaterial.Apply(eye.material, EyeGlow * 3f);
                }
            }
        }

        private void Helmet(Transform head, Vector3 skull, float s, bool full)
        {
            Transform helmet = Holder(head, skull);
            Part(helmet, PrimitiveType.Sphere, new Vector3(0f, 0.035f, -0.01f) * s, Quaternion.identity,
                new Vector3(0.25f, 0.2f, 0.27f) * s, Bronze);
            // The horsehair crest, front to back.
            Part(helmet, PrimitiveType.Cube, new Vector3(0f, 0.16f, -0.02f) * s, Quaternion.identity,
                new Vector3(0.035f, full ? 0.11f : 0.07f, full ? 0.3f : 0.2f) * s, Crest);
            if (full)
            {
                // Cheek guards and a nose guard (Corinthian).
                for (int side = -1; side <= 1; side += 2)
                {
                    Part(helmet, PrimitiveType.Cube, new Vector3(side * 0.085f, -0.06f, 0.06f) * s, Quaternion.Euler(0f, side * 20f, 0f),
                        new Vector3(0.03f, 0.1f, 0.08f) * s, Bronze);
                }

                Part(helmet, PrimitiveType.Cube, new Vector3(0f, -0.02f, 0.125f) * s, Quaternion.identity,
                    new Vector3(0.025f, 0.08f, 0.02f) * s, Bronze);
            }
        }

        private void BullHead(Transform neck, Vector3 center, float s)
        {
            Transform bull = Holder(neck, center);
            Color hide = new Color(0.3f, 0.2f, 0.14f);
            Color horn = new Color(0.92f, 0.86f, 0.72f);
            Part(bull, PrimitiveType.Sphere, Vector3.zero, Quaternion.identity, new Vector3(0.3f, 0.3f, 0.32f) * s, hide);
            Part(bull, PrimitiveType.Sphere, new Vector3(0f, -0.06f, 0.16f) * s, Quaternion.identity,
                new Vector3(0.2f, 0.15f, 0.18f) * s, new Color(0.45f, 0.32f, 0.25f));
            // A brass nose ring.
            Part(bull, PrimitiveType.Cylinder, new Vector3(0f, -0.11f, 0.24f) * s, Quaternion.Euler(90f, 0f, 0f),
                new Vector3(0.06f, 0.006f, 0.06f) * s, Bronze);
            for (int side = -1; side <= 1; side += 2)
            {
                // Horns: out to the side, then up and forward.
                Part(bull, PrimitiveType.Capsule, new Vector3(side * 0.22f, 0.1f, 0f) * s, Quaternion.Euler(0f, 0f, side * 70f),
                    new Vector3(0.06f, 0.11f, 0.06f) * s, horn);
                Part(bull, PrimitiveType.Capsule, new Vector3(side * 0.33f, 0.21f, 0.04f) * s, Quaternion.Euler(20f, 0f, side * 15f),
                    new Vector3(0.045f, 0.09f, 0.045f) * s, horn);
                Part(bull, PrimitiveType.Sphere, new Vector3(side * 0.17f, 0.06f, -0.02f) * s, Quaternion.identity,
                    new Vector3(0.05f, 0.09f, 0.03f) * s, hide);
                Renderer eye = Part(bull, PrimitiveType.Sphere, new Vector3(side * 0.08f, 0.04f, 0.13f) * s, Quaternion.identity,
                    new Vector3(0.04f, 0.035f, 0.02f) * s, EyeGlow);
                eye.material = new Material(eye.sharedMaterial);
                SurvivalGame.World.GlowMaterial.Apply(eye.material, EyeGlow * 3f);
            }
        }

        // A weapon along the mob's swing arm, gripped by the right hand partway out.
        private void Weapon(float s, bool spear)
        {
            if (!Grip(spear ? 0.35f : 0.42f))
            {
                return;
            }

            Vector3 along = _gripLocal.normalized;
            Quaternion facing = Quaternion.LookRotation(along);
            Transform weapon = new GameObject("Weapon").transform;
            weapon.SetParent(_arm, false);
            weapon.localPosition = _gripLocal;
            weapon.localRotation = facing;
            Vector3 lossy = _arm.lossyScale;
            weapon.localScale = new Vector3(1f / Mathf.Max(0.01f, lossy.x), 1f / Mathf.Max(0.01f, lossy.y), 1f / Mathf.Max(0.01f, lossy.z));
            if (spear)
            {
                Part(weapon, PrimitiveType.Cylinder, new Vector3(0f, 0f, 0.55f), Quaternion.Euler(90f, 0f, 0f),
                    new Vector3(0.05f, 1.1f, 0.05f), new Color(0.45f, 0.3f, 0.18f));
                Part(weapon, PrimitiveType.Cube, new Vector3(0f, 0f, 1.75f), Quaternion.Euler(0f, 0f, 45f),
                    new Vector3(0.1f, 0.1f, 0.3f), Bronze);
            }
            else
            {
                Part(weapon, PrimitiveType.Cube, new Vector3(0f, 0f, 0.42f), Quaternion.identity, new Vector3(0.08f, 0.02f, 0.72f), Bronze);
                Part(weapon, PrimitiveType.Cube, new Vector3(0f, 0f, 0.05f), Quaternion.identity, new Vector3(0.22f, 0.04f, 0.04f), Bronze * 0.8f);
            }
        }

        private void Labrys(float s)
        {
            if (!Grip(0.3f))
            {
                return;
            }

            Transform axe = new GameObject("Labrys").transform;
            axe.SetParent(_arm, false);
            axe.localPosition = _gripLocal;
            axe.localRotation = Quaternion.LookRotation(_gripLocal.normalized);
            Vector3 lossy = _arm.lossyScale;
            axe.localScale = new Vector3(1f / Mathf.Max(0.01f, lossy.x), 1f / Mathf.Max(0.01f, lossy.y), 1f / Mathf.Max(0.01f, lossy.z));
            float k = s * 0.9f;
            Part(axe, PrimitiveType.Cylinder, new Vector3(0f, 0f, 0.7f * k), Quaternion.Euler(90f, 0f, 0f),
                new Vector3(0.08f, 0.9f, 0.08f) * k, new Color(0.35f, 0.22f, 0.14f));
            for (int side = -1; side <= 1; side += 2)
            {
                Part(axe, PrimitiveType.Cube, new Vector3(side * 0.28f, 0f, 1.45f * k) * 1f, Quaternion.identity,
                    new Vector3(0.45f, 0.06f, 0.55f) * k, new Color(0.7f, 0.7f, 0.72f));
            }
        }

        // Where the right hand holds the swing arm: this share of the way from the shoulder to the claw.
        private bool Grip(float share)
        {
            if (_arm == null)
            {
                return false;
            }

            Transform claw = MannequinTools.FindIn(_arm, "Claw");
            Vector3 end = claw != null ? _arm.InverseTransformPoint(claw.position) : _arm.InverseTransformDirection(_model.forward);
            _gripLocal = end * share;
            return _gripLocal.sqrMagnitude > 1e-6f;
        }

        private void Wings(Transform chest, float s)
        {
            _wings = new Transform[2];
            _wingRest = new Quaternion[2];
            Color feather = new Color(0.42f, 0.3f, 0.52f);
            Color tip = new Color(0.86f, 0.7f, 0.3f);
            for (int side = 0; side < 2; side++)
            {
                float x = side == 0 ? -1f : 1f;
                Transform wing = Holder(chest, chest.position + _model.right * (x * 0.08f * s) - _model.forward * (0.12f * s));
                wing.name = "Wing";
                for (int i = 0; i < 4; i++)
                {
                    float reach = (0.18f + i * 0.17f) * s;
                    Part(wing, PrimitiveType.Cube, new Vector3(x * reach, 0.06f * s - i * 0.03f * s, -0.04f * s * i),
                        Quaternion.Euler(0f, 0f, x * (10f + i * 6f)), new Vector3(0.2f, 0.035f, 0.42f - i * 0.05f) * s,
                        i == 3 ? tip : feather);
                }

                _wings[side] = wing;
                _wingRest[side] = wing.localRotation;
            }
        }

        private Transform Holder(Transform bone, Vector3 worldPosition)
        {
            Transform holder = new GameObject("Dress").transform;
            holder.SetPositionAndRotation(worldPosition, _model.rotation);
            holder.SetParent(bone, true);
            return holder;
        }

        private Renderer Part(Transform parent, PrimitiveType shape, Vector3 position, Quaternion rotation, Vector3 scale, Color color)
        {
            Renderer part = WeaponModelBuilder.CreatePart(shape, parent, position, rotation, scale, color);
            part.gameObject.layer = _model.gameObject.layer;
            part.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            return part;
        }

        private Transform Find(string bone)
        {
            return MannequinTools.FindIn(_root, bone);
        }

        // ---------- Motion ----------

        private bool BuildGraph()
        {
            Animator animator = _root.GetComponent<Animator>();
            if (animator == null)
            {
                animator = _root.gameObject.AddComponent<Animator>();
            }

            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            AnimationClip[] all = Resources.LoadAll<AnimationClip>(MannequinTools.ModelPath);
            AnimationClip idle = MannequinTools.Clip(all, _kind == "satyr" ? "Idle_Loop" : "Sword_Idle") ??
                                 MannequinTools.Clip(all, "Idle_Loop");
            AnimationClip walk = MannequinTools.Clip(all, "Walk_Loop") ?? idle;
            AnimationClip jog = MannequinTools.Clip(all, "Jog_Fwd_Loop") ?? walk;
            AnimationClip air = MannequinTools.Clip(all, "Jump_Loop") ?? idle;
            // Wings keep a flying creature up, so only the walkers use the fall.
            AnimationClip death = _kind == "harpy" ? null : MannequinTools.Clip(all, "Death01");
            _hasDeathClip = death != null;
            _health = GetComponent<Health>();
            if (idle == null)
            {
                return false;
            }

            _graph = PlayableGraph.Create("Mob Body " + name);
            _graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            AnimationPlayableOutput output = AnimationPlayableOutput.Create(_graph, "Body", animator);
            _mixer = AnimationMixerPlayable.Create(_graph, 5);
            AnimationClip[] clips = { idle, walk, jog, air, death ?? idle };
            for (int i = 0; i < clips.Length; i++)
            {
                _clips[i] = AnimationClipPlayable.Create(_graph, clips[i]);
                _clips[i].SetApplyFootIK(false);
                _lengths[i] = Mathf.Max(0.05f, clips[i].length);
                _clips[i].SetTime(Random.value * _lengths[i]);
                _graph.Connect(_clips[i], 0, _mixer, i);
            }

            output.SetSourcePlayable(_mixer);
            _graph.Play();
            return true;
        }

        private void Update()
        {
            if (!_ready)
            {
                return;
            }

            float dt = Mathf.Max(Time.deltaTime, 0.0001f);
            Vector3 moved = transform.position - _lastPosition;
            _lastPosition = transform.position;
            moved.y = 0f;
            float speed = Mathf.Min(moved.magnitude / dt, 14f) / Mathf.Max(0.01f, _model.lossyScale.y);
            _speed = Mathf.Lerp(_speed, speed, 1f - Mathf.Exp(-8f * dt));

            float idle;
            float walk;
            float jog;
            float air = 0f;
            if (_kind == "harpy")
            {
                // Always on the wing.
                idle = walk = jog = 0f;
                air = 1f;
            }
            else
            {
                float walkSpeed = WalkClipSpeed * _scale;
                float jogSpeed = JogClipSpeed * _scale;
                float moving = Mathf.Clamp01(_speed / (walkSpeed * 0.6f));
                float running = Mathf.Clamp01((_speed - walkSpeed) / Mathf.Max(0.1f, jogSpeed - walkSpeed));
                idle = 1f - moving;
                walk = moving * (1f - running);
                jog = moving * running;
                _clips[Walk].SetSpeed(Mathf.Clamp(_speed / walkSpeed, 0.5f, 2f));
                _clips[Jog].SetSpeed(Mathf.Clamp(_speed / jogSpeed, 0.6f, 2f));
            }

            // Dead: the fall plays once and the body stays down.
            float dying = 0f;
            if (_hasDeathClip && _health != null && _health.IsDead)
            {
                _deadTime += dt;
                dying = Mathf.Clamp01(_deadTime / DeathBlend);
                _clips[Death].SetTime(Mathf.Min(_deadTime, _lengths[Death] - 0.02f));
            }
            else
            {
                _deadTime = 0f;
            }

            float alive = 1f - dying;
            _mixer.SetInputWeight(Idle, idle * alive);
            _mixer.SetInputWeight(Walk, walk * alive);
            _mixer.SetInputWeight(Jog, jog * alive);
            _mixer.SetInputWeight(Air, air * alive);
            _mixer.SetInputWeight(Death, dying);
            for (int i = 0; i < 4; i++)
            {
                double time = _clips[i].GetTime();
                if (time > _lengths[i])
                {
                    _clips[i].SetTime(time % _lengths[i]);
                }
            }
        }

        private void LateUpdate()
        {
            if (!_ready || _root == null)
            {
                return;
            }

            // The right hand rides the mob's swing arm, so every wind-up and swipe reads on the body.
            bool dead = _hasDeathClip && _health != null && _health.IsDead;
            if (dead && _arm != null && _handR != null)
            {
                // Fallen: the weapon stays in the hand instead of standing in the air where the swing arm was.
                if (!_carrying)
                {
                    _carrying = true;
                    _armInHand = Quaternion.Inverse(_handR.rotation) * _arm.rotation;
                    _armInHandPosition = _handR.InverseTransformPoint(_arm.position);
                }

                _arm.SetPositionAndRotation(_handR.TransformPoint(_armInHandPosition), _handR.rotation * _armInHand);
            }
            else if (_arm != null && _gripLocal.sqrMagnitude > 1e-6f)
            {
                _carrying = false;
                Vector3 grip = _arm.TransformPoint(_gripLocal);
                Vector3 elbow = _upperArmR.position + _model.rotation * new Vector3(0.4f, -0.6f, -0.4f);
                MannequinTools.Solve(_upperArmR, _lowerArmR, _handR, grip, elbow);
            }

            if (_wings != null && !(_health != null && _health.IsDead))
            {
                float beat = Mathf.Sin(Time.time * 9f) * 35f;
                _wings[0].localRotation = _wingRest[0] * Quaternion.AngleAxis(beat, Vector3.forward);
                _wings[1].localRotation = _wingRest[1] * Quaternion.AngleAxis(-beat, Vector3.forward);
            }
        }
    }
}
