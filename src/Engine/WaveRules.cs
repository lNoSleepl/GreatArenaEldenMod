global using static WaveRules;

internal static class WaveRules
{
    internal static readonly string[][] chapters = catalog.Tiers.Select(t=>t.Chapters).ToArray();
    internal static string Chapter(int t, int w, bool ru) => chapters[t][(ru ? 1 : 5) + (w - 1) / 5];
    // Bosses lead the roster. Other species are fixed escorts, even in a solo session.
    internal static int BossCount(Arena d, int w)
    {
        var group = d.Waves[w - 1];
        return group.TakeWhile(code => code == group[0]).Count();
    }
    internal static int CountAtStart(Arena d, int w, int players)
    {
        int size = d.Waves[w - 1].Length;
        if (w == 15) return size;
        return w % 5 == 0 ? size + (players - 1) * BossCount(d,w) : size * players;
    }

    // Total base HP per wave before the arena, wave, boss and +15% modifiers.
    // Split it in proportion to the original NPCs. High-HP imports cannot cause an accidental spike.
    internal static readonly int[][] waveHp = catalog.Tiers.Select(t=>t.Hp).ToArray();
    internal static double WaveShare(Arena d, int t, int w, string key, Func<int,int> hp)
    {
        int total = d.Waves[w - 1].Sum(code => hp(pool[code].Param));
        return (double)hp(pool[key].Param) * waveHp[t][w - 1] / total;
    }
}
