using SoulsFormats;
partial class Program
{
    static int Choice(int w) => rosterFlags + 3 * (w - 1);
    static int Alternative(Arena d, int w, int option, int players = 1) =>
        d.SpawnBase + ArenaOffset.Alternatives + (w - 1) * 8 + (players - 1) * 2 + option - 1;
    static int Slot(Arena d,int w) => (d.Variants[w-1]?.Slot ?? 0)-1;
    static int[] Selected(Arena d, int w, int option)
    {
        int first = d.SpawnBase + ArenaOffset.Actors + d.Waves.Take(w - 1).Sum(x => x.Length);
        var ids = Enumerable.Range(first, d.Waves[w - 1].Length).ToArray();
        if (option > 0) ids[Slot(d,w)] = Alternative(d,w,option);
        return ids;
    }
    static void ChooseRoster(int w, bool online)
    {
        if (w % 5 == 0) return;
        int start = online ? rosterRoll : Choice(w);
        Reset(start, start + 2);
        I(2003, 17, start, start + 2, B(1));
        if (!online) return;
        for (int v = 0; v < 3; v++)
        {
            SkipOff(start + v, 1);
            Net(Choice(w) + v);
        }
    }
    static void WhenSet(int flag, Action emit)
    {
        int start = ev.Instructions.Count;
        emit();
        ev.Instructions.Insert(start, new EMEVD.Instruction(1003, 1,
            new object[] { checked((byte)(ev.Instructions.Count - start)), B(0), B(0), flag }));
    }
    static void ForRoster(Arena d, int w, int[] ids, Action<int,int> emit)
    {
        int slot = Slot(d,w);
        for (int j = 0; j < ids.Length; j++)
        {
            if (j != slot) emit(ids[j], j);
            else for (int v = 0; v < 3; v++)
                WhenSet(Choice(w) + v, () => emit(v == 0 ? ids[j] : Alternative(d,w,v), j));
        }
    }
}
