using System.Collections.Generic;
using SurvivalGame.Inventory;
using SurvivalGame.Player;
using SurvivalGame.Trials;

namespace SurvivalGame.Economy
{
    /// <summary>
    /// What a bot buys when it walks past a merchant. It happens in a single moment as the bot passes, so no
    /// bot ever stops to shop: heals first, then arrows (if it has a bow), armor it is missing, then an upgraded
    /// version of a weapon it carries. Host only.
    /// </summary>
    public static class BotShopping
    {
        private const int HealsWanted = 3;
        private const int ArrowsWanted = 25;

        public static void Shop(PlayerIdentity bot, Tunnel tunnel)
        {
            PlayerCredits wallet = bot.GetComponent<PlayerCredits>();
            PlayerInventory inventory = bot.GetComponent<PlayerInventory>();
            if (wallet == null || inventory == null || !wallet.IsServer || !tunnel.MerchantOpen)
            {
                return;
            }

            List<ShopCatalog.Offer> offers = tunnel.GetOffers(inventory.Database);

            // Heals.
            for (int guard = 0; guard < 4; guard++)
            {
                int index = FindOffer(offers, "HealingHerbBundle", wallet.Credits);
                if (index < 0 || CountOf(inventory, "HealingHerbBundle") >= HealsWanted)
                {
                    break;
                }

                wallet.ServerBuy(tunnel, index, out _);
            }

            // Arrows, only if there is a bow to shoot them.
            if (CountOf(inventory, "HuntingBow") > 0 && CountOf(inventory, "Arrow") < ArrowsWanted)
            {
                int index = FindOffer(offers, "Arrow", wallet.Credits);
                if (index >= 0)
                {
                    wallet.ServerBuy(tunnel, index, out _);
                }
            }

            // Armor for an empty body part.
            for (int i = 0; i < offers.Count; i++)
            {
                ItemDefinition item = offers[i].Item;
                if (item.IsArmor && inventory.GetWorn(item.ArmorSlot) == null && wallet.Credits >= offers[i].Price &&
                    wallet.ServerBuy(tunnel, i, out _) && inventory.TryRemove(item, 1))
                {
                    inventory.WearArmor(item);
                }
            }

            // A sigil of a god it does not have yet (while a spell slot is free), then a blessing of Favor.
            SurvivalGame.Magic.PlayerMagic magic = bot.GetComponent<SurvivalGame.Magic.PlayerMagic>();
            if (magic != null)
            {
                for (int i = 0; i < offers.Count; i++)
                {
                    ItemDefinition item = offers[i].Item;
                    if (item.IsSigil && magic.FindSlot(item.God) < 0 && magic.FindSlot(SurvivalGame.Magic.God.None) >= 0 &&
                        wallet.Credits >= offers[i].Price && wallet.ServerBuy(tunnel, i, out _))
                    {
                        magic.ServerEquip(item);
                    }
                }

                int blessing = FindOffer(offers, "BlessingOfFavor", wallet.Credits);
                if (blessing >= 0)
                {
                    wallet.ServerBuy(tunnel, blessing, out _);
                }
            }

            // An upgraded version of a weapon it already carries.
            for (int i = 0; i < offers.Count; i++)
            {
                ItemDefinition upgraded = offers[i].Item;
                ItemDefinition plain = FindPlain(inventory, upgraded);
                if (plain == null || wallet.Credits < offers[i].Price || inventory.GetTotal(plain) == 0)
                {
                    continue;
                }

                if (wallet.ServerBuy(tunnel, i, out _) && inventory.TryRemove(upgraded, 1))
                {
                    inventory.TrySwapWeapon(plain, upgraded, 0);
                }
            }
        }

        private static int FindOffer(List<ShopCatalog.Offer> offers, string name, int credits)
        {
            int best = -1;
            for (int i = 0; i < offers.Count; i++)
            {
                if (offers[i].Item.name == name && offers[i].Price <= credits &&
                    (best < 0 || offers[i].Price / offers[i].Amount < offers[best].Price / offers[best].Amount))
                {
                    best = i;
                }
            }

            return best;
        }

        private static int CountOf(PlayerInventory inventory, string name)
        {
            foreach (ItemDefinition item in inventory.Database.Items)
            {
                if (item != null && item.name == name)
                {
                    return inventory.GetTotal(item);
                }
            }

            return 0;
        }

        // The plain weapon that this item is the sharpened version of, if the bot carries one.
        private static ItemDefinition FindPlain(PlayerInventory inventory, ItemDefinition upgraded)
        {
            foreach (ItemDefinition item in inventory.Database.Items)
            {
                if (item != null && item.SharpenedVersion == upgraded)
                {
                    return item;
                }
            }

            return null;
        }
    }
}
