using SoulsFormats;
using Event = SoulsFormats.EMEVD.Event;
partial class Program
{
    // All choices are latched per wave. Late network updates cannot change its roster.
    const int partyFlags = 11102900, complete = 11102960, phases = 11102975;
    const int places = 12;
    static int PartyFlag(int w) => partyFlags + 4 * (w - 1);
    static int Formation(int w) => shared + places * (w - 1);
    static int CoopZone(Arena d, int k) => d.Base + 4820 + k % places;
    static readonly int[] offsets = [6, 2, 10, 4, 8, 3, 9, 5, 7];
    static readonly int[][] minimum = [[], [1,2,3,4], [1,1,2,3,3,4], [1,1,1,2,2,3,3,4,4]];
    static readonly string[] guards = ["fswn", "firs", "egms", "eigw", "egim", "gefm"];
    static readonly char[] elites = ['S','W','K','B','P','D'];
    record Fighter(int Id, int Players, int Phase, int Source);
    static Fighter[][] PreparePartyMap(Arena d, int t)
    {
        var map = MSBE.Read(target + mapPath(d.Map));
        var points = Ring(d, t, places);
        var template = map.Regions.Others.Single(x => x.EntityID == Zone(d, 0));
        for (int i = 0; i < places; i++)
        {
            var zone = (MSBE.Region.Other)template.DeepCopy();
            zone.Name = $"GB_Party_{i}";
            zone.EntityID = (uint)CoopZone(d, i);
            zone.Position = points[i];
            zone.Rotation = Turn(d.Start - zone.Position);
            map.Regions.Others.Add(zone);
        }
        // Reuse this arena's own parameters, AI and models, including the Soldier of Godrick as the first arena elite.
        var all = d.Waves.SelectMany((row, index) => row.Select(c => (unit:c, wave:index + 1)))
            .Select((x,i) => (x.unit, x.wave, id:d.Base + 4600 + i)).ToList();
        var squads = new Fighter[15][];
        int seq = 0;
        for (int w = 1; w <= 15; w++)
        {
            var original = all.Where(x => x.wave == w).ToArray();
            var team = original.Select(x => new Fighter(x.id, 1, 0, x.id)).ToList();
            void Add(int source, int players, int phase)
            {
                var unit = (MSBE.Part.Enemy)map.Parts.Enemies.Single(x => x.EntityID == source).DeepCopy();
                unit.EntityID = (uint)(d.Base + 4700 + seq);
                unit.InstanceID = 9800 + seq++;
                unit.Name = unit.ModelName + "_" + unit.InstanceID;
                unit.Position = points[offsets[team.Count]];
                unit.Rotation = Turn(d.Start - unit.Position);
                map.Parts.Enemies.Add(unit);
                team.Add(new Fighter((int)unit.EntityID, players, phase, source));
            }
            int Guard(char c) => all.Where(x => x.unit == c && (x.wave % 5 != 0 || c == 'S'))
                .OrderBy(x => Math.Abs(x.wave - w)).First().id;
            if (w % 5 != 0)
            {
                var limits = minimum[original.Length];
                // Avoid cloning a heavy unit if there is a regular soldier in the group.
                var regular = original.Where(x => char.IsLower(x.unit)).ToArray();
                for (int j = original.Length; j < limits.Length; j++)
                {
                    int n = j - original.Length;
                    int source = regular.Length > 0 ? regular[n % regular.Length].id : Guard(guards[t][n % 4]);
                    Add(source, limits[j], 0);
                }
            }
            else if (w < 15)
            {
                for (int p = 2; p <= 4; p++)
                    Add(Guard(guards[t][(p - 2 + (w == 10 ? 1 : 0)) % 4]), p, 0);
            }
            else
            {
                for (int j = 0; j < 4; j++)
                    Add(Guard(guards[t][j]), Math.Max(2, j + 1), 1);
                Add(Guard(elites[t]), 2, 2);
            }
            squads[w - 1] = team.ToArray();
        }
        Check(seq < 100, "Coop actor ID range");
        map.Write(party + mapPath(d.Map));
        return squads;
    }

