using System.Collections.Generic;
using UnityEngine;

namespace SurvivalGame.AI
{
    /// <summary>
    /// How the Minotaur looks and what it warns you with. Runs on every computer and only reads what the host
    /// says it is doing (<see cref="MinotaurBoss.Action"/> and how far through it is). It poses the body
    /// (lean back to wind up, swing, wobble when stunned, tip over when dead) and draws the warning on the floor:
    /// an outlined shape that fills up and turns from amber to red as the hit gets close. Looks only.
    /// </summary>
    [RequireComponent(typeof(MinotaurBoss))]
    public class BossVisuals : MonoBehaviour
    {
        private static Mesh _fan;
        private static Mesh _disc;
        private static Mesh _strip;
        private static Material _material;

        private MinotaurBoss _boss;
        private Transform _model;
        private Transform _arm;
        private MeshFilter _outline;
        private MeshFilter _fill;
        private Material _outlineMaterial;
        private Material _fillMaterial;
        private readonly List<Impact> _impacts = new List<Impact>();

        private class Impact
        {
            public Transform Object;
            public Material Material;
            public float Born;
            public float Radius;
        }

        private void Awake()
        {
            _boss = GetComponent<MinotaurBoss>();
            _model = transform.Find("Model");
            if (_model != null)
            {
                _arm = FindDeep(_model, "Arm");
            }

            CreateWarning();
            if (GetComponent<MobLook>() == null)
            {
                gameObject.AddComponent<MobLook>();
            }
        }

        private void OnDestroy()
        {
            if (_outline != null)
            {
                Destroy(_outline.gameObject);
            }

            if (_fill != null)
            {
                Destroy(_fill.gameObject);
            }

            foreach (Impact impact in _impacts)
            {
                if (impact.Object != null)
                {
                    Destroy(impact.Object.gameObject);
                }
            }
        }

        private static Transform FindDeep(Transform root, string name)
        {
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            {
                if (child.name == name)
                {
                    return child;
                }
            }

            return null;
        }

        private void LateUpdate()
        {
            if (!_boss.IsSpawned)
            {
                return;
            }

            Pose();
            DrawWarning();
            UpdateImpacts();
        }

        // ---------- The body ----------

        private Vector3 _armTarget;
        private float _leanTarget;
        private float _rollTarget;

        private void Pose()
        {
            if (_model == null)
            {
                return;
            }

            BossAction action = _boss.Action;
            float p = _boss.ActionProgress;
            Vector3 armRest = new Vector3(35f, 10f, 0f);
            Vector3 armUp = new Vector3(-35f, 115f, 0f);
            Vector3 armSide = new Vector3(15f, -85f, 0f);
            Vector3 armOverhead = new Vector3(-165f, 0f, 0f);
            Vector3 armSmash = new Vector3(40f, 0f, 0f);

            float lean = 8f + Mathf.Sin(Time.time * 5f) * 2f;
            float roll = 0f;
            Vector3 arm = armRest;
            float speed = 14f;

            if (_boss.IsDead)
            {
                _deadTime += Time.deltaTime;
                MobLook look = GetComponent<MobLook>();
                if (look != null && look.PlaysDeath)
                {
                    // The creature body plays its own fall (MobLook): the model just stays upright.
                    _model.localRotation = Quaternion.identity;
                    return;
                }

                float t = Mathf.Clamp01(_deadTime / 1.2f);
                t *= t;
                _model.localRotation = Quaternion.Euler(-90f * t, 0f, 0f);
                return;
            }

            switch (action)
            {
                case BossAction.Awaken:
                case BossAction.Roar:
                    lean = -22f;
                    roll = Mathf.Sin(Time.time * 40f) * 3f;
                    arm = Vector3.Lerp(armRest, armUp, 0.6f);
                    break;
                case BossAction.Cleave:
                    lean = -28f * Mathf.SmoothStep(0f, 1f, p / 0.7f);
                    arm = Vector3.Lerp(armRest, armUp, Mathf.SmoothStep(0f, 1f, p / 0.7f));
                    break;
                case BossAction.CleaveSwing:
                    arm = Vector3.Lerp(armSide, armRest, Mathf.SmoothStep(0f, 1f, (p - 0.15f) / 0.85f));
                    lean = Mathf.Lerp(24f, 4f, p);
                    speed = 30f;
                    break;
                case BossAction.Slam:
                    lean = -34f * Mathf.SmoothStep(0f, 1f, p / 0.75f);
                    arm = Vector3.Lerp(armRest, armOverhead, Mathf.SmoothStep(0f, 1f, p / 0.75f));
                    break;
                case BossAction.SlamSwing:
                    arm = Vector3.Lerp(armSmash, armRest, Mathf.SmoothStep(0f, 1f, (p - 0.2f) / 0.8f));
                    lean = Mathf.Lerp(36f, 6f, Mathf.SmoothStep(0f, 1f, p));
                    speed = 30f;
                    break;
                case BossAction.Charge:
                    lean = Mathf.Lerp(0f, 22f, p);
                    arm = Vector3.Lerp(armRest, new Vector3(-60f, 20f, 0f), p);
                    roll = Mathf.Sin(Time.time * 30f) * 2f * p;
                    break;
                case BossAction.Charging:
                    lean = 34f;
                    arm = new Vector3(-70f, 15f, 0f);
                    break;
                case BossAction.Stunned:
                    lean = -18f;
                    roll = Mathf.Sin(Time.time * 7f) * 9f;
                    arm = new Vector3(60f, 0f, 0f);
                    speed = 8f;
                    break;
            }

            _model.localRotation = Quaternion.Slerp(_model.localRotation, Quaternion.Euler(lean, 0f, roll), Time.deltaTime * speed);
            if (_arm != null)
            {
                _arm.localRotation = Quaternion.Slerp(_arm.localRotation, Quaternion.Euler(arm), Time.deltaTime * speed);
            }
        }

