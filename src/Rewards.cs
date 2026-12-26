using SoulsFormats;
partial class Program
{
    static int seedEligible => FlagRegistry.Start("rewards.seed");
    static void MakeLot(int t, int w, int key)
    {
        Lot(key++, runes[t], Amount(w));
        if (w >= 5)
            Lot(key++, loot.Tiers[t].Stone, w / 5);
        if (w == 15)
            Lot(key++, loot.Tiers[t].Somber);
        // Each cleared boss contributes its own independent row, even on earlier arenas.
        for (int boss = 5; boss <= w; boss += 5)
        {
            Lot(key++, Rare(t, boss), 1, 2, Chance(boss));
            Lot(key++, Bonus(t, boss), 1, 2, bonusOdds);
        }
    }
    static void SkipOff(int id, int steps) => I(1003, 1, checked((byte)steps), B(0), B(0), id);
    static int FirstRuneLot(int t) => extra + 100 + 10 * t;
    static void FirstRuneLots()
    {
        for (int t = 0; t < stageCount; t++)
            Lot(FirstRuneLot(t), 2912, t + 1); // Golden Rune [13], 10,000 each.
    }
    static void FirstClearRewards()
    {
        SkipOff(finalClear, 2 + 2 * stageCount);
        SkipOff(seedEligible, 1 + 2 * stageCount);
        Give(extra);
        for (int t = 0; t < stageCount; t++)
        {
            SkipOff(lastTier + t, 1);
            Give(FirstRuneLot(t));
        }
    }
    // One bundle per Memory arena. Paired tears have separate IDs and can be mixed together.
    static readonly int[][] physick = [
        [250,11002,11004],                    // Flask, half HP and half FP
        [11016,11017,11019,11006,11018],      // Situational effects and resistance
        [11003,11005,11012,11001,11015],      // Second healing halves, load and mobility
        [11021,11022,11023,11024,11000],      // Four offensive stats and maximum HP
        [11028,11029,11030,11031,11014],      // Elements and charged attacks
        [11027,11013,11026,11020,11009],      // Mohg counter, combos, stance break, recovery
        [11007,11008,11010,11011,11025]       // Emergency healing, protection, stamina and free FP
    ];
    static int PhysickLot(int tier) => extra+300+tier*10;
    static void PhysickRewards()
    {
        var rows=Tab("ItemLotParam_map");
        for(int t=1;t<=lastStage;t++)
        {
            int key=PhysickLot(t);
            foreach(int good in physick[t-1])
            {
                // Use the original item receipt on each recipient, including prior saves.
                int receipt=good==250?60020:65000+(good-11000)*10;
                Lot(key,good);
                Set(rows.Rows.Single(r=>r.ID==key),"getItemFlagId",receipt);
                key++;
            }
            SkipOff(Access(t+1,false),1);
            Give(PhysickLot(t));
        }
    }
    static void Settlement()
    {
        FirstRuneLots();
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
            for (int first = 0; first < t; first++)
            {
                int prior = t - first;
                SkipOff(firstTier + first, prior + (prior == 1 ? 2 : 1));
                for (int p = first; p < t; p++)
                    Give(PriorLot(p));
                if (prior == 1)
                    SkipOff(lastWave + 14, 1);
                Give(extra + 10);
            }
            Label(3 + t);
        }
        FirstClearRewards();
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
        PhysickRewards();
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
        Flag(seedEligible,0);
        Flag(singleArena, 0);
        Reset(attempt, finalClear);
        Reset(firstTier, lastWave + 14);
        Flag(death, 0);
        Flag(hubReady);
        Save();
    }
}