    static void Jump(int label) => I(1000, 103, B(label));
    static void ChooseParty(Arena d, int w)
    {
        int size = PartyFlag(w), pick = Formation(w);
        ToGuest(5);
        // 1003[09] compares connected co-op clients, excluding the local host.
        for (int guests = 3; guests >= 1; guests--)
        {
            I(1003, 9, B(1), B(3), B(guests)); // skip if fewer
            Jump(guests);
        }
        // Some sessions report multiplayer before the first client count update.
        I(1003, 105, B(1), (sbyte)2);
        for (int guests = 0; guests <= 3; guests++)
        {
            Label(guests);
            Net(size + guests);
            Jump(4);
        }
        Label(4);
        // Leave the nearest three points empty when the host is standing on the ring.
        for (int k = 0; k < places; k++)
        {
            I(1003, 202, B(2), B(0), 10000, CoopZone(d,k), 1);
            Net(pick + k);
            Jump(5);
        }
        Reset(randomSlot, randomSlot + 7);
        I(2003, 17, randomSlot, randomSlot + 7, B(1));
        for (int k = 0; k < 8; k++)
        {
            SkipOff(randomSlot + k, 1);
            Net(pick + k * places / 8);
        }
        Label(5);
        AwaitAny(size, 4);
        AwaitAny(pick, places);
    }
    // Skip only the emitted block for smaller groups. Use the explicit args array to avoid the layer overload.
    static void ForPlayers(int w, int min, Action emit)
    {
        int start = ev.Instructions.Count;
        emit();
        int end = ev.Instructions.Count;
        for (int p = 1; p < min; p++)
            ev.Instructions.Insert(start, new EMEVD.Instruction(1003, 1, new object[] { checked((byte)(end - start + p - 1)), B(1), B(0), PartyFlag(w) + p - 1 }));
    }
    static void SpawnTeam(Arena d, int w, Fighter[] team, int phase)
    {
        for (int j = 0; j < team.Length; j++)
        {
            var f = team[j];
            if (f.Phase != phase) continue;
            ForPlayers(w, f.Players, () =>
            {
                Enable(f.Id, 1);
                I(1003, 5, B(1), (sbyte)1);
                I(2004, 28, f.Id, 8192);
                I(2004, 34, f.Id, B(1), (sbyte)0);
                for (int k = 0; k < places; k++)
                {
                    SkipOff(Formation(w) + k, 1);
                    I(2004, 41, f.Id, B(1), CoopZone(d, k + offsets[j]), -1);
                }
            });
        }
        I(1001, 1, 3);
        foreach (var f in team.Where(x => x.Phase == phase))
            ForPlayers(w, f.Players, () =>
            {
                I(2004, 2, f.Id, B(6));
                I(2004, 63, f.Id, 600f);
                Brain(f.Id, 1);
                I(2004, 11, f.Id, 10000);
                I(2004, 20, f.Id);
            });
    }
    static void BossPhase(Arena d, Fighter[] team, int phase, float threshold)
    {
        int id = team[0].Id, status = phases + (phase - 1) * 2;
        int skipped = 6 + 3 * (phase - 1);
        ToGuest(skipped + 1);
        // Wait for threshold OR death. Announce cancellation as well as activation to clients.
        I(4, 2, (sbyte)-2, id, (sbyte)5, threshold, (sbyte)0, 1f);
        I(4, 0, (sbyte)-2, id, B(1), (sbyte)0, 1f);
        I(0, 0, (sbyte)0, B(1), (sbyte)-2);
        I(4, 2, (sbyte)2, id, (sbyte)5, 0f, (sbyte)0, 1f);
        I(1000, 101, B(skipped), B(1), (sbyte)2);
        Net(status);
        Jump(skipped + 1);
        Label(skipped);
        Net(status + 1);
        Label(skipped + 1);
        AwaitAny(status, 2);
        Goto(skipped + 2, status + 1);
        SpawnTeam(d, 15, team, phase);
        Label(skipped + 2);
    }
    static void CoopPositions(EMEVD s, Arena d, int t, int w, Fighter[] team)
    {
        Rebuild(s, d.Base + 2430 + w);
        IfFlag(spawnSignal + w - 1);
        ChooseParty(d, w);
        SpawnTeam(d, w, team, 0);
        int key = msg + 100 + t * 20 + w;
        if (w % 5 == 0)
            I(2003, 11, (sbyte)1, team[0].Id, (short)0, key);
        Wait(0.6f);
        if (w == 15)
        {
            Goto(12, PartyFlag(w));
            BossPhase(d, team, 1, 0.70f);
            BossPhase(d, team, 2, 0.35f);
            Label(12);
        }
        ToGuest(13);
        foreach (var f in team)
        {
            if (f.Phase != 0) SkipOff(phases + 2 * (f.Phase - 1), f.Players);
            ForPlayers(w, f.Players, () => I(4, 0, (sbyte)1, f.Id, B(1), (sbyte)0, 1f));
        }
        I(0, 0, (sbyte)0, B(1), (sbyte)1);
        Net(complete + w - 1);
        Label(13);
        IfFlag(complete + w - 1);
        if (w % 5 == 0)
            I(2003, 11, (sbyte)0, team[0].Id, (short)0, key);
        Flag(spawnSignal + w - 1, 0);
        Stop();
    }
}
