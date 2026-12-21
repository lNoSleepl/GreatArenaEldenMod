using SoulsFormats;
partial class Program
{
    // Each row covers the twelve ordinary waves. Token = zero-based slot + two substitutes.
    // Keep the signature enemies and replace one combatant of a comparable role.
    static readonly string[][][] substitutions = [
        W("0+3660+f 0+3660+4372 0+4161+n 0+4312+e 0+n+4377 0+4372+f 1+4372+4377 0+s+e 1+s+4312 1+4377+f 1+4312+e 1+3702+4372"),
        W("1+4100+3450 1+w+3450 1+3450+4100 1+w+3450 1+4100+w 1+4100+3450 2+w+4280 1+3450+3360 1+4101+3360 2+w+3450 2+4100+3450 2+4101+3450"),
        W("0+g+3703 1+4373+4313 0+3703+g 1+4313+g 0+4373+3703 1+3701+3702 1+4313+3703 1+3701+3704 2+g+3703 1+4313+g 2+4313+3703 2+3703+g"),
        W("1+4381+3470 2+4381+4165 1+3470+4321 1+4321+4165 2+4381+3470 1+3471+4321 2+4000+3470 2+4321+4164 1+3470+4165 2+4381+4321 2+3470+4164 1+4321+4000"),
        W("0+4167+3661 2+3661+4385 2+4376+3661 0+4167+4376 1+3661+4385 1+4166+4483 2+4385+4376 1+4376+4166 2+3661+4385 1+4166+3810 1+4167+4376 2+4316+4166"),
        W("1+4381+4382 1+4314+3950 2+4380+4381 2+4374+4380 2+4382+4381 1+3950+4314 1+3901+3950 1+3970+4374 2+4381+4382 1+4380+4314 1+3900+3950 1+3970+4314"),
        W("0+3500+3510 0+4375+4315 1+4160+4375 1+3510+3500 1+4163+3500 1+3500b+3510 1+3510+4375 1+3510+4163 1+4315+3510 2+3510b+3500 1+4160+4162 2+3500b+4315"),
        W("0+7000+7000b 1+4384+4491 2+4383+4491 2+7000b+4384 1+7000+7000b 2+7000b+7000c 0+3350+3300b 2+7000+7000c 1+3300+3300b 2+4384+7000b 0+3300c+7000c 0+3300+3300b")
    ];
    const int rosterFlags = 11102340, rosterRoll = 11102390;
    static int Choice(int w) => rosterFlags + 3 * (w - 1);
    static int Alternative(Arena d, int w, int option, int players = 1) =>
        d.Base + 4850 + (w - 1) * 8 + (players - 1) * 2 + option - 1;
    static string[] Swap(int t, int w) => substitutions[t][w - 1 - w / 5];
    static int Slot(int t, int w) => w % 5 == 0 ? -1 : int.Parse(Swap(t,w)[0]);
    static int[] Selected(Arena d, int w, int option)
    {
        int first = d.Base + 4600 + d.Waves.Take(w - 1).Sum(x => x.Length);
        var ids = Enumerable.Range(first, d.Waves[w - 1].Length).ToArray();
        if (option > 0) ids[Slot(Array.IndexOf(stages,d),w)] = Alternative(d,w,option);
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
        int slot = Slot(Array.IndexOf(stages,d),w);
        for (int j = 0; j < ids.Length; j++)
        {
            if (j != slot) emit(ids[j], j);
            else for (int v = 0; v < 3; v++)
                WhenSet(Choice(w) + v, () => emit(v == 0 ? ids[j] : Alternative(d,w,v), j));
        }
    }
}
