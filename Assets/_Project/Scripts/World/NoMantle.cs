using UnityEngine;

namespace SurvivalGame.World
{
    /// <summary>
    /// Put on anything (or a parent of it) that players must not mantle or vault onto or over, whatever its height:
    /// barriers, the arena's edge, set pieces. Checked by <see cref="SurvivalGame.Player.PlayerTraversal"/>.
    /// </summary>
    public class NoMantle : MonoBehaviour
    {
    }
}
