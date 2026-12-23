global using static MerchantRules;

internal static class MerchantRules
{
    // Price is in runes per item. Rank 1-24 corresponds to three unlocks per arena.
    internal record Offer(int Rank, int Type, int Id, int Price, bool BossWeapon, int Vendor)
    {
        public int Tier => (Rank - 1) / 3;
        public int Step => (Rank - 1) % 3;
        public int Wave => BossWeapon ? (Step + 1) * 5 : Step == 0 ? (Tier == 0 ? 1 : 0) : Step * 5;
        public int Release => Wave == 15 ? (Tier == lastStage ? won : Top(Tier + 1)) : StockFlag(Tier, Wave / 5);
    }
    internal static readonly string[] vendors = catalog.Vendors.Select(v=>v.Name).ToArray();
    internal static readonly string[] equipTables = ["EquipParamWeapon","EquipParamProtector","EquipParamAccessory","EquipParamGoods","EquipParamGem"];
    internal static readonly int[] income = loot.Tiers.Select(r=>r.Value).ToArray();
    internal static int[] dropOdds => loot.OddsPerThousand;
    internal static int bonusOdds => loot.BonusPerThousand;
    internal static int[] WeaponIds(string[] keys) => keys.Select(key=>catalog.Items[key].Id).ToArray();
    internal static readonly int[][] rareWeapons = loot.Tiers.Select(r=>WeaponIds(r.Rare)).ToArray();
    internal static readonly int[][] bonusWeapons = loot.Tiers.Select(r=>WeaponIds(r.Bonus)).ToArray();
    internal static int Bonus(int t, int wave) => bonusWeapons[t][wave / 5 - 1];
    internal static int StockFlag(int tier, int step) => tier == 0
        ? new[] { gear, smith, spiritsOpen }[step]
        : step == 0 ? Top(tier) : tier >= 6 ? lateStock + (tier - 6) * 2 + step - 1 : stockBase + (tier - 1) * 2 + step - 1;
    internal static int VendorFlag(int j) => StockFlag(0,catalog.Vendors[j-1].UnlockWave/5);
    internal static int Rare(int tier, int w) => rareWeapons[tier][w / 5 - 1];
    internal static int Chance(int w) => dropOdds[w / 5 - 1];
    internal static string OddsText(int w) => w % 5 == 0 ? $"{Chance(w) / 10.0}%" : "";
    internal static readonly Offer[] stockList = catalog.Stock.Select(row => {
        var item = catalog.Items[row.Item];
        return new Offer(row.Rank,item.Type,item.Id,row.Price,row.BossWeapon,
            Array.FindIndex(catalog.Vendors,v=>v.Id==row.Vendor));
    }).ToArray();
}
