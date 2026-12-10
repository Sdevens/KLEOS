using System.Collections.Generic;
using SurvivalGame.Inventory;

namespace SurvivalGame.Economy
{
    /// <summary>
    /// Prices and what a black market stocks. Stock is worked out from a stage and a seed with a fixed random
    /// generator, so the host and every screen get exactly the same list without sending it.
    /// </summary>
    public static class ShopCatalog
    {
        /// <summary>What a player gets back when selling, as a share of the buy price.</summary>
        public const float SellFraction = 0.4f;

        /// <summary>One thing for sale: an item, how many come in the pack and what the pack costs.</summary>
        public readonly struct Offer
        {
            public Offer(ItemDefinition item, int amount, int price)
            {
                Item = item;
                Amount = amount;
                Price = price;
            }

            public ItemDefinition Item { get; }

            public int Amount { get; }

            public int Price { get; }
        }

        // Asset name, price of one, pack size, chance of being stocked in black market 1 and 2.
        private struct Line
        {
            public string Name;
            public int Unit;
            public int Pack;
            public float Stage1;
            public float Stage2;
            public int Stage2Pack;

            public Line(string name, int unit, int pack, float stage1, float stage2, int stage2Pack = 0)
            {
                Name = name;
                Unit = unit;
                Pack = pack;
                Stage1 = stage1;
                Stage2 = stage2;
                Stage2Pack = stage2Pack > 0 ? stage2Pack : pack;
            }
        }

        private static readonly Line[] Lines =
        {
            new Line("Arrow", 2, 10, 1f, 1f, 15),
            new Line("HealingHerbBundle", 25, 1, 1f, 1f),
            new Line("HealingHerbBundle", 23, 3, 0f, 1f),
            new Line("LeatherHelmet", 40, 1, 0.8f, 0.6f),
            new Line("LeatherChestplate", 70, 1, 0.7f, 0.6f),
            new Line("LeatherLeggings", 45, 1, 0.7f, 0.6f),
            new Line("LeatherBoots", 30, 1, 0.8f, 0.6f),
            new Line("Dagger", 30, 1, 0.7f, 0.5f),
            new Line("ShortSword", 45, 1, 0.7f, 0.5f),
            new Line("Spear", 60, 1, 0.5f, 0.5f),
            new Line("Staff", 35, 1, 0.4f, 0.3f),
            new Line("HuntingBow", 55, 1, 0.6f, 0.5f),
            new Line("BronzeSword", 90, 1, 0f, 0.8f),
            new Line("SharpenedDagger", 55, 1, 0.5f, 0.6f),
            new Line("SharpenedShortSword", 75, 1, 0.5f, 0.6f),
            new Line("SharpenedSpear", 100, 1, 0f, 0.6f),
            new Line("SharpenedBronzeSword", 140, 1, 0f, 0.6f),
            new Line("Wood", 3, 5, 0.8f, 0.8f),
            new Line("String", 6, 2, 0.6f, 0.6f),
            new Line("Feather", 4, 4, 0.6f, 0.6f),
            new Line("Herb", 6, 3, 0.6f, 0.6f),
            new Line("MetalScrap", 12, 2, 0.7f, 0.7f),
            new Line("SigilHephaestus", 90, 1, 0.5f, 0.5f),
            new Line("SigilApollo", 80, 1, 0.5f, 0.5f),
            new Line("SigilHermes", 70, 1, 0.5f, 0.5f),
            new Line("SigilDemeter", 85, 1, 0.5f, 0.5f),
            new Line("SigilZeus", 400, 1, 0f, 0f),
            new Line("SigilArtemis", 85, 1, 0.5f, 0.5f),
            new Line("SigilAthena", 80, 1, 0.5f, 0.5f),
            // Earned at challenges, grottos and landmarks only; listed so they sell for a fair price.
            new Line("SigilAres", 180, 1, 0f, 0f),
            new Line("SigilPoseidon", 400, 1, 0f, 0f),
            new Line("SigilHades", 400, 1, 0f, 0f),
            new Line("SigilHeracles", 110, 1, 0f, 0f),
            new Line("SigilAtalanta", 110, 1, 0f, 0f),
            new Line("SigilAsclepius", 110, 1, 0f, 0f),
            new Line("SigilHecate", 110, 1, 0f, 0f),
            new Line("BlessingOfFavor", 120, 1, 0.9f, 1f),
        };

        /// <summary>What one of this item costs to buy. Items not listed are cheap.</summary>
        public static int UnitPrice(ItemDefinition item)
        {
            if (item != null)
            {
                foreach (Line line in Lines)
                {
                    if (line.Name == item.name)
                    {
                        return line.Unit;
                    }
                }
            }

            return 8;
        }

        /// <summary>What the merchant pays for one of this item.</summary>
        public static int SellPrice(ItemDefinition item)
        {
            return System.Math.Max(1, (int)System.Math.Round(UnitPrice(item) * SellFraction));
        }

        /// <summary>The list of offers for a black market. Stage 1 is the first one, 2 the second (better stock).</summary>
        public static List<Offer> BuildOffers(ItemDatabase database, int stage, int seed)
        {
            List<Offer> offers = new List<Offer>();
            if (database == null)
            {
                return offers;
            }

            System.Random random = new System.Random(seed * 7919 + stage * 104729);
            foreach (Line line in Lines)
            {
                float chance = stage >= 2 ? line.Stage2 : line.Stage1;
                double roll = random.NextDouble();
                double jitter = 0.88 + random.NextDouble() * 0.24;
                if (roll >= chance)
                {
                    continue;
                }

                ItemDefinition item = Find(database, line.Name);
                if (item == null)
                {
                    continue;
                }

                int pack = stage >= 2 ? line.Stage2Pack : line.Pack;
                int price = System.Math.Max(1, (int)System.Math.Round(line.Unit * pack * jitter));
                offers.Add(new Offer(item, pack, price));
            }

            return offers;
        }

        private static ItemDefinition Find(ItemDatabase database, string name)
        {
            foreach (ItemDefinition item in database.Items)
            {
                if (item != null && item.name == name)
                {
                    return item;
                }
            }

            return null;
        }
    }
}
