using SoulsFormats;
using static System.Console;
partial class Program
{
    static void CheckHub()
    {
        var s = Built(hub);
        var a = MSBE.Read(target + mapPath(hub));
        var entry = s.Events.Single(x => x.ID == 11102490).Instructions;
        var prompt = s.Events.Single(x => x.ID == 11102491).Instructions;
        var n = entry.Single(i => i.Bank == 2003 && i.ID == 23);
        Check(a.Regions.GetEntries().Any(r => r.EntityID == Int(n.ArgData) && r.GetType().Name == "SpawnPoint"), "No respawn");
        var es = BND4.Read(target + talkPath);
        var reg2 = SFUtil.DecryptERRegulation(target + "regulation.bin");
        var stock = Table("ShopLineupParam", reg2).Rows.Where(x => x.ID >= merchant && x.ID < merchant + 200).ToList();
        Check(stock.Count == 50, "Shop count");
        for (int j = 0; j < 3; j++)
        {
            var npc = a.Parts.Enemies.Single(x => x.EntityID == herald + j);
            if (j == 0)
            {
                var states = ESD.Read(es.Files.Single(x => x.Name.EndsWith("t" + npc.TalkID + ".esd")).Bytes).StateGroups[2147483644];
                Check(states[2].EntryCommands.Count == 2 && states[4].Conditions[0].TargetState == 9 && states[9].EntryCommands[0].CommandID == 11 && Int(states[9].EntryCommands[0].Arguments[0], 1) == yes, "Herald choice");
            }
            if (j > 0)
            {
                var talk = ESD.Read(es.Files.Single(x => x.Name.EndsWith("t" + npc.TalkID + ".esd")).Bytes);
                var open = talk.StateGroups[2147483644][9].EntryCommands.Single();
                int left = Int(open.Arguments[0], 1), right = Int(open.Arguments[1], 1);
                Check(stock.Count(x => x.ID >= left && x.ID <= right) == (j == 1 ? 38 : 12), "Wrong vendor inventory");
            }
        }
        for (int tier = 0; tier < 6; tier++)
        for (int w = 0; w <= 15; w++)
        for (int action = 0; action < 3; action++)
        {
            var flags = Enumerable.Range(unlocked, tier + 1).ToHashSet();
            flags.Add(active + tier);
            flags.Add(death);
            for (int k = 0; k < w; k++)
                flags.Add(cleared + k);
            foreach (var i in entry.TakeWhile(x => x.Bank != 1001))
            {
                if (i.Bank == 2003 && i.ID == 22)
                    flags.RemoveWhere(x => x >= Int(i.ArgData) && x <= Int(i.ArgData, 4));
                if (i.Bank == 2003 && i.ID == 66)
                {
                    if (i.ArgData[8] == 1)
                        flags.Add(Int(i.ArgData, 4));
                    else
                        flags.Remove(Int(i.ArgData, 4));
                }
            }
            Check(flags.Contains(death), "Result lost before payment");
            flags.Remove(death);
            flags.Add(hubReady);
            Check(flags.Contains(unlocked + tier) && !flags.Contains(death) && !flags.Any(x => x >= active && x < cleared + 15), "Death reset");
            int destination = 0;
            if (action == 0)
                flags.Add(yes);
            for (int k = 0; k < prompt.Count; k++)
            {
                var i = prompt[k];
                var arg = i.ArgData;
                if (i.Bank == 1000 && i.ID == 4)
                    break;
                if (i.Bank == 1003 && i.ID == 101 && flags.Contains(Int(arg, 4)) == (arg[1] == 1))
                    k = prompt.FindIndex(x => x.Bank == 1014 && x.ID == arg[0]);
                if (i.Bank == 3 && i.ID == 0 && !flags.Contains(Int(arg, 4)))
                    break;
                if (i.Bank == 2003 && i.ID == 66 && arg[8] == 1)
                    flags.Add(Int(arg, 4));
                if (i.Bank == 2003 && i.ID == 14)
                    destination = Int(arg, 4);
            }
            if (action == 0)
                Check(flags.Contains(firstTier + tier) && flags.Contains(attempt), "New run flags");
            Check(destination == (action == 0 ? stages[tier].Base + 997 : 0), "Dialog exit");
        }
        Check(a.Regions.Others.Any(x => x.EntityID == portal), "Balcony");
        foreach (int flag in new[] { gear, smith, spiritsOpen })
        {
            Check(Built(stages[0].Map).Events.Single(x => x.ID == stages[0].Base + 2420).Instructions.Any(i => i.Bank == 2003 && i.ID == 66 && Int(i.ArgData, 4) == flag), "Unlock");
            Check(entry.Any(i => i.Bank == 1003 && i.ID == 101 && Int(i.ArgData, 4) == flag), "Gate");
        }
        WriteLine("VERIFIED 288 hub paths, death reset, 3 NPCs, 2 shop ranges and spawn point.");
    }
}
