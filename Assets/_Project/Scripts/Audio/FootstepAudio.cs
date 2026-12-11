using System.Collections.Generic;
using SurvivalGame.Combat;
using SurvivalGame.Player;
using SurvivalGame.World;
using UnityEngine;

namespace SurvivalGame.Audio
{
    /// <summary>
    /// Footsteps, landings, mantles and ladder rungs for one character (every computer, sounds only), added beside
    /// <see cref="SurvivalGame.Characters.BeanAnimator"/> by CharacterVisuals. A step sounds each time a foot comes down in the stride; the surface
    /// comes from the island's terrain paint (grass, rock, sand, road) or the material underfoot (wood, sand, stone).
    /// Characters far from the listener are skipped so the voices go to what can be heard.
    /// </summary>
    [RequireComponent(typeof(SurvivalGame.Characters.BeanAnimator))]
    public class FootstepAudio : MonoBehaviour
    {
        [SerializeField] private float _hearingRange = 35f;
        [SerializeField] private float _ladderStepSeconds = 0.42f;

        private static readonly Dictionary<Collider, string> SurfaceOf = new Dictionary<Collider, string>();
        private static readonly string[] TerrainSurfaces = { "sfx_footstep_grass", "sfx_footstep_stone", "sfx_footstep_sand", "sfx_footstep_dirt" };

        private SurvivalGame.Characters.BeanAnimator _locomotion;
        private int _half = -1;
        private bool _wasAirborne;
        private TraversalKind _traversal;
        private float _nextRung;
        private int _mask;
        private Transform _listener;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            SurfaceOf.Clear();
        }

        private void Awake()
        {
            _locomotion = GetComponent<SurvivalGame.Characters.BeanAnimator>();
            _mask = ~LayerMask.GetMask("Character", "UI", "Ignore Raycast");
        }

        private void Update()
        {
            if (_listener == null)
            {
                Camera main = Camera.main;
                _listener = main != null ? main.transform : null;
                if (_listener == null)
                {
                    return;
                }
            }

            if ((transform.position - _listener.position).sqrMagnitude > _hearingRange * _hearingRange)
            {
                _half = -1;
                return;
            }

            TraversalKind traversal = _locomotion.Traversal;
            if (traversal != _traversal)
            {
                if (traversal == TraversalKind.Mantle || traversal == TraversalKind.Vault)
                {
                    Sfx.Play("sfx_mantle", transform.position + Vector3.up);
                }

                _traversal = traversal;
            }

            if (traversal == TraversalKind.Climb)
            {
                if (Time.time >= _nextRung && _locomotion.Speed > 0.3f)
                {
                    _nextRung = Time.time + _ladderStepSeconds;
                    Sfx.Play("sfx_ladder", transform.position + Vector3.up);
                }

                return;
            }

            bool airborne = _locomotion.Airborne > 0.5f;
            if (_wasAirborne && !airborne)
            {
                Sfx.Play("sfx_land", transform.position, 1f);
            }

            _wasAirborne = airborne;
            if (airborne || traversal != TraversalKind.None)
            {
                return;
            }

            int half = Mathf.FloorToInt(_locomotion.Phase / Mathf.PI);
            if (half != _half && _half >= 0 && _locomotion.Gait > 0.35f)
            {
                float loud = Mathf.Lerp(0.45f, 1f, Mathf.Clamp01((_locomotion.Gait - 0.5f) / 2f));
                Sfx.Play(Surface(), transform.position, loud);
            }

            _half = half;
        }

        private string Surface()
        {
            if (!Physics.Raycast(transform.position + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, 1.6f, _mask, QueryTriggerInteraction.Ignore))
            {
                return "sfx_footstep_dirt";
            }

            if (hit.collider is TerrainCollider terrainCollider)
            {
                if (RoadMap.IsRoad(hit.point))
                {
                    return "sfx_footstep_dirt";
                }

                return TerrainSurface(terrainCollider, hit.point);
            }

            if (!SurfaceOf.TryGetValue(hit.collider, out string surface))
            {
                Renderer renderer = hit.collider.GetComponent<Renderer>();
                string material = renderer != null && renderer.sharedMaterial != null ? renderer.sharedMaterial.name : string.Empty;
                surface = material.Contains("Wood") || material.Contains("Chest") || material.Contains("Barn") ? "sfx_footstep_wood"
                    : material.Contains("Sand") ? "sfx_footstep_sand"
                    : material.Contains("Hay") || material.Contains("Thatch") || material.Contains("Ground") ? "sfx_footstep_grass"
                    : "sfx_footstep_stone";
                SurfaceOf[hit.collider] = surface;
            }

            return surface;
        }

        private static string TerrainSurface(TerrainCollider collider, Vector3 point)
        {
            TerrainData data = collider.terrainData;
            Terrain terrain = Terrain.activeTerrain;
            if (data == null || terrain == null || data.alphamapLayers < 1)
            {
                return "sfx_footstep_grass";
            }

            Vector3 local = point - terrain.transform.position;
            int x = Mathf.Clamp((int)(local.x / data.size.x * data.alphamapWidth), 0, data.alphamapWidth - 1);
            int y = Mathf.Clamp((int)(local.z / data.size.z * data.alphamapHeight), 0, data.alphamapHeight - 1);
            float[,,] weights = data.GetAlphamaps(x, y, 1, 1);
            int best = 0;
            for (int layer = 1; layer < weights.GetLength(2) && layer < TerrainSurfaces.Length; layer++)
            {
                if (weights[0, 0, layer] > weights[0, 0, best])
                {
                    best = layer;
                }
            }

            return TerrainSurfaces[best];
        }
    }
}
