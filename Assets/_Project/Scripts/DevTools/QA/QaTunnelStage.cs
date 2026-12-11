using System.Collections;
using System.Collections.Generic;
using SurvivalGame.Combat;
using SurvivalGame.Economy;
using SurvivalGame.Inventory;
using SurvivalGame.Magic;
using SurvivalGame.Player;
using SurvivalGame.Trials;
using UnityEngine;

namespace SurvivalGame.DevTools.QA
{
    /// <summary>
    /// The step between two trials, walked for real: the entry window (damage off, gates open), walking a tunnel into its
    /// hidden corridor (the seamless swap), the merchant (buy, sell, screen), sealing, the next area loading, the far exit
    /// opening, walking out into the next area, and the next trial starting.
    /// </summary>
    public static class QaTunnelStage
    {
        public static IEnumerator Run(QaContext c, TunnelGroup group)
        {
            LocalPlayer player = Dev.Player;
            bool city = group == TunnelGroup.CityWall;
            TrialPhase window = city ? TrialPhase.Window1 : TrialPhase.Window2;
            TrialPhase next = city ? TrialPhase.Trial2 : TrialPhase.Trial3;
            QaWalker.Drive(true);
            Dev.GodMode = true;
            int creditsInTrial = player.GetComponent<PlayerCredits>().Credits;
            Dev.EndStep();
            yield return c.WaitUntil(() => QaGame.Phase == window, 10f);
            if (!c.Check($"{window} opens", c.LastWaitOk, QaGame.Phase.ToString()))
            {
                c.Blocked = true;
                c.BlockedReason = $"{window} did not open";
                yield break;
            }

            TrialManager trials = QaGame.Trials;
            yield return c.Wait(0.3f);
            c.Check("Surviving the trial pays 40 credits", player.GetComponent<PlayerCredits>().Credits - creditsInTrial == 40,
                $"{creditsInTrial} -> {player.GetComponent<PlayerCredits>().Credits}");
            c.Check("Damage is off during the window", !Health.DamageEnabled && trials.IsPeaceful);
            int open = 0;
            int reachable = 0;
            foreach (Tunnel tunnel in Tunnel.All)
            {
                if (tunnel.Group == group && tunnel.IsReachable)
                {
                    reachable++;
                    open += tunnel.Mode == TunnelMode.Open ? 1 : 0;
                }
            }

            c.Check("Every reachable tunnel is open", reachable > 0 && open == reachable, $"{open} of {reachable}");
            c.Check("The window says what to do", trials.Instruction(player.GetComponent<PlayerIdentity>()).Length > 0,
                trials.Instruction(player.GetComponent<PlayerIdentity>()));
            yield return c.Shot(city ? "window1" : "window2");

            Tunnel chosen = QaGame.ReachableTunnel(group, Dev.Position);
            if (!c.Check("A reachable tunnel exists", chosen != null))
            {
                c.Blocked = true;
                c.BlockedReason = "no tunnel";
                yield break;
            }

            Dev.TeleportTo(chosen.transform.TransformPoint(0f, 0f, -7f), chosen.transform.eulerAngles.y);
            yield return c.Wait(0.4f);
            int deepest = 0;
            yield return QaWalker.FollowTunnel(chosen, chosen.HallIndex, 30f, space => deepest = Mathf.Max(deepest, space));
            c.Check("Walking in swaps you into the hidden corridor", deepest == 2 && chosen.SpaceOf(Dev.Position) == 2,
                $"deepest space {deepest}, now {chosen.SpaceOf(Dev.Position)}");
            c.CheckRange("You reach the hall", Vector3.Distance(Dev.Position, chosen.HallPoint), 0f, 2.5f, " m");

            yield return Merchant(c, player, chosen);

            int favor = player.GetComponent<PlayerMagic>().Favor;
            TrialPhase transit = city ? TrialPhase.Transit1 : TrialPhase.Transit2;
            if (QaGame.Match.IsSolo)
            {
                // Alone, stepping inside means everyone is inside: the window closes at once.
                c.Check("Everyone inside: the window closes early", QaGame.Phase == transit, QaGame.Phase.ToString());
            }
            else if (QaGame.Phase == window)
            {
                Dev.EndStep();
                yield return c.WaitUntil(() => QaGame.Phase == transit, 10f);
                c.Check("The window closes", c.LastWaitOk, QaGame.Phase.ToString());
            }
            if (city)
            {
                yield return c.WaitUntil(() => QaGame.IsSceneLoaded("City") && !QaGame.IsSceneLoaded("Outskirts"), 60f);
                c.Check("The City loads and the Outskirts unload", c.LastWaitOk);
            }

            yield return c.WaitUntil(() => chosen.Mode == TunnelMode.Through, 60f);
            c.Check("The far exit opens", c.LastWaitOk, chosen.Mode.ToString());
            yield return c.Shot(city ? "passage1" : "passage2");

            deepest = 0;
            yield return QaWalker.FollowTunnel(chosen, chosen.ExitIndex, 30f, space => deepest = Mathf.Max(deepest, space), chosen.HallIndex);
            c.Check("Walking on swaps you into the exit nook", deepest == 3, $"deepest space {deepest}");
            yield return QaWalker.WalkTo(chosen.ExitOutside, 1f, 8f);
            Vector3 at = Dev.Position;
            float radius = new Vector2(at.x, at.z).magnitude;
            c.Check("You come out into the next area", chosen.SpaceOf(at) == 0 && radius < (city ? 376f : 75f), $"r {radius:0} m");

            yield return c.WaitUntil(() => QaGame.Phase == next, 30f);
            c.Check($"{next} starts after the countdown", c.LastWaitOk, QaGame.Phase.ToString());
            yield return c.Wait(0.5f);
            c.Check("Damage is back on", Health.DamageEnabled);
            c.Check("A new trial gives +1 Favor", player.GetComponent<PlayerMagic>().Favor == Mathf.Min(5, favor + 1),
                $"{favor} -> {player.GetComponent<PlayerMagic>().Favor}");
            c.Human(city ? "Tunnel swaps by eye (city wall)" : "Tunnel swaps by eye (colosseum)",
                "Walk a tunnel yourself: no flicker or jump at either swap; the hall and stall read well.");
        }

