global using static WaveRules;

internal static class WaveRules
{
    internal static readonly string[][] chapters = catalog.Tiers.Select(t=>t.Chapters).ToArray();
    internal static string Chapter(int t, int w, bool ru) => chapters[t][(ru ? 1 : 5) + (w - 1) / 5];
    internal static int CountAtStart(int size, int w, int players) => w == 15 ? 1 : size * players;

    // Total base HP per wave before the arena, wave, boss and +15% modifiers.
    // Split it in proportion to the original NPCs. High-HP imports cannot cause an accidental spike.
    internal static readonly int[][] waveHp = catalog.Tiers.Select(t=>t.Hp).ToArray();
    internal static double WaveShare(Arena d, int t, int w, string key, Func<int,int> hp)
    {
        int total = d.Waves[w - 1].Sum(code => hp(pool[code].Param));
        return (double)hp(pool[key].Param) * waveHp[t][w - 1] / total;
    }
}
