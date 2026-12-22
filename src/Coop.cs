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
        AwaitAny(active, stageCount);
        for (int t = 0; t < stageCount; t++)
            Goto(10 + t, active + t);
        Stop();
        for (int t = 0; t < stageCount; t++)
        {
            Label(10 + t);
            I(2003, 23, 11102020);
            Wait(0.25f);
            Warp(stages[t].Map, stages[t].Base + 997);
            Stop();
        }
        s.Write(party + evPath(hub));
    }
    static void CoopArena(int t)
    {
        var d = stages[t];
        var s = Built(d.Map);
        var zero = s.Events.Single(x => x.ID == 0);
        var teams = PreparePartyMap(d, t);
        Prefix(zero, () =>
        {
            Reset(rosterFlags, rosterFlags + 44);
            Reset(partyFlags, phases + 3);
            Reset(shared, shared + 15 * rotations - 1);
            foreach (var f in teams.SelectMany(team => team).Where(f => f.Id != f.Source))
            {
                Enable(f.Id, 0);
                Brain(f.Id, 0);
            }
        });
        for (int w = 1; w <= 15; w++)
            CoopPositions(s, d, t, w, teams[w - 1]);
        var watcher = s.Events.Single(x => x.ID == d.Base + 2421);
        // A downed host can spectate. Seamless handles the party wipe and respawn.
        foreach (var i in watcher.Instructions)
            Share(i);
        Prefix(watcher, HostOnly);
        var fight = s.Events.Single(x => x.ID == d.Base + 2420);
        var code = fight.Instructions.ToList();
        Rebuild(s, d.Base + 2420);
        Wait(3f);
        // The wave event now owns AI, boss bars, and the entire kill gate.
        bool inCombat = false;
        int replaced = 0;
        foreach (var i in code)
        {
            var arg = i.ArgData;
            if (inCombat)
            {
                if (!(i.Bank == 2003 && i.ID == 66 && Int(arg, 4) >= cleared && Int(arg, 4) < cleared + 15))
                    continue;
                inCombat = false;
                replaced++;
            }
            if (i.Bank == 3 && i.ID == 0 && Int(arg, 4) >= spawnSignal && Int(arg, 4) < spawnSignal + 15)
                inCombat = true;
            if (i.Bank == 1003 && i.ID == 2 && Int(arg, 4) == death)
                continue;
            if (i.Bank == 4 && i.ID == 0 && Int(arg, 4) == 10000)
                continue;
            if (i.Bank == 1000 && i.ID == 2 && arg[2] == 14)
                continue;
            if (i.Bank == 2003 && i.ID == 66)
            {
                var flag = Int(arg, 4);
                if (flag >= active && flag < active + stageCount && arg[8] == 1)
                    Net(death, 0);
                if (flag < spawnSignal || flag >= spawnSignal + 15)
                    Share(i);
            }
            if (i.Bank == 2003 && i.ID == 22)
                Share(i);
            ev.Instructions.Add(i);
        }
        Check(replaced == 15 && !inCombat, "Coop wave conversion");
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
        for (int i = 0; i < stageCount; i++)
            CoopArena(i);
    }
    static void VerifyCoop()
    {
        Check(File.ReadAllBytes(target + "regulation.bin").SequenceEqual(File.ReadAllBytes(party + "regulation.bin")), "Coop balance");
        var s = EMEVD.Read(party + evPath(hub));
        VerifyStory(party,SFUtil.DecryptERRegulation(party+"regulation.bin"));
        CheckGrace(s, MSBE.Read(party + mapPath(hub)));
        Check(File.ReadAllBytes(target + graceTalk).SequenceEqual(File.ReadAllBytes(party + graceTalk)), "Party grace dialogue");
        Check(File.ReadAllBytes(target + talkPath).SequenceEqual(File.ReadAllBytes(party + talkPath)), "Party level-up dialogue");
        var awards = s.Events.Single(e => e.ID == 11102493).Instructions;
        Check(awards[0].Bank == 1003 && awards[0].ID == 6 && awards[0].ArgData[1] == 1, "Host payout guard");
        Check(!awards.Any(i => i.Bank == 2003 && i.ID == 4) && awards.Count(i => i.Bank == 2003 && i.ID == 36) == Built(hub).Events.Single(e => e.ID == 11102493).Instructions.Count(i => i.Bank == 2003 && i.ID == 4), "Party rewards");
        var lobby = s.Events.Single(e => e.ID == 11102491).Instructions;
        for (int t = 0; t < stageCount; t++)
        {
            var d = stages[t];
            s = EMEVD.Read(party + evPath(d.Map));
            Check(lobby.Count(i => i.Bank == 2003 && i.ID == 14 && Int(i.ArgData, 4) == d.Base + 997) == 2, "Host and guest routes");
            Check(!s.Events.Single(e => e.ID == d.Base + 2420).Instructions.Any(i => i.Bank == 1003 && i.ID == 2 && Int(i.ArgData, 4) == death), "Spectator stall");
            var map = MSBE.Read(party + mapPath(d.Map));
            for (int w = 1; w <= 15; w++)
            {
                var moves = s.Events.Single(e => e.ID == d.Base + 2430 + w);
                CheckPartyWave(s, map, moves, d, w);
            }
        }
        WriteLine($"Simulated {partyChecks} co-op encounters with host and guest.");
        WriteLine("Co-op validated: 8 guest routes, 120 party waves, one host payout path.");
    }
}