        private float _deadTime;

        // ---------- The warning on the floor ----------

        private void CreateWarning()
        {
            _outline = MakeSurface("Boss Warning Outline", out _outlineMaterial);
            _fill = MakeSurface("Boss Warning Fill", out _fillMaterial);
            _outline.gameObject.SetActive(false);
            _fill.gameObject.SetActive(false);
        }

        private static MeshFilter MakeSurface(string name, out Material material)
        {
            GameObject go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            MeshRenderer renderer = go.GetComponent<MeshRenderer>();
            if (_material == null)
            {
                _material = new Material(Shader.Find("Sprites/Default"));
            }

            material = new Material(_material);
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return go.GetComponent<MeshFilter>();
        }

        private void DrawWarning()
        {
            BossAction action = _boss.Action;
            bool shows = action == BossAction.Cleave || action == BossAction.Slam || action == BossAction.Charge;
            _outline.gameObject.SetActive(shows);
            _fill.gameObject.SetActive(shows);
            if (!shows)
            {
                return;
            }

            float p = _boss.ActionProgress;
            Vector3 feet = transform.position + Vector3.up * 0.15f;
            Transform outline = _outline.transform;
            Transform fill = _fill.transform;
            float fillAmount = Mathf.Clamp01(p);
            Color amber = new Color(1f, 0.7f, 0.15f);
            Color red = new Color(1f, 0.12f, 0.08f);
            Color color = Color.Lerp(amber, red, Mathf.SmoothStep(0f, 1f, p));

            switch (action)
            {
                case BossAction.Cleave:
                    _outline.sharedMesh = Fan();
                    _fill.sharedMesh = Fan();
                    outline.SetPositionAndRotation(feet, transform.rotation);
                    fill.SetPositionAndRotation(feet + Vector3.up * 0.02f, transform.rotation);
                    outline.localScale = new Vector3(_boss.CleaveReach, 1f, _boss.CleaveReach);
                    fill.localScale = new Vector3(_boss.CleaveReach * fillAmount, 1f, _boss.CleaveReach * fillAmount);
                    break;
                case BossAction.Slam:
                    Vector3 center = feet + transform.forward * _boss.SlamOffset;
                    _outline.sharedMesh = Disc();
                    _fill.sharedMesh = Disc();
                    outline.SetPositionAndRotation(center, Quaternion.identity);
                    fill.SetPositionAndRotation(center + Vector3.up * 0.02f, Quaternion.identity);
                    outline.localScale = new Vector3(_boss.SlamRadius, 1f, _boss.SlamRadius);
                    fill.localScale = new Vector3(_boss.SlamRadius * fillAmount, 1f, _boss.SlamRadius * fillAmount);
                    break;
                default:
                    Vector3 aim = _boss.Aim;
                    aim.y = 0f;
                    Quaternion look = aim.sqrMagnitude > 0.01f ? Quaternion.LookRotation(aim) : transform.rotation;
                    _outline.sharedMesh = Strip();
                    _fill.sharedMesh = Strip();
                    outline.SetPositionAndRotation(feet, look);
                    fill.SetPositionAndRotation(feet + Vector3.up * 0.02f, look);
                    outline.localScale = new Vector3(_boss.ChargeWidth, 1f, _boss.ChargeLength);

                    // Once the line is locked it fills at once and flashes: that is the moment to move.
                    bool locked = p >= _boss.ChargeLockPoint;
                    fill.localScale = new Vector3(_boss.ChargeWidth, 1f, _boss.ChargeLength * (locked ? 1f : fillAmount * 0.5f));
                    color = locked ? Color.Lerp(red, Color.white, Mathf.PingPong(Time.time * 6f, 1f) * 0.5f) : amber;
                    break;
            }

            _outlineMaterial.color = new Color(color.r, color.g, color.b, 0.2f);
            _fillMaterial.color = new Color(color.r, color.g, color.b, 0.5f);
        }

