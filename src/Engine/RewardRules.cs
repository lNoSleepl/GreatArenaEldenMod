global using static RewardRules;

internal static class RewardRules
{
    internal static Content.Rewards loot => catalog.Loot;
    internal static readonly int[] runes = loot.Tiers.Select(r=>r.Rune).ToArray();
    internal static int Amount(int w) => loot.Amounts[w-1];
    internal static int PartialLot(int t, int w) => lot + t * 1000 + w * 10;
    internal static int PriorLot(int t) => lot + t * 1000 + 200;
}
