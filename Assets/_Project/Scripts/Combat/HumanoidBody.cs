using SurvivalGame.Player;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace SurvivalGame.Combat
{
    /// <summary>
    /// The skinned stand-in body (Quaternius' Universal Animation Library mannequin, CC0) worn over the proxy skeleton.
    /// Gameplay never reads it: hits, reach and weapon poses stay on the proxy (fair hitboxes, unchanged), and the
    /// proxy still decides every pose that matters, so this only changes the look and works for everyone on every
    /// computer.
    /// How it moves, in order each frame:
    ///   1. Animation clips from the library play on the skeleton (a Playables mixer, no controller asset): idle
    ///      breathing and posture, a ready stance in a fight, a hit reaction. They give the spine, neck and hands
    ///      (finger grips) their life.
    ///   2. The procedural layer goes on top: the hips sit where the proxy's hips are (crouch, stride bob), and the
    ///      spine takes the proxy's lean, fight turn, shoulder twist and sway (the springy momentum lean).
    ///   3. Legs reach the proxy's feet and arms reach the proxy's fists by two-bone IK, so the stride (synced to the
    ///      network-shared movement), ladders, mantles, crouching, swings, blocks and the bow all carry over, and leg
    ///      armor (built on the proxy legs) stays on the legs.
    ///   4. The KLEOS round head with its face sits on the neck (the mannequin's own head is folded away), and the
    ///      proxy torso stays as the seat-coloured shirt.
    /// Placeholder `char_player`: a final model with the same bone names (Unreal-style: pelvis, spine_01..03,
    /// clavicle/upperarm/lowerarm/hand, thigh/calf/foot, neck_01, Head) drops in at the same path.
    /// </summary>
    [DefaultExecutionOrder(150)]
    public class HumanoidBody : MonoBehaviour
    {
        public const string ModelPath = "Characters/StandIn/UAL1_Standard";

        private const int Left = 0;
        private const int Right = 1;
        private const int IdleClip = 0;
        private const int ReadyClip = 1;
        private const int HitClip = 2;

        /// <summary>Whether new characters get the skinned body (false keeps the gray-box limbs). Looks only.</summary>
        public static bool Enabled = true;

        private static Material _skinMaterial;
        private static Material _jointMaterial;

        [SerializeField] private Color _skin = new Color(0.86f, 0.68f, 0.52f);
        [SerializeField] private Color _joints = new Color(0.62f, 0.45f, 0.33f);
        [Tooltip("Seconds to blend between the relaxed and the fight posture.")]
        [SerializeField, Min(0.01f)] private float _stanceBlend = 0.25f;
        [Tooltip("How much of the hit reaction clip shows at its peak.")]
        [SerializeField, Range(0f, 1f)] private float _hitWeight = 0.7f;
        [Tooltip("Where the elbows point, in the torso's frame (x is outward).")]
        [SerializeField] private Vector3 _elbowHint = new Vector3(0.35f, -0.6f, -0.45f);
        [Tooltip("How far ahead of the knee the knee hint sits, in meters.")]
        [SerializeField, Min(0f)] private float _kneeHint = 0.4f;
        [Tooltip("The mannequin's head is drawn this much bigger (cute, readable, and room for a helmet).")]
        [SerializeField, Min(0.5f)] private float _headScale = 1.45f;
        [Tooltip("How tall the head is drawn compared with how wide (1 keeps the mannequin's shape).")]
        [SerializeField, Range(0.6f, 1.2f)] private float _headHeightShare = 0.85f;
        [Tooltip("How far the tunic stands off the skin, in meters.")]
        [SerializeField, Min(0f)] private float _tunicThickness = 0.012f;
        [SerializeField] private Color _hair = new Color(0.27f, 0.17f, 0.1f);

        private FightStance _stance;
        private CharacterRig _rig;
        private PlayerController _controller;
        private PlayerCombat _combat;
        private Transform _model;
        private Transform _root;
        private Transform _pelvis;
        private Transform _spine;
        private Transform _neck;
        private Transform _headBone;
        private Transform _shirt;
        private Renderer _seatRenderer;
        private readonly System.Collections.Generic.List<Renderer> _proxyRenderers = new System.Collections.Generic.List<Renderer>();
        private Material _tunicMaterial;
        private Vector3 _headCenterLocal;
        private Vector3 _headSize = Vector3.one * 0.2f;
        private Quaternion _headAlign = Quaternion.identity;
        private Vector3 _headScaleVector = Vector3.one;
        private readonly Transform[] _thigh = new Transform[2];
        private readonly Transform[] _calf = new Transform[2];
        private readonly Transform[] _foot = new Transform[2];
        private readonly Transform[] _upperArm = new Transform[2];
        private readonly Transform[] _lowerArm = new Transform[2];
        private readonly Transform[] _hand = new Transform[2];
        private readonly Quaternion[] _footOffset = new Quaternion[2];

        private PlayableGraph _graph;
        private AnimationMixerPlayable _mixer;
        private readonly AnimationClipPlayable[] _clips = new AnimationClipPlayable[3];
        private readonly float[] _lengths = new float[3];
        private float _fight;
        private bool _ready;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Enabled = true;
            _skinMaterial = null;
            _jointMaterial = null;
        }

        /// <summary>How wide the visible head is, in meters (helmets are sized from it).</summary>
        public float HeadWidth => _headSize.x * _headScale;

        /// <summary>True when the old gray-box torso and round head are not drawn and the tunic is cut (QA).</summary>
        public bool ShowsOnlyTheMannequin
        {
            get
            {
                if (!_ready || _tunicMaterial == null)
                {
                    return false;
                }

                foreach (Renderer renderer in _proxyRenderers)
                {
                    if (renderer != null && renderer.enabled)
                    {
                        return false;
                    }
                }

                return true;
            }
        }

        /// <summary>The skinned body's root (null when it could not be built).</summary>
        public Transform Root => _root;

        private void Start()
        {
            if (Application.isBatchMode)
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

        private void OnDestroy()
        {
            if (_graph.IsValid())
            {
                _graph.Destroy();
            }
        }

        private bool Build()
        {
            _stance = GetComponent<FightStance>();
            _controller = GetComponent<PlayerController>();
            _combat = GetComponent<PlayerCombat>();
            if (_stance == null || _controller == null || _stance.LegRoot == null)
            {
                return false;
            }

            _rig = _stance.Rig;
            _model = _stance.Pivot.parent;
            GameObject prefab = Resources.Load<GameObject>(ModelPath);
            if (prefab == null || _rig == null || _rig.GetFist(Left) == null)
            {
                return false;
            }

            _root = Instantiate(prefab, _model, false).transform;
            _root.name = "Humanoid Body";
            _root.localPosition = Vector3.zero;
            SetLayer(_root, _model.gameObject.layer);

            _pelvis = Find("pelvis");
            _spine = Find("spine_01");
            _neck = Find("neck_01");
            _headBone = Find("Head");
            string[] sides = { "_l", "_r" };
            for (int side = 0; side < 2; side++)
            {
                _thigh[side] = Find("thigh" + sides[side]);
                _calf[side] = Find("calf" + sides[side]);
                _foot[side] = Find("foot" + sides[side]);
                _upperArm[side] = Find("upperarm" + sides[side]);
                _lowerArm[side] = Find("lowerarm" + sides[side]);
                _hand[side] = Find("hand" + sides[side]);
                if (_thigh[side] == null || _calf[side] == null || _foot[side] == null || _upperArm[side] == null ||
                    _lowerArm[side] == null || _hand[side] == null)
                {
                    return false;
                }
            }

            if (_pelvis == null || _spine == null || _neck == null || _headBone == null)
            {
                return false;
            }

            // Face the way the character faces: the toes point forward.
            Transform toe = Find("ball_l");
            if (toe != null && _model.InverseTransformDirection(toe.position - _foot[Left].position).z < 0f)
            {
                _root.localRotation = Quaternion.Euler(0f, 180f, 0f) * _root.localRotation;
            }

            // Size: the neck meets the proxy's neck, so the shirt, cloak and head sit where they always did.
            float neck = _model.InverseTransformPoint(_neck.position).y;
            if (neck < 0.1f)
            {
                return false;
            }

            _root.localScale *= _controller.NeckHeight / neck;

            // At rest (the bind pose) the proxy ankle is level with the model, so this is each foot's own turn.
            for (int side = 0; side < 2; side++)
            {
                _footOffset[side] = Quaternion.Inverse(_model.rotation) * _foot[side].rotation;
            }

            _shirt = _stance.Pivot.Find("Body");
            Restyle();
            MeasureHead();
            BuildTunic();
            if (!BuildGraph())
            {
                return false;
            }

            _rig.SetArmsVisible(false);
            _stance.SetLegsVisible(false);
            HideProxyShell();
            BuildFace();
            return true;
        }

        // The old gray-box torso (and its visor) and the round head are no longer drawn: the mannequin is the only body.
        // Their objects stay (colour, head position and armor hang on them), only the pictures go.
        private void HideProxyShell()
        {
            if (_shirt != null)
            {
                _seatRenderer = _shirt.GetComponent<Renderer>();
                foreach (Renderer renderer in _shirt.GetComponentsInChildren<Renderer>(true))
                {
                    renderer.enabled = false;
                    _proxyRenderers.Add(renderer);
                }
            }

            if (_rig.Head != null)
            {
                foreach (Renderer renderer in _rig.Head.GetComponentsInChildren<Renderer>(true))
                {
                    renderer.enabled = false;
                    _proxyRenderers.Add(renderer);
                }
            }
        }

        // Where the mannequin's head is and how big, found from the skin weights while it stands in its bind pose.
        private void MeasureHead()
        {
            SkinnedMeshRenderer skin = _root.GetComponentInChildren<SkinnedMeshRenderer>();
            if (skin == null)
            {
                return;
            }

            Mesh baked = new Mesh();
            skin.BakeMesh(baked, true);
            Vector3[] vertices = baked.vertices;
            BoneWeight[] weights = skin.sharedMesh.boneWeights;
            Transform[] bones = skin.bones;
            bool any = false;
            Bounds bounds = new Bounds();
            for (int i = 0; i < vertices.Length && i < weights.Length; i++)
            {
                if (bones[weights[i].boneIndex0] != _headBone)
                {
                    continue;
                }

                Vector3 point = _model.InverseTransformPoint(skin.transform.TransformPoint(vertices[i]));
                if (!any)
                {
                    bounds = new Bounds(point, Vector3.zero);
                    any = true;
                }
                else
                {
                    bounds.Encapsulate(point);
                }
            }

            Destroy(baked);
            if (!any)
            {
                return;
            }

            _headSize = bounds.size;
            _headCenterLocal = _headBone.InverseTransformPoint(_model.TransformPoint(bounds.center));
            _headAlign = Quaternion.Inverse(_headBone.rotation) * _model.rotation;

            // The head grows wider more than taller (the mannequin's head is a long egg): find which bone axis is up.
            Vector3 up = _headBone.InverseTransformDirection(_model.up);
            int axis = Mathf.Abs(up.x) > Mathf.Abs(up.y) && Mathf.Abs(up.x) > Mathf.Abs(up.z) ? 0 : Mathf.Abs(up.y) > Mathf.Abs(up.z) ? 1 : 2;
            _headScaleVector = Vector3.one * _headScale;
            _headScaleVector[axis] = _headScale * _headHeightShare;
        }

        // A tunic in the player's colour cut from the mannequin's own chest: the same skin weights, pushed out a
        // little, so it bends, breathes and leans with the body and never floats.
        private void BuildTunic()
        {
            SkinnedMeshRenderer skin = _root.GetComponentInChildren<SkinnedMeshRenderer>();
            if (skin == null)
            {
                return;
            }

            Mesh source = skin.sharedMesh;
            Mesh baked = new Mesh();
            skin.BakeMesh(baked, true);
            Vector3[] positions = baked.vertices;
            Vector3[] vertices = source.vertices;
            Vector3[] normals = source.normals;
            BoneWeight[] weights = source.boneWeights;
            Transform[] bones = skin.bones;

            float neckY = _model.InverseTransformPoint(_neck.position).y;
            float hemY = _model.InverseTransformPoint(_pelvis.position).y - 0.01f;
            bool[] inside = new bool[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                Transform bone = bones[weights[i].boneIndex0];
                float y = _model.InverseTransformPoint(skin.transform.TransformPoint(positions[i])).y;
                bool torso = bone == _spine || bone.name == "spine_02" || bone.name == "spine_03" || bone.name.StartsWith("clavicle") || bone.name == "pelvis";
                inside[i] = torso && y >= hemY && y < neckY - 0.03f;
            }

            Destroy(baked);
            System.Collections.Generic.List<int> triangles = new System.Collections.Generic.List<int>();
            for (int sub = 0; sub < source.subMeshCount; sub++)
            {
                int[] indices = source.GetTriangles(sub);
                for (int t = 0; t + 2 < indices.Length; t += 3)
                {
                    if (inside[indices[t]] && inside[indices[t + 1]] && inside[indices[t + 2]])
                    {
                        triangles.Add(indices[t]);
                        triangles.Add(indices[t + 1]);
                        triangles.Add(indices[t + 2]);
                    }
                }
            }

            if (triangles.Count == 0)
            {
                Debug.LogWarning("The tunic could not be cut from the mannequin (is Read/Write on in the FBX import?).");
                return;
            }

            // Pushed out in the mesh's own units (the root is scaled, so convert the thickness).
            float scale = Mathf.Max(0.0001f, skin.transform.lossyScale.x);
            Vector3[] pushed = new Vector3[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                pushed[i] = vertices[i] + normals[i] * (_tunicThickness / scale);
            }

            Mesh mesh = new Mesh { name = "Tunic" };
            mesh.vertices = pushed;
            mesh.normals = normals;
            mesh.uv = source.uv;
            mesh.boneWeights = weights;
            mesh.bindposes = source.bindposes;
            mesh.SetTriangles(triangles, 0);
            mesh.bounds = source.bounds;

            GameObject go = new GameObject("Tunic");
            go.transform.SetParent(skin.transform.parent, false);
            go.layer = skin.gameObject.layer;
            SkinnedMeshRenderer tunic = go.AddComponent<SkinnedMeshRenderer>();
            tunic.sharedMesh = mesh;
            tunic.bones = bones;
            tunic.rootBone = skin.rootBone;
            tunic.localBounds = skin.localBounds;
            _tunicMaterial = SurvivalGame.World.StylizedShader.Make(new Color(0.2f, 0.45f, 0.95f), "Humanoid Tunic");
            tunic.sharedMaterial = _tunicMaterial;
            tunic.updateWhenOffscreen = false;
        }

        // Two eyes and a tuft of hair on the mannequin's head (the round KLEOS face is no longer drawn).
        private void BuildFace()
        {
            Transform head = _rig.Head;
            if (head == null)
            {
                return;
            }

            float w = _headSize.x * _headScale;
            float h = _headSize.y * _headScale * _headHeightShare;
            float d = _headSize.z * _headScale;
            Color white = new Color(0.97f, 0.97f, 0.95f);
            Color pupil = new Color(0.08f, 0.07f, 0.07f);
            for (int side = -1; side <= 1; side += 2)
            {
                SurvivalGame.Combat.WeaponModelBuilder.CreatePart(PrimitiveType.Sphere, head,
                    new Vector3(side * w * 0.2f, h * 0.02f, d * 0.43f), Quaternion.identity,
                    new Vector3(w * 0.2f, h * 0.2f, d * 0.12f), white).gameObject.name = "Eye";
                SurvivalGame.Combat.WeaponModelBuilder.CreatePart(PrimitiveType.Sphere, head,
                    new Vector3(side * w * 0.2f, h * 0.02f, d * 0.5f), Quaternion.identity,
                    new Vector3(w * 0.1f, h * 0.12f, d * 0.07f), pupil).gameObject.name = "Pupil";
            }

            SurvivalGame.Combat.WeaponModelBuilder.CreatePart(PrimitiveType.Sphere, head,
                new Vector3(0f, h * 0.36f, -d * 0.04f), Quaternion.identity,
                new Vector3(w * 1.04f, h * 0.4f, d * 1.06f), _hair).gameObject.name = "Hair";
        }

        private void Restyle()
        {
            if (_skinMaterial == null)
            {
                _skinMaterial = SurvivalGame.World.StylizedShader.Make(_skin, "Humanoid Skin");
                _jointMaterial = SurvivalGame.World.StylizedShader.Make(_joints, "Humanoid Joints");
            }

            foreach (SkinnedMeshRenderer mesh in _root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                Material[] materials = mesh.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    bool joint = materials[i] != null && materials[i].name.Contains("Joint");
                    materials[i] = joint ? _jointMaterial : _skinMaterial;
                }

                mesh.sharedMaterials = materials;
                mesh.updateWhenOffscreen = false;
            }
        }

        private bool BuildGraph()
        {
            Animator animator = _root.GetComponent<Animator>();
            if (animator == null)
            {
                animator = _root.gameObject.AddComponent<Animator>();
            }

            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            AnimationClip[] all = Resources.LoadAll<AnimationClip>(ModelPath);
            AnimationClip idle = Clip(all, "Idle_Loop");
            AnimationClip ready = Clip(all, "Sword_Idle") ?? idle;
            AnimationClip hit = Clip(all, "Hit_Chest") ?? idle;
            if (idle == null)
            {
                return false;
            }

            _graph = PlayableGraph.Create("Humanoid Body " + name);
            _graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            AnimationPlayableOutput output = AnimationPlayableOutput.Create(_graph, "Body", animator);
            _mixer = AnimationMixerPlayable.Create(_graph, 3);
            AnimationClip[] clips = { idle, ready, hit };
            for (int i = 0; i < clips.Length; i++)
            {
                _clips[i] = AnimationClipPlayable.Create(_graph, clips[i]);
                _clips[i].SetApplyFootIK(false);
                _lengths[i] = Mathf.Max(0.05f, clips[i].length);
                _graph.Connect(_clips[i], 0, _mixer, i);
            }

            // Start each character at a different point so a crowd does not breathe in step.
            _clips[IdleClip].SetTime(Random.value * _lengths[IdleClip]);
            _mixer.SetInputWeight(IdleClip, 1f);
            output.SetSourcePlayable(_mixer);
            _graph.Play();
            return true;
        }

        public static AnimationClip Clip(AnimationClip[] clips, string wanted)
        {
            foreach (AnimationClip clip in clips)
            {
                string name = clip.name;
                int bar = name.LastIndexOf('|');
                if ((bar >= 0 ? name.Substring(bar + 1) : name) == wanted)
                {
                    return clip;
                }
            }

            return null;
        }

        // Clip weights are set before the animation is evaluated this frame.
        private void Update()
        {
            if (!_ready)
            {
                return;
            }

            _fight = Mathf.MoveTowards(_fight, _stance.IsInStance ? 1f : 0f, Time.deltaTime / _stanceBlend);
            float hit = 0f;
            if (_combat != null && _combat.Reaction != HitReaction.None)
            {
                float progress = _combat.ReactionProgress;
                hit = Mathf.Sin(Mathf.Clamp01(progress) * Mathf.PI) * _hitWeight;
                _clips[HitClip].SetTime(progress * _lengths[HitClip]);
            }

            float fight = Mathf.SmoothStep(0f, 1f, _fight);
            _mixer.SetInputWeight(IdleClip, (1f - fight) * (1f - hit));
            _mixer.SetInputWeight(ReadyClip, fight * (1f - hit));
            _mixer.SetInputWeight(HitClip, hit);
            Loop(IdleClip);
            Loop(ReadyClip);
        }

        private void Loop(int index)
        {
            double time = _clips[index].GetTime();
            if (time > _lengths[index])
            {
                _clips[index].SetTime(time % _lengths[index]);
            }
        }

        private void LateUpdate()
        {
            if (!_ready || _root == null)
            {
                return;
            }

            Transform pivot = _stance.Pivot;

            // 2. Hips where the proxy's hips are (with the stride bob), then the proxy's lean on the spine.
            Vector3 hips = _stance.LegRoot.position + _model.up * _rig.Bounce;
            Vector3 current = (_thigh[Left].position + _thigh[Right].position) * 0.5f;
            _pelvis.position += hips - current;
            Quaternion lean = pivot.rotation * Quaternion.Inverse(_model.rotation);
            _spine.rotation = lean * _spine.rotation;

            // Legs too short for where the feet are (a long stride): lower the hips until they reach.
            float shortBy = 0f;
            for (int side = 0; side < 2; side++)
            {
                Vector3 ankle = _stance.GetAnkle(side == Right).position;
                float length = Vector3.Distance(_thigh[side].position, _calf[side].position) +
                               Vector3.Distance(_calf[side].position, _foot[side].position);
                shortBy = Mathf.Max(shortBy, Vector3.Distance(_thigh[side].position, ankle) - length * 0.995f);
            }

            if (shortBy > 0f)
            {
                _pelvis.position -= _model.up * shortBy;
            }

            // 3. Legs to the proxy feet, knees toward the proxy knees.
            for (int side = 0; side < 2; side++)
            {
                bool right = side == Right;
                Transform ankle = _stance.GetAnkle(right);
                Vector3 knee = _stance.GetKnee(right).position + _model.forward * _kneeHint;
                Solve(_thigh[side], _calf[side], _foot[side], ankle.position, knee);
                _foot[side].rotation = ankle.rotation * _footOffset[side];
            }

            // Arms to the proxy fists (which hold the weapons), elbows down, back and out.
            for (int side = 0; side < 2; side++)
            {
                Vector3 hint = _elbowHint;
                hint.x *= side == Right ? 1f : -1f;
                Vector3 elbow = _upperArm[side].position + pivot.rotation * hint;
                Solve(_upperArm[side], _lowerArm[side], _hand[side], _rig.GetFist(side).position, elbow);
            }

            // The tunic wears the player's colour (the proxy torso still carries it).
            if (_tunicMaterial != null && _seatRenderer != null)
            {
                Color seat = _seatRenderer.sharedMaterial.color;
                if (_tunicMaterial.color != seat)
                {
                    _tunicMaterial.color = seat;
                }
            }

            // 4. The mannequin's own (bigger) head; the old head object follows it so helmets and the face sit on it.
            _headBone.localScale = _headScaleVector;
            _rig.Head.SetPositionAndRotation(_headBone.TransformPoint(_headCenterLocal), _headBone.rotation * _headAlign);
        }

        /// <summary>
        /// Two-bone reach: turns <paramref name="upper"/> and <paramref name="lower"/> so <paramref name="end"/> lands on
        /// the target (or as close as the limb reaches), bending toward <paramref name="hint"/>.
        /// </summary>
        public static void Solve(Transform upper, Transform lower, Transform end, Vector3 target, Vector3 hint)
        {
            Vector3 a = upper.position;
            float upperLength = Vector3.Distance(a, lower.position);
            float lowerLength = Vector3.Distance(lower.position, end.position);
            Vector3 toTarget = target - a;
            float distance = Mathf.Clamp(toTarget.magnitude, Mathf.Abs(upperLength - lowerLength) + 0.001f,
                upperLength + lowerLength - 0.001f);
            Vector3 direction = toTarget.sqrMagnitude > 1e-8f ? toTarget.normalized : upper.forward;

            Vector3 bend = Vector3.ProjectOnPlane(hint - a, direction);
            if (bend.sqrMagnitude < 1e-6f)
            {
                bend = Vector3.ProjectOnPlane(lower.position - a, direction);
            }

            if (bend.sqrMagnitude < 1e-6f)
            {
                bend = Vector3.Cross(direction, Vector3.right);
            }

            bend.Normalize();
            float cosine = Mathf.Clamp((upperLength * upperLength + distance * distance - lowerLength * lowerLength) /
                                       (2f * upperLength * distance), -1f, 1f);
            float sine = Mathf.Sqrt(1f - cosine * cosine);
            Vector3 middle = a + direction * (upperLength * cosine) + bend * (upperLength * sine);
            upper.rotation = Quaternion.FromToRotation(lower.position - a, middle - a) * upper.rotation;
            Vector3 reach = a + direction * distance;
            lower.rotation = Quaternion.FromToRotation(end.position - lower.position, reach - lower.position) * lower.rotation;
        }

        private Transform Find(string bone)
        {
            return FindIn(_root, bone);
        }

        public static Transform FindIn(Transform parent, string bone)
        {
            if (parent.name == bone)
            {
                return parent;
            }

            for (int i = 0; i < parent.childCount; i++)
            {
                Transform found = FindIn(parent.GetChild(i), bone);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        public static void SetLayer(Transform root, int layer)
        {
            root.gameObject.layer = layer;
            for (int i = 0; i < root.childCount; i++)
            {
                SetLayer(root.GetChild(i), layer);
            }
        }
    }
}
