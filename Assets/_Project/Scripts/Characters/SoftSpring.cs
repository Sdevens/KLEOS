using UnityEngine;

namespace SurvivalGame.Characters
{
    /// <summary>
    /// A damped spring on one number: it chases a target, overshoots a little and settles. The wobble of squash and
    /// stretch, leans and hit reactions all come from these. Steps are kept small so a slow frame cannot blow it up.
    /// </summary>
    public struct SoftSpring
    {
        public float Value;
        public float Velocity;

        public void Step(float target, float stiffness, float damping, float dt)
        {
            int steps = Mathf.Clamp(Mathf.CeilToInt(dt / 0.008f), 1, 12);
            float h = dt / steps;
            for (int i = 0; i < steps; i++)
            {
                Velocity += (stiffness * (target - Value) - damping * Velocity) * h;
                Value += Velocity * h;
            }
        }

        public void Kick(float velocity)
        {
            Velocity += velocity;
        }

        public void Reset(float value = 0f)
        {
            Value = value;
            Velocity = 0f;
        }
    }
}
