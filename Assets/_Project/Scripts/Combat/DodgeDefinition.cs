using System;
using UnityEngine;

namespace SurvivalGame.Combat
{
    /// <summary>
    /// The numbers for one kind of dodge. It lasts as long as the player is in the air,
    /// so a higher dodge is also a longer one.
    /// </summary>
    [Serializable]
    public class DodgeDefinition
    {
        [SerializeField, Min(0f)] private float _staminaCost = 12f;
        [Tooltip("How far it carries the player, in meters.")]
        [SerializeField, Min(0f)] private float _distance = 2.2f;
        [Tooltip("How high it goes, in meters. Higher also means longer in the air.")]
        [SerializeField, Min(0.05f)] private float _height = 0.25f;
        [Tooltip("How long nothing can hit you, from the start of the dodge, in seconds.")]
        [SerializeField, Min(0f)] private float _invulnerability = 0.2f;

        public float StaminaCost => _staminaCost;

        public float Distance => _distance;

        public float Height => _height;

        public float Invulnerability => _invulnerability;
    }
}