        // ---------- Impact rings ----------

        /// <summary>A quick expanding ring where a slam or a crash landed.</summary>
        public void PlayImpact(Vector3 center, float radius)
        {
            GameObject go = new GameObject("Boss Impact", typeof(MeshFilter), typeof(MeshRenderer));
            go.GetComponent<MeshFilter>().sharedMesh = Disc();
            MeshRenderer renderer = go.GetComponent<MeshRenderer>();
            if (_material == null)
            {
                _material = new Material(Shader.Find("Sprites/Default"));
            }

            Material material = new Material(_material) { color = new Color(1f, 0.8f, 0.5f, 0.6f) };
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.transform.position = new Vector3(center.x, transform.position.y + 0.2f, center.z);
            go.transform.localScale = Vector3.zero;
            _impacts.Add(new Impact { Object = go.transform, Material = material, Born = Time.time, Radius = radius });
        }

        private void UpdateImpacts()
        {
            for (int i = _impacts.Count - 1; i >= 0; i--)
            {
                Impact impact = _impacts[i];
                float t = (Time.time - impact.Born) / 0.45f;
                if (t >= 1f || impact.Object == null)
                {
                    if (impact.Object != null)
                    {
                        Destroy(impact.Object.gameObject);
                    }

                    _impacts.RemoveAt(i);
                    continue;
                }

                float scale = impact.Radius * (0.3f + 0.9f * Mathf.Sqrt(t));
                impact.Object.localScale = new Vector3(scale, 1f, scale);
                impact.Material.color = new Color(1f, 0.8f, 0.5f, 0.6f * (1f - t));
            }
        }

        // ---------- Shapes (unit size, flat on the floor, pointing along +z) ----------

        private static Mesh Fan()
        {
            if (_fan == null)
            {
                _fan = BuildSector(140f, 20);
            }

            return _fan;
        }

        private static Mesh Disc()
        {
            if (_disc == null)
            {
                _disc = BuildSector(360f, 40);
            }

            return _disc;
        }

        private static Mesh Strip()
        {
            if (_strip == null)
            {
                _strip = new Mesh { name = "Boss Strip" };
                _strip.vertices = new[]
                {
                    new Vector3(-0.5f, 0f, 0f), new Vector3(-0.5f, 0f, 1f),
                    new Vector3(0.5f, 0f, 1f), new Vector3(0.5f, 0f, 0f)
                };
                _strip.triangles = new[] { 0, 1, 2, 0, 2, 3 };
                _strip.RecalculateBounds();
            }

            return _strip;
        }

        private static Mesh BuildSector(float arcDegrees, int segments)
        {
            Vector3[] vertices = new Vector3[segments + 2];
            int[] triangles = new int[segments * 3];
            vertices[0] = Vector3.zero;
            for (int i = 0; i <= segments; i++)
            {
                float angle = (-arcDegrees * 0.5f + arcDegrees * i / segments) * Mathf.Deg2Rad;
                vertices[i + 1] = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
            }

            for (int i = 0; i < segments; i++)
            {
                // Clockwise seen from above, so the face points up; the shader draws both sides anyway.
                triangles[i * 3] = 0;
                triangles[i * 3 + 1] = i + 2;
                triangles[i * 3 + 2] = i + 1;
            }

            Mesh mesh = new Mesh { name = "Boss Sector" };
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
