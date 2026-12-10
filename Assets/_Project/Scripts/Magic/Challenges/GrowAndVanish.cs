using UnityEngine;

namespace SurvivalGame.Magic
{
    /// <summary>Looks only: a shape that grows from its size to a target size over some seconds (a filling warning).</summary>
    public class GrowAndVanish : MonoBehaviour
    {
        private Vector3 _from;
        private Vector3 _to;
        private float _seconds = 1f;
        private float _born;

        public void Setup(Vector3 to, float seconds)
        {
            _from = transform.localScale;
            _to = to;
            _seconds = Mathf.Max(0.05f, seconds);
            _born = Time.time;
        }

        private void Update()
        {
            float t = Mathf.Clamp01((Time.time - _born) / _seconds);
            Vector3 world = Vector3.Lerp(_from, _to, t);
            Vector3 parent = transform.parent != null ? transform.parent.lossyScale : Vector3.one;
            transform.localScale = new Vector3(world.x / parent.x, world.y / parent.y, world.z / parent.z);
        }
    }
}
