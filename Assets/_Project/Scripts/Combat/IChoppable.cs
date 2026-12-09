using UnityEngine;

namespace SurvivalGame.Combat
{
    /// <summary>
    /// A hit target that only the wood axe's chop can hurt, such as a tree.
    /// </summary>
    public interface IChoppable
    {
        /// <summary>False while it is already felled and waiting to grow back.</summary>
        bool CanBeChopped { get; }
    }
}
