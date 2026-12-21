using SoulsFormats;
partial class Program
{
    const int extra = lot + 8000;
    const int milestoneBase = 11100540, memoryLot = extra + 20, tearLot = extra + 30;
    static void MakeLot(int t, int w, int key)
    {
        Lot(key++, runes[t], Amount(w));
        if (w >= 5)
            Lot(key++, 10100 + t, w / 5);
        if (w == 15)
            Lot(key++, 10160 + t);
        // Each cleared boss contributes its own independent row, even on earlier arenas.
        for (int boss = 5; boss <= w; boss += 5)
        {
            Lot(key++, Rare(t, boss), 1, 2, Chance(boss));
            Lot(key++, Bonus(t, boss), 1, 2, bonusOdds);
        }
    }
    static void SkipOff(int id, int steps) => I(1003, 1, checked((byte)steps), B(0), B(0), id);
    static void Settlement()
    {
        Lot(extra, 10010);
        Lot(extra + 10, 10020);
        Lot(memoryLot, 10030);
        Lot(tearLot, 8185);
        Goto(18, attempt, 0);
        Goto(0, death);
        Goto(0, finalClear);
        I(1000, 103, B(18));
        Label(0);
        Goto(1, 60000);
        Give(2000);
        Flag(60000);
        Label(1);
        Goto(2, finalClear, 0);
        Goto(2, singleArena);
        Msg(msg + 4);
        Label(2);
        for (int t = 0; t < stageCount; t++)
        {
            Goto(3 + t, lastTier + t, 0);
            for (int first = 0; first <= t; first++)
            {
                int prior = t - first;
                SkipOff(firstTier + first, prior + (prior == 1 ? 3 : 2));
                for (int p = first; p < t; p++)
                    Give(PriorLot(p));
                if (prior == 0)
                    SkipOff(lastWave + 14, 1);
                Give(extra);
                if (prior == 1)
                    SkipOff(lastWave + 14, 1);
                if (prior > 0)
                    Give(extra + 10);
            }
            Label(3 + t);
        }
        for (int t = 0; t < stageCount; t++)
        {
            SkipOff(lastTier + t, 45);
            for (int w = 1; w <= 15; w++)
            {
                SkipOff(lastWave + w - 1, 2);
                Give(PartialLot(t, w));
                Msg(msg + 300 + t * 20 + w);
            }
        }
        Label(18);
        // Permanent unlocks also cover characters who cleared these arenas before 0.15.
        for (int t = 0; t < stageCount; t++)
        {
            byte steps = (byte)(t == 1 ? 3 : 2);
            SkipOff(t == lastStage ? won : Top(t + 1), steps + 1);
            I(1003, 1, steps, B(1), B(0), milestoneBase + t);
            Give(memoryLot);
            if (t == 1) Give(tearLot);
            Flag(milestoneBase + t);
        }
        Flag(singleArena, 0);
        Reset(attempt, finalClear);
        Reset(firstTier, lastWave + 14);
        Flag(death, 0);
        Flag(hubReady);
        Save();
    }
}
