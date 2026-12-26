using SoulsFormats;
using System.Numerics;
using static System.Console;
using Event = SoulsFormats.EMEVD.Event;
partial class Program
{
    static int placements = 0;
    static void CheckColosseumMap(EMEVD s, MSBE map, Arena d)
    {
        if (d.Id!="limgrave_colosseum") return;
        var stock=Map(d.Map);
        Check(map.Parts.Assets.Select(a=>(a.Name,a.ModelName,a.Position,a.Rotation,a.Scale,a.EntityID))
            .SequenceEqual(stock.Parts.Assets.Select(a=>(a.Name,a.ModelName,a.Position,a.Rotation,a.Scale,a.EntityID))) &&
            map.Parts.Collisions.Select(c=>(c.Name,c.ModelName,c.HitFilterID,c.Position,c.Rotation))
            .SequenceEqual(stock.Parts.Collisions.Select(c=>(c.Name,c.ModelName,c.HitFilterID,c.Position,c.Rotation))),
            "Stock Colosseum scenery and collisions");
        Check(!s.Events.Any(e=>e.ID is 45022200 or 45022210 or 45022220 or 45022260) &&
            !s.Events.SelectMany(e=>e.Instructions).Any(i=>i.Bank==2003 && i.ID==54 ||
                i.Bank==2000 && i.ID==6 && Int(i.ArgData,4) is 98005100 or 98005120),"Native match or generator");
        Check(map.Regions.InvasionPoints.Count==0 && map.Events.Generators.Count==0 &&
            map.Regions.Others.All(r=>r.Name.StartsWith("GB_")) &&
            map.Parts.Enemies.All(e=>e.EntityID==Stone(d) || e.EntityGroupIDs.Contains((uint)SpiritTargets(d))) &&
            map.Parts.Players.Single().EntityID==d.Base+ArenaOffset.PlayerEntry &&
            map.Parts.Collisions.Any(c=>c.Name=="h001000" && c.HitFilterID==8) &&
            map.Parts.Assets.Any(a=>a.ModelName=="AEG400_278") &&
            map.Parts.Assets.Any(a=>a.ModelName=="AEG400_279"),"Colosseum floor and entry");
        var regions=map.Regions.GetEntries();
        foreach(var zone in regions.Where(r=>r.Name.StartsWith("GB_")))
            Check(regions.Count(r=>r.RegionID==zone.RegionID)==1 && regions.Count(r=>r.EntityID==zone.EntityID)==1,
                "Colosseum region collision "+zone.Name);
        var actors=map.Parts.Enemies.Where(n=>n.EntityGroupIDs.Contains((uint)SpiritTargets(d))).ToArray();
        Check(actors.Length>0 && !regions.Any(r=>r.Name=="GB_SoloFloor") &&
            actors.All(n=>n.CollisionPartName=="h001000" && (n.DisplayDataStruct.DisplayGroups[0]&1)!=0), "Colosseum floor and visibility");
    }
    static void CheckAshSpawns(EMEVD s, MSBE map, Arena d)
    {
        Check(map.Events.RetryPoints.Count==0,"Unexpected Stake of Marika on "+d.Id);
        if (d.AshTier<=0) return;
        var actors=map.Parts.Enemies.Where(n=>n.EntityGroupIDs.Contains((uint)SpiritTargets(d))).ToArray();
        if(d==Lake) actors=actors.Where(n=>n.EntityID<DuelActor(0)||n.EntityID>DuelActor(champions.Length-1)).ToArray();
        var ids=actors.Select(a=>(int)a.EntityID).ToHashSet();
        var parts=map.Parts.GetEntries();
        var groups=parts.SelectMany(p=>p.EntityGroupIDs).ToHashSet();
        var regions=map.Regions.GetEntries();
        var points=regions.Where(r=>r.Name.StartsWith("GB_Spawn_") || r.Name.StartsWith("GB_Party_")).ToArray();
        Check(actors.Length==ids.Count && actors.All(n=>points.Any(p=>n.Position==p.Position)) &&
            points.Count(p=>p.Name.StartsWith("GB_Spawn_"))==8,d.Id+" initial ring");
        foreach(uint id in actors.Select(n=>n.EntityID).Concat(points.Select(r=>r.EntityID)).Append((uint)ArrivalZone(d)))
            Check(id%10000<5000 && !groups.Contains(id),d.Id+" spawn/group overlap "+id);
        foreach(int entry in new[]{50,0})
        {
            var prefix=s.Events.Single(e=>e.ID==entry).Instructions.TakeWhile(i=>
                !(i.Bank==1003 && i.ID is 2 or 101 && Int(i.ArgData,4)==active+d.Tier)).ToArray();
            foreach(int cmd in new[]{5,1})
                Check(ids.IsSubsetOf(prefix.Where(i=>i.Bank==2004 && i.ID==cmd && i.ArgData[4]==0)
                    .Select(i=>Int(i.ArgData))),d.Id+" early disable "+entry);
        }
        for(int w=1;w<=15;w++)
        {
            var move=s.Events.Single(e=>e.ID==d.Base+ArenaOffset.Position+w);
            Check(move.Instructions.Any(i=>i.Bank==2004 && i.ID==41) &&
                !move.Instructions.Any(i=>i.Bank==2004 && i.ID is 10 or 39 or 42),d.Id+" standard placement");
        }
    }
    static void ValidateMoves(MSBE a, Event e, Arena d, int wave, int[] group)
    {
        var zones = a.Regions.Others.Where(r => r.EntityID >= Zone(d, 0) && r.EntityID <= Zone(d, 7)).ToDictionary(r => (int)r.EntityID);
        const int count = 8;
        Check(zones.Count == count, "Missing spawn zones");
        foreach (var r in zones.Values)
            Check(Vector3.Distance(r.Position, d.Start) > 7f, "Entry distance");
        var ins = e.Instructions;
        var rand = ins.Single(i => i.Bank == 2003 && i.ID == 17 && Int(i.ArgData) == randomSlot).ArgData;
        Check(Int(rand, 4) == randomSlot + 7 && rand[8] == 1, "Random range");
        var variants = new HashSet<int>();
        Check(ins.Count(i => i.Bank == 2003 && i.ID == 17) == (wave % 5 == 0 ? 1 : 2), "Roster RNG count");
        for (int pick = 0; pick < (wave % 5 == 0 ? 1 : 3); pick++)
        for (int slot = 0; slot < count; slot++)
        for (int mask = 0; mask < (1 << d.Waves[wave-1].Length); mask++)
        {
            group = Selected(d,wave,pick);
            var enabled = new List<int>();
            var observed = new List<int>();
            var positions = new Dictionary<int, int>();
            int index = 0;
            for (int j = 0; j < ins.Count; j++)
            {
                var i = ins[j];
                var arg = i.ArgData;
                switch ((i.Bank, i.ID))
                {
                    case (1003, 1):
                        if (Int(arg, 4) != randomSlot + slot && Int(arg,4) != Choice(wave) + pick)
                            j += arg[0];
                        break;
                    case (1003, 202):
                        Check(Int(arg,4)==10000,"Player proximity check");
                        Check(arg[1] == 1 && zones.ContainsKey(Int(arg, 8)), "Near check");
                        if ((mask & (1 << index)) != 0)
                            j += arg[0];
                        index++;
                        break;
                    case (1000, 3):
                        j += arg[0];
                        break;
                    case (2000, 0) when Int(arg,4)==d.Base+hudEvent: observed.Add(Int(arg,8)); break;
                    case (2004, 5) when arg[4]==1: enabled.Add(Int(arg)); break;
                    case (2004, 41):
                        int id=Int(arg);
                        Check(!positions.ContainsKey(id),"Duplicate warp");
                        positions[id]=Int(arg,8);
                        break;
                }
            }
            Check(observed.SequenceEqual(group), "HUD roster");
            Check(enabled.SequenceEqual(group) && positions.Keys.SequenceEqual(group) && positions.Values.Distinct().Count() == group.Length, "Group overlap");
            foreach (var (id, pos) in positions)
            {
                Check(zones.ContainsKey(pos), "Invalid zone");
                foreach (var p in positions.Values.Where(x => x != pos))
                    Check(Vector3.Distance(zones[p].Position, zones[pos].Position) > 5.0f, "Positions too close");
            }
            if (mask == 0)
                variants.Add(positions[group[0]]);
            placements++;
        }
        Check(variants.Count == count, "Spawn variants");
    }
    static List<int> Collect(Event e, HashSet<int> flags)
    {
        var awards = new List<int>();
        var ins = e.Instructions;
        int label(int n) => ins.FindIndex(i => i.Bank == 1014 && i.ID == n);
        for (int j = 0; j < ins.Count; j++)
        {
            var i = ins[j];
            var arg = i.ArgData;
            switch ((i.Bank, i.ID))
            {
                case (1003, 2):
                    if (flags.Contains(Int(arg,4)) == (arg[1] == 1)) return awards;
                    break;
                case (1003, 101):
                    if (flags.Contains(Int(arg, 4)) == (arg[1] == 1))
                        j = label(arg[0]);
                    break;
                case (1000, 103):
                    j = label(arg[0]);
                    break;
                case (1003, 1):
                    if (flags.Contains(Int(arg, 4)) == (arg[1] == 1))
                        j += arg[0];
                    break;
                case (2003, 69):
                case (2003, 66):
                    if (arg[8] == 1)
                        flags.Add(Int(arg, 4));
                    else
                        flags.Remove(Int(arg, 4));
                    break;
                case (2003, 63):
                case (2003, 22):
                    flags.RemoveWhere(x => x >= Int(arg) && x <= Int(arg, 4));
                    break;
                case (2003, 36):
                case (2003, 4):
                    awards.Add(Int(arg));
                    break;
            }
        }
        return awards;
    }
    static void CheckPhysick(Event settlement,Dictionary<int,PARAM.Row> items)
    {
        int V(PARAM.Row r,string name)=>Convert.ToInt32(r[name].Value);
        var receipts=new Dictionary<int,int>();
        for(int t=1;t<=lastStage;t++)
        {
            int key=PhysickLot(t);
            for(int i=0;i<(t==1?3:5);i++)
            {
                var r=items[key++];
                int good=V(r,"lotItemId01"),claim=V(r,"getItemFlagId");
                Check(claim>0 && receipts.TryAdd(claim,good) && V(r,"lotItemCategory01")==1 &&
                    V(r,"lotItemNum01")==1 && V(r,"lotItemBasePoint01")==1000,"Physick bundle");
                Check(items.Values.Any(x=>x.ID!=r.ID && V(x,"getItemFlagId")==claim &&
                    V(x,"lotItemId01")==good && V(x,"lotItemCategory01")==1),"Native Physick receipt "+good);
            }
            Check(!items.ContainsKey(key),"Physick boundary");
        }
        Check(receipts.Values.Order().SequenceEqual(Enumerable.Range(11000,32).Prepend(250)) &&
            physick[0].SequenceEqual(new[]{250,11002,11004}),"Flask and all base game tears");
        for(int memory=0;memory<=lastStage;memory++)
        for(int ash=0;ash<=lastStage;ash++)
        {
            var flags=new HashSet<int>{Top(1),milestoneBase};
            for(int n=1;n<=memory;n++)flags.Add(Access(n+1,false));
            for(int n=1;n<=ash;n++)flags.Add(Access(n+1,true));
            var claimed=new HashSet<int>();
            for(int visit=0;visit<2;visit++)
            {
                var awarded=new List<int>();
                foreach(int id in Collect(settlement,flags).Where(x=>x>=PhysickLot(1)&&x<=PhysickLot(lastStage)))
                    for(int k=id;items.TryGetValue(k,out var r);k++)
                        if(claimed.Add(V(r,"getItemFlagId")))awarded.Add(V(r,"lotItemId01"));
                Check(awarded.SequenceEqual(physick.Take(visit==0?memory:0).SelectMany(x=>x)),"Memory path Physick payout");
            }
        }
        WriteLine("VERIFIED flask, 32 tears, 64 path combinations and repeat claims.");
    }
    static void TestSettlement(EMEVD hubFile, Dictionary<int, PARAM.Row> items)
    {
        var e = hubFile.Events.Single(x => x.ID == settleRun);
        CheckPhysick(e,items);
        var entry = hubFile.Events.Single(x => x.ID == enterHub);
        Check(!entry.Instructions.Any(i => i.Bank == 2003 && i.ID == 4 && Int(i.ArgData) == 2000), "Flasks at entry");
        var progress = new HashSet<int> { Top(0) };
        for (int n = 0; n <= stageCount; n++)
        {
            progress.Add(n == stageCount ? won : Top(n));
            var oldSave = Enumerable.Range(unlocked, Math.Min(n + 1, stageCount)).ToHashSet();
            if (n == stageCount) oldSave.Add(won);
            foreach (var flags in new[] { oldSave, progress })
            {
                var awards = Collect(e, flags);
                int stones = flags == oldSave ? n : Math.Min(n, 1);
                int tears = (flags == oldSave ? n >= 2 : n == 2) ? 1 : 0;
                Check(awards.Count(x => x == memoryLot) == stones && awards.Count(x => x == tearLot) == tears
                    && awards.Count == stones + tears && Collect(e, flags).Count == 0, $"Milestone payout {n}");
            }
        }
        WriteLine("VERIFIED first clears, existing saves and repeated visits for 0-8 completed arenas.");
        int cases = 0;
        foreach (bool old in new[] { true, false })
        {
            foreach (bool single in new[] { false, true })
            for (int first = 0; first < stageCount; first++)
            {
                int length = single ? 15 : 15 * (stageCount - first);
                for (int total = 0; total <= length; total++)
                {
                    for (int outcome = 0; outcome < 3; outcome++)
                    {
                        if (outcome == 2 && total != length)
                            continue;
                        var flags = new HashSet<int> { attempt, firstTier + first };
                        if (single) flags.Add(singleArena);
                        if (old)
                            flags.Add(60000);
                        if (outcome != 0)
                            flags.Add(outcome == 2 ? finalClear : death);
                        var expected = new List<int>();
                        if (outcome != 0 && !old)
                            expected.Add(2000);
                        if (total > 0)
                        {
                            int t = first + (total - 1) / 15, w = (total - 1) % 15 + 1;
                            flags.Add(lastTier + t);
                            flags.Add(lastWave + w - 1);
                            if (outcome != 0)
                            {
                                for (int p = first; p < t; p++)
                                    expected.Add(PriorLot(p));
                                if (total >= 30)
                                    expected.Add(extra + 10);
                                expected.Add(PartialLot(t, w));
                            }
                        }
                        var fresh = new HashSet<int>(flags){seedEligible};
                        var firstAwards = Collect(e, fresh);
                        var runeAwards = firstAwards.Where(id => id >= FirstRuneLot(0) && id <= FirstRuneLot(lastStage));
                        Check(runeAwards.SequenceEqual(outcome == 2 ? new[] { FirstRuneLot(first + (total - 1) / 15) } : Array.Empty<int>()),
                            "First clear rune payout");
                        Check(firstAwards.Count(x=>x==extra)==(outcome==2?1:0) && !fresh.Contains(seedEligible)
                            && Collect(e,fresh).Count==0,"Seed only on first victory");
                        var got = Collect(e, flags);
                        Check(got.SequenceEqual(expected), $"Payment at {first}/{total}/{outcome}: {string.Join(',', got)} expected {string.Join(',', expected)}");
                        Check(flags.Contains(hubReady) && !flags.Contains(attempt) && !flags.Contains(death) && !flags.Contains(finalClear) && !flags.Contains(singleArena), "Receipt cleanup");
                        Check(Collect(e, flags).Count == 0, "Repeat payout");
                        cases++;
                    }
                }
            }
        }
        int v(PARAM.Row r, string key) => Convert.ToInt32(r[key].Value);
        for (int t = 0; t < stageCount; t++)
        {
            var row = items[FirstRuneLot(t)];
            Check(v(row, "lotItemId01") == 2912 && v(row, "lotItemNum01") == t + 1 &&
                v(row, "lotItemCategory01") == 1 && v(row, "lotItemBasePoint01") == 1000, "First clear rune stack");
        }
        foreach (var (key, good) in new[] { (memoryLot, 10030), (tearLot, 8185) })
            Check(v(items[key], "lotItemId01") == good && v(items[key], "lotItemNum01") == 1
                && v(items[key], "lotItemCategory01") == 1, "First clear goods");
        for (int t = 0; t < stageCount; t++)
        for (int w = 1; w <= 16; w++)
        {
            int key = w == 16 ? PriorLot(t) : PartialLot(t, w);
            int count = Math.Min(w, 15);
            var goods = new List<PARAM.Row>();
            while (items.TryGetValue(key++, out var r))
                goods.Add(r);
            Check(v(goods[0], "lotItemId01") == runes[t] && v(goods[0], "lotItemNum01") == Amount(count), "Rune stack");
            if (count >= 5)
                Check(v(goods[1], "lotItemId01") == loot.Tiers[t].Stone && v(goods[1], "lotItemNum01") == count / 5, "Stone stack");
            if (count == 15)
                Check(v(goods[2], "lotItemId01") == loot.Tiers[t].Somber && v(goods[2], "lotItemNum01") == 1, "Somber stone");
            int baseRows = 1 + (count >= 5 ? 1 : 0) + (count == 15 ? 1 : 0);
            Check(goods.Count == baseRows + 2 * (count / 5), "Lot boundary");
            for (int n = 0; n < count / 5; n++)
            {
                var row = goods[baseRows + 2 * n];
                int boss = 5 * (n + 1);
                Check(v(row, "lotItemCategory01") == 2 && v(row, "lotItemId01") == Rare(t, boss)
                    && v(row, "lotItemNum01") == 1 && v(row, "lotItemBasePoint01") == Chance(boss)
                    && v(row, "lotItemBasePoint02") == 1000 - Chance(boss) && v(row, "lotItemId02") == 0, "Rare roll");
                var bonus = goods[baseRows + 2 * n + 1];
                Check(v(bonus,"lotItemCategory01") == 2 && v(bonus,"lotItemId01") == Bonus(t,boss)
                    && v(bonus,"lotItemNum01") == 1 && v(bonus,"lotItemBasePoint01") == bonusOdds
                    && v(bonus,"lotItemBasePoint02") == 1000-bonusOdds && v(bonus,"lotItemId02") == 0, "Bonus roll");
            }
        }
        WriteLine($"VERIFIED {placements} formation paths; {cases} end-of-run cases with second claim check, all 128 bundles.");
    }
}
