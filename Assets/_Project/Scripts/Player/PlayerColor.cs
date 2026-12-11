using Unity.Netcode;
using UnityEngine;

namespace SurvivalGame.Player
{
    /// <summary>
    /// Gives each player a different color, by seat number, so everyone sees the same one.
    /// </summary>
    [RequireComponent(typeof(PlayerIdentity))]
    public class PlayerColor : NetworkBehaviour
    {
        // Stepping through the rainbow by this amount keeps giving new colors.
        private const float GoldenRatio = 0.618034f;

        [Tooltip("Colors in join order. Extra players get generated colors.")]
        [SerializeField] private Color[] _palette =
        {
            new Color(0.20f, 0.45f, 0.95f), // blue
            new Color(0.90f, 0.20f, 0.20f), // red
            new Color(0.25f, 0.75f, 0.30f), // green
            new Color(0.98f, 0.82f, 0.15f), // yellow
            new Color(0.60f, 0.25f, 0.85f), // purple
            new Color(0.98f, 0.50f, 0.10f), // orange
            new Color(0.15f, 0.85f, 0.90f), // cyan
            new Color(1.00f, 0.50f, 0.75f), // pink
        };

        // Runs once the seat number is known.
        protected override void OnNetworkPostSpawn()
        {
            ApplyColor(GetComponent<PlayerIdentity>().Slot);
        }

        private void ApplyColor(int slot)
        {
            Color color = slot < _palette.Length
                ? _palette[slot]
                : Color.HSVToRGB(Mathf.Repeat(slot * GoldenRatio, 1f), 0.6f, 0.8f);
            SurvivalGame.Characters.CharacterVisuals visuals = GetComponent<SurvivalGame.Characters.CharacterVisuals>();
            if (visuals != null)
            {
                visuals.SetColor(color);
            }
        }
    }
}
