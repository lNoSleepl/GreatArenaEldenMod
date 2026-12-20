using SoulsFormats;
using static System.Console;
using Event = SoulsFormats.EMEVD.Event;
using Inst = SoulsFormats.EMEVD.Instruction;
partial class Program
{
    static string party => target + "../coop/";
    const int shared = 11102200;
    static void Net(int id, int on = 1) => I(2003, 69, B(0), id, B(on));
    static void ToGuest(int label) => I(1003, 105, B(label), (sbyte)1);
    static void HostOnly() => I(1003, 6, B(0), (sbyte)1);
    static void AwaitAny(int start, int count)
    {
        for (int k = 0; k < count; k++)
            IfFlag(start + k, 1, -1);
        I(0, 0, (sbyte)0, B(1), (sbyte)-1);
    }
    static void Share(Inst i)
    {
        if (i.Bank == 2003 && i.ID == 66)
            i.ID = 69;
        else if (i.Bank == 2003 && i.ID == 22)
            i.ID = 63;
    }
    static Event Rebuild(EMEVD s, int id)
    {
        ev = s.Events.Single(x => x.ID == id);
        Check(ev.Parameters.Count == 0, "Cannot replace parameterized event");
        ev.Instructions.Clear();
        return ev;
    }
    static void CoopLobby()
    {
        var s = Built(hub);
        var settle = s.Events.Single(x => x.ID == 11102493);
        // Only the host requests the bundle. The native award command includes clients.
        foreach (var i in settle.Instructions)
        {
            if (i.Bank == 2003 && i.ID == 4)
                i.ID = 36;
            if (i.Bank == 2003 && i.ID == 66 && Int(i.ArgData, 4) != hubReady)
                Share(i);
            if (i.Bank == 2003 && i.ID == 22)
                Share(i);
        }
        Prefix(settle, () => { HostOnly(); Wait(2.0f); });
        Prefix(s.Events.Single(x => x.ID == 11102492), HostOnly);
        var lobby = s.Events.Single(x => x.ID == 11102491);
        foreach (var i in lobby.Instructions)
        {
            if (i.Bank == 2003 && i.ID == 66 && Int(i.ArgData, 4) == yes)
                continue;
            Share(i);
        }
        Prefix(lobby, () => ToGuest(9));
        ev = lobby;
        Label(9);
        AwaitAny(active, 6);
        for (int t = 0; t < 6; t++)
            Goto(10 + t, active + t);
        Stop();
        for (int t = 0; t < 6; t++)
        {
            Label(10 + t);
            I(2003, 23, 11102020);
            Wait(0.25f);
            Warp(stages[t].Map, stages[t].Base + 997);
            Stop();
        }
        s.Write(party + evPath(hub));
    }
    static void CoopPositions(EMEVD s, Arena d, int w)
    {
        var id = d.Base + 2430 + w;
        var group = s.Events.Single(x => x.ID == id).Instructions.Where(i => i.Bank == 2004 && i.ID == 5 && i.ArgData[4] == 1).Select(i => Int(i.ArgData)).ToArray();
        Rebuild(s, id);
        int pick = shared + (w - 1) * 11;
        IfFlag(spawnSignal + w - 1);
        ToGuest(0);
        Reset(randomSlot, randomSlot + 7);
        I(2003, 17, randomSlot, randomSlot + 7, B(1));
        for (int k = 0; k < 8; k++)
        {
            SkipOff(randomSlot + k, group.Length * 2 + 1);
            for (int j = 0; j < group.Length; j++)
            {
                I(1003, 202, B(1), B(0), 10000, Zone(d, k + j * 3), 1);
                Net(pick + 8 + j);
            }
            Net(pick + k);
        }
        Label(0);
        AwaitAny(pick, 8);
        Wait(0.20f);
        foreach (int enemy in group)
        {
            Enable(enemy, 1);
            I(1003, 5, B(1), (sbyte)1);
            I(2004, 28, enemy, 8192);
            I(2004, 34, enemy, B(1), (sbyte)0);
        }
        for (int k = 0; k < 8; k++)
        {
            SkipOff(pick + k, group.Length * 4);
            for (int j = 0; j < group.Length; j++)
            {
                int point = k + j * 3;
                I(1003, 1, B(2), B(1), B(0), pick + 8 + j);
                I(2004, 41, group[j], B(1), Zone(d, point), -1);
                I(1000, 3, B(1));
                I(2004, 41, group[j], B(1), Zone(d, point + 1), -1);
            }
        }
        I(1001, 1, 3);
        Flag(spawnSignal + w - 1, 0);
        Stop();
    }
    static void CoopArena(int t)
    {
        var d = stages[t];
        var s = Built(d.Map);
        var zero = s.Events.Single(x => x.ID == 0);
        Prefix(zero, () => Reset(shared, shared + 164));
        for (int w = 1; w <= 15; w++)
            CoopPositions(s, d, w);
        var watcher = s.Events.Single(x => x.ID == d.Base + 2421);
        // A downed host can spectate. Seamless handles the party wipe and respawn.
        foreach (var i in watcher.Instructions)
            Share(i);
        Prefix(watcher, HostOnly);
        var fight = s.Events.Single(x => x.ID == d.Base + 2420);
        var code = fight.Instructions.ToList();
        Rebuild(s, d.Base + 2420);
        Wait(3f);
        foreach (var i in code)
        {
            var arg = i.ArgData;
            if (i.Bank == 1003 && i.ID == 2 && Int(arg, 4) == death)
                continue;
            if (i.Bank == 4 && i.ID == 0 && Int(arg, 4) == 10000)
                continue;
            if (i.Bank == 1000 && i.ID == 2 && arg[2] == 14)
                continue;
            if (i.Bank == 2003 && i.ID == 66)
            {
                var flag = Int(arg, 4);
                if (flag >= active && flag < active + 6 && arg[8] == 1)
                    Net(death, 0);
                if (flag < spawnSignal || flag >= spawnSignal + 15)
                    Share(i);
            }
            if (i.Bank == 2003 && i.ID == 22)
                Share(i);
            ev.Instructions.Add(i);
        }
        s.Write(party + evPath(d.Map));
    }
    static void BuildCoop()
    {
        Directory.CreateDirectory(party);
        foreach (var p in Directory.EnumerateFiles(target, "*", SearchOption.AllDirectories))
        {
            string rel = Path.GetRelativePath(target, p);
            if (!rel.EndsWith(".dcx") && rel != "regulation.bin")
                continue;
            Directory.CreateDirectory(Path.GetDirectoryName(party + rel));
            File.Copy(p, party + rel, true);
        }
        CoopLobby();
        for (int i = 0; i < 6; i++)
            CoopArena(i);
    }
    static void VerifyCoop()
    {
        Check(File.ReadAllBytes(target + "regulation.bin").SequenceEqual(File.ReadAllBytes(party + "regulation.bin")), "Coop balance");
        var s = EMEVD.Read(party + evPath(hub));
        var awards = s.Events.Single(e => e.ID == 11102493).Instructions;
        Check(awards[0].Bank == 1003 && awards[0].ID == 6 && awards[0].ArgData[1] == 1, "Host payout guard");
        Check(!awards.Any(i => i.Bank == 2003 && i.ID == 4) && awards.Count(i => i.Bank == 2003 && i.ID == 36) == Built(hub).Events.Single(e => e.ID == 11102493).Instructions.Count(i => i.Bank == 2003 && i.ID == 4), "Party rewards");
        var lobby = s.Events.Single(e => e.ID == 11102491).Instructions;
        for (int t = 0; t < 6; t++)
        {
            var d = stages[t];
            s = EMEVD.Read(party + evPath(d.Map));
            Check(lobby.Count(i => i.Bank == 2003 && i.ID == 14 && Int(i.ArgData, 4) == d.Base + 997) == 2, "Host and guest routes");
            Check(!s.Events.Single(e => e.ID == d.Base + 2420).Instructions.Any(i => i.Bank == 1003 && i.ID == 2 && Int(i.ArgData, 4) == death), "Spectator stall");
            for (int w = 1; w <= 15; w++)
            {
                var moves = s.Events.Single(e => e.ID == d.Base + 2430 + w);
                Check(moves.Instructions.Count(i => i.Bank == 2004 && i.ID == 34) == d.Waves[w - 1].Length, "Network update count");
                CheckSharedPositions(moves, d, w);
            }
        }
        WriteLine("Co-op validated: 6 guest routes, 90 shared formations, one host payout path.");
    }
}
