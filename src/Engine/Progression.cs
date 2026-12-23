global using static Progression;

internal static class Progression
{
    internal static Catalog catalog => Catalog.Current;
    internal static Arena[] stages => catalog.Memory;
    internal static Arena[] ashPath => catalog.Ash;
    internal static Dictionary<string,Unit> pool => catalog.Units;
    internal static int stageCount => stages.Length;
    internal static int lastStage => stageCount-1;
    internal static int Top(int t) => unlocked + t;
    internal static int Access(int tier,bool ash) => tier<=1 ? Top(tier) : (ash ? ashAccess : memoryAccess)+tier;
    internal static int Tier(Arena d) => d.Tier;
    internal static int WaveKey(Arena d,int w)=>msg+(d.AshTier>0?500:100)+Tier(d)*20+w;
    internal static IEnumerable<(int t,Arena d)> Battles() =>
        stages.Concat(ashPath.Skip(1)).Select(d=>(Tier(d),d));

    internal static string[] Escorts(Arena d) => d.Escorts;
    internal static string Elite(Arena d) => d.Elite;
}
