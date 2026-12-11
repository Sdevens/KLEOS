using System.Collections.Generic;
using SurvivalGame.Match;
using SurvivalGame.Menus;
using SurvivalGame.Player;
using SurvivalGame.UI;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalGame.Fates
{
    /// <summary>
    /// Who cut whose thread: "Killer [scissors] Victim  (weapon)" rows at the top right, under the credits and arrows
    /// column, newest on top, each fading after <see cref="RowSeconds"/>. Your own name is gold, a death caused by a mob
    /// or the gods names them instead. Fed by <see cref="MatchManager.DeathShown"/> on every computer. Made by
    /// <see cref="FatesBootstrap"/>.
    /// </summary>
    public class KillFeed : MonoBehaviour
    {
        public const float RowSeconds = 7f;

        private class Row
        {
            public RectTransform Rect;
            public CanvasGroup Group;
            public Text Killer;
            public Image Scissors;
            public Text Victim;
            public float Born;
        }

        private readonly List<Row> _rows = new List<Row>();
        private RectTransform _column;
        private CanvasGroup _all;

        private void Awake()
        {
            Canvas canvas = HudLayout.CreateCanvas("Kill Feed", transform, 35);
            _all = canvas.gameObject.AddComponent<CanvasGroup>();
            _all.blocksRaycasts = false;
            _column = new GameObject("Rows", typeof(RectTransform)).GetComponent<RectTransform>();
            _column.SetParent(canvas.transform, false);
            HudLayout.Place(_column, new Vector2(0f, 1f), new Vector2(0f, 1f), HudLayout.KillFeedTop, HudLayout.KillFeedRow);
        }

        private void OnEnable()
        {
            MatchManager.DeathShown += HandleDeath;
        }

        private void OnDisable()
        {
            MatchManager.DeathShown -= HandleDeath;
        }

        private void HandleDeath(ulong victimObjectId, string killer, string source)
        {
            string victim = NameOf(victimObjectId, out bool victimIsMe);
            string killerName = string.IsNullOrEmpty(killer) ? "the Fates" : killer;
            bool killerIsMe = LocalName().Length > 0 && killerName == LocalName();

            Row row = MakeRow();
            row.Killer.text = killerName;
            row.Killer.color = killerIsMe ? HudLayout.Gold : HudLayout.Parchment;
            row.Victim.text = string.IsNullOrEmpty(source) ? victim : $"{victim} <size=14><color=#B8AE98>({source})</color></size>";
            row.Victim.color = victimIsMe ? HudLayout.Crimson : HudLayout.Muted;
            row.Born = Time.unscaledTime;
            _rows.Insert(0, row);
            while (_rows.Count > HudLayout.KillFeedRows)
            {
                Destroy(_rows[_rows.Count - 1].Rect.gameObject);
                _rows.RemoveAt(_rows.Count - 1);
            }
        }

        private void Update()
        {
            _column.anchoredPosition = HudLayout.KillFeedTop + HudLayout.ColumnShift;
            bool menuOpen = MenuManager.Instance != null && MenuManager.Instance.IsOpen;
            _all.alpha = Mathf.MoveTowards(_all.alpha, menuOpen ? 0f : 1f, Time.unscaledDeltaTime * 6f);

            float now = Time.unscaledTime;
            for (int i = _rows.Count - 1; i >= 0; i--)
            {
                Row row = _rows[i];
                float age = now - row.Born;
                if (age > RowSeconds)
                {
                    Destroy(row.Rect.gameObject);
                    _rows.RemoveAt(i);
                    continue;
                }

                // Slides into its place and fades in, then out at the end.
                row.Group.alpha = Mathf.Clamp01(Mathf.Min(age / 0.2f, (RowSeconds - age) / 0.8f));
                Vector2 target = new Vector2(0f, -i * (HudLayout.KillFeedRow.y + 4f));
                row.Rect.anchoredPosition = Vector2.Lerp(row.Rect.anchoredPosition, target, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 14f));

                // The scissors snap shut once when the row appears.
                float snap = Mathf.Clamp01(age / 0.25f);
                row.Scissors.rectTransform.localScale = new Vector3(1f, Mathf.Lerp(1.35f, 1f, snap), 1f);
            }
        }

        private Row MakeRow()
        {
            Image back = HudLayout.Box(_column, "Kill", HudLayout.PanelSoft);
            RectTransform rect = back.rectTransform;
            HudLayout.Place(rect, Vector2.one, Vector2.one, new Vector2(0f, 12f), HudLayout.KillFeedRow);
            CanvasGroup group = back.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;

            float half = (HudLayout.KillFeedRow.x - 40f) * 0.5f;
            Text killer = HudLayout.Text(rect, "Killer", 17, HudLayout.Parchment, TextAnchor.MiddleRight);
            killer.horizontalOverflow = HorizontalWrapMode.Overflow;
            HudLayout.Place(killer.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(6f, 0f), new Vector2(half - 6f, 28f));

            Image scissors = HudLayout.Box(rect, "Scissors", HudLayout.Crimson);
            scissors.sprite = FatesArt.Scissors;
            scissors.preserveAspect = true;
            HudLayout.Place(scissors.rectTransform, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(half + 20f, 0f), new Vector2(26f, 26f));

            Text victim = HudLayout.Text(rect, "Victim", 17, HudLayout.Muted, TextAnchor.MiddleLeft);
            victim.horizontalOverflow = HorizontalWrapMode.Overflow;
            HudLayout.Place(victim.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(half + 36f, 0f), new Vector2(half, 28f));

            return new Row { Rect = rect, Group = group, Killer = killer, Scissors = scissors, Victim = victim };
        }

        private static string NameOf(ulong objectId, out bool isMe)
        {
            isMe = false;
            NetworkManager network = NetworkManager.Singleton;
            if (network != null && network.SpawnManager != null &&
                network.SpawnManager.SpawnedObjects.TryGetValue(objectId, out NetworkObject found))
            {
                PlayerIdentity player = found.GetComponent<PlayerIdentity>();
                if (player != null)
                {
                    isMe = player.IsLocalHuman;
                    return player.DisplayName;
                }
            }

            return "someone";
        }

        private static string LocalName()
        {
            foreach (PlayerIdentity player in PlayerIdentity.All)
            {
                if (player.IsLocalHuman)
                {
                    return player.DisplayName;
                }
            }

            return string.Empty;
        }
    }
}
