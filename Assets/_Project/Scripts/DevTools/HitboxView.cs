using SurvivalGame.AI;
using SurvivalGame.Combat;
using SurvivalGame.Player;
using UnityEngine;
using UnityEngine.Rendering;

namespace SurvivalGame.DevTools
{
    /// <summary>
    /// Draws what the hit checks use: body capsules, head zones, sword blades through a swing,
    /// satyr swipe areas and flying arrows. Drawn on top of everything.
    /// </summary>
    public class HitboxView : MonoBehaviour
    {
        private const int Segments = 20;

        private static readonly Color PlayerColor = new Color(0.2f, 1f, 0.3f);
        private static readonly Color UntouchableColor = new Color(0.2f, 0.9f, 1f);
        private static readonly Color MobColor = new Color(1f, 0.5f, 0.15f);
        private static readonly Color OtherColor = new Color(0.8f, 0.8f, 0.8f);
        private static readonly Color HeadColor = new Color(1f, 0.9f, 0.2f);
        private static readonly Color ActiveColor = new Color(1f, 0.1f, 0.1f);
        private static readonly Color SweptColor = new Color(1f, 0.6f, 0.1f, 0.5f);
        private static readonly Color IdleColor = new Color(1f, 1f, 1f, 0.6f);

        private Material _material;

        private void OnEnable()
        {
            if (_material == null)
            {
                _material = new Material(Shader.Find("Hidden/Internal-Colored")) { hideFlags = HideFlags.HideAndDontSave };
                _material.SetInt("_ZTest", (int)CompareFunction.Always);
                _material.SetInt("_ZWrite", 0);
                _material.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                _material.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                _material.SetInt("_Cull", (int)CullMode.Off);
            }

            RenderPipelineManager.endCameraRendering += Draw;
        }

        private void OnDisable()
        {
            RenderPipelineManager.endCameraRendering -= Draw;
        }

        private void OnDestroy()
        {
            Destroy(_material);
        }

        private void Draw(ScriptableRenderContext context, Camera camera)
        {
            // Not on the minimap.
            if (!camera.CompareTag("MainCamera"))
            {
                return;
            }

            _material.SetPass(0);
            GL.PushMatrix();
            GL.LoadProjectionMatrix(camera.projectionMatrix);
            GL.modelview = camera.worldToCameraMatrix;
            GL.Begin(GL.LINES);

            foreach (HitTarget target in HitTarget.All)
            {
                DrawTarget(target);
            }

            float headFraction = 0f;
            foreach (PlayerIdentity player in PlayerIdentity.All)
            {
                headFraction = player.Parts.Bow.HeadFraction;
                DrawSwing(player.Parts.Combat);
            }

            DrawHeads(headFraction);

            foreach (Arrow arrow in Arrow.InFlight)
            {
                GL.Color(ActiveColor);
                Capsule(arrow.transform.position, arrow.transform.position - arrow.transform.forward * 0.3f,
                    arrow.Radius);
            }

            GL.End();
            GL.PopMatrix();
        }

        private static void DrawTarget(HitTarget target)
        {
            Color color = OtherColor;
            if (target is PlayerHitTarget player)
            {
                color = player.IsUntouchable ? UntouchableColor : PlayerColor;
            }
            else if (target is MobHitTarget mob)
            {
                color = MobColor;
                DrawSwipe(mob);
            }

            if (target.Health != null && target.Health.IsDead)
            {
                return;
            }

            GL.Color(color);
            Vector3 feet = target.transform.position;
            Capsule(feet + Vector3.up * target.Radius, feet + Vector3.up * (target.Height - target.Radius),
                target.Radius);
        }

        // A ring where headshots start.
        private static void DrawHeads(float headFraction)
        {
            GL.Color(HeadColor);
            foreach (HitTarget target in HitTarget.All)
            {
                if (target.Health != null && target.Health.IsDead)
                {
                    continue;
                }

                Vector3 center = target.transform.position + Vector3.up * target.GetHeadZoneBottom(headFraction);
                Circle(center, Vector3.right, Vector3.forward, target.Radius * 1.05f);
            }
        }

        // The blade now, and while it can hurt, everywhere it has already been.
        private static void DrawSwing(PlayerCombat combat)
        {
            if (combat.Action != CombatAction.Attacking)
            {
                return;
            }

            AttackDefinition attack = combat.CurrentAttack;
            // The hitbox trails the sword on screen by the hit delay.
            float elapsed = combat.Elapsed - combat.HitDelay;
            float t = Mathf.Clamp01((elapsed - attack.Windup) / attack.Active);
            bool isActive = elapsed >= attack.Windup && elapsed < attack.ActiveEnd;

            if (isActive)
            {
                GL.Color(SweptColor);
                for (float past = 0f; past < t; past += 0.1f)
                {
                    combat.GetBlade(past, out Vector3 oldHand, out Vector3 oldTip);
                    Line(oldHand, oldTip);
                }
            }

            combat.GetBlade(t, out Vector3 hand, out Vector3 tip);
            GL.Color(isActive ? ActiveColor : IdleColor);
            Capsule(hand, tip, combat.Weapon.BladeRadius);
        }

        private static void DrawSwipe(MobHitTarget mob)
        {
            if (mob.Brain.State != MobState.Attack)
            {
                return;
            }

            float time = mob.Brain.StateTime - mob.Melee.HitDelay;
            bool isActive = time >= mob.Melee.Windup && time < mob.Melee.Windup + mob.Melee.Active;
            GL.Color(isActive ? ActiveColor : IdleColor);

            Transform body = mob.transform;
            Vector3 center = body.position + Vector3.up;
            float half = mob.Melee.Arc * 0.5f;
            Vector3 previous = center;
            for (int i = 0; i <= Segments; i++)
            {
                float angle = Mathf.Lerp(-half, half, (float)i / Segments);
                Vector3 point = center + body.rotation * Quaternion.Euler(0f, angle, 0f) * Vector3.forward *
                    mob.Melee.Reach;
                Line(previous, point);
                previous = point;
            }

            Line(previous, center);
        }

        // Rings at both ends joined by four lines.
        private static void Capsule(Vector3 from, Vector3 to, float radius)
        {
            Vector3 axis = to - from;
            axis = axis.sqrMagnitude > 0.0001f ? axis.normalized : Vector3.up;
            Vector3 side = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            Vector3 other = Vector3.Cross(axis, side);

            Circle(from, side, other, radius);
            Circle(to, side, other, radius);
            Line(from + side * radius, to + side * radius);
            Line(from - side * radius, to - side * radius);
            Line(from + other * radius, to + other * radius);
            Line(from - other * radius, to - other * radius);
            Line(to, to + axis * radius);
            Line(from, from - axis * radius);
        }

        private static void Circle(Vector3 center, Vector3 side, Vector3 other, float radius)
        {
            Vector3 previous = center + side * radius;
            for (int i = 1; i <= Segments; i++)
            {
                float angle = i * Mathf.PI * 2f / Segments;
                Vector3 point = center + (side * Mathf.Cos(angle) + other * Mathf.Sin(angle)) * radius;
                Line(previous, point);
                previous = point;
            }
        }

        private static void Line(Vector3 from, Vector3 to)
        {
            GL.Vertex(from);
            GL.Vertex(to);
        }
    }
}