        private static IEnumerator Merchant(QaContext c, LocalPlayer player, Tunnel tunnel)
        {
            PlayerCredits wallet = player.GetComponent<PlayerCredits>();
            PlayerInventory inventory = player.Inventory;
            c.Check("The merchant is open in the hall", tunnel.MerchantOpen);
            Dev.TeleportTo(DevPlaces.MerchantSpot(tunnel), tunnel.transform.eulerAngles.y + 180f);
            yield return c.Wait(0.4f);
            Dev.AddCredits(600);
            List<ShopCatalog.Offer> offers = tunnel.GetOffers(inventory.Database);
            c.Check("The merchant has stock", offers.Count >= 5, $"{offers.Count} offers");
            int pick = -1;
            for (int i = 0; i < offers.Count; i++)
            {
                if (offers[i].Item.Type != ItemType.Blessing && offers[i].Item.Type != ItemType.Sigil && offers[i].Price <= wallet.Credits)
                {
                    pick = i;
                    break;
                }
            }

            if (pick >= 0)
            {
                ShopCatalog.Offer offer = offers[pick];
                int before = wallet.Credits;
                int had = inventory.GetTotal(offer.Item);
                bool bought = wallet.ServerBuy(tunnel, pick, out string message);
                c.Check($"Buying {offer.Item.DisplayName} works", bought && wallet.Credits == before - offer.Price &&
                    inventory.GetTotal(offer.Item) >= had + offer.Amount, message);

                int pouch = -1;
                for (int i = 0; i < inventory.PouchCount; i++)
                {
                    if (inventory.GetPouchStack(i).ItemId == inventory.Database.GetId(offer.Item))
                    {
                        pouch = i;
                    }
                }

                if (pouch >= 0)
                {
                    before = wallet.Credits;
                    bool sold = wallet.ServerSell(tunnel, false, pouch, 1, out message);
                    c.Check("Selling pays credits back", sold && wallet.Credits > before, $"{message} ({before} -> {wallet.Credits})");
                }
                else
                {
                    c.Skip("Selling pays credits back", "the bought item went straight into a slot");
                }
            }
            else
            {
                c.Check("Something affordable to buy", false);
            }

            MerchantUi.Open(tunnel);
            yield return c.WaitReal(0.6f);
            c.Check("The merchant screen opens", MerchantUi.IsShown);
            yield return c.Shot("merchant");
            MerchantUi.Close();
            yield return c.WaitReal(0.2f);
            QaWalker.Face(tunnel.RoutePoint(tunnel.HallIndex + 1));
        }
    }
}
