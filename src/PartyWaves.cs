using SoulsFormats;
using Event = SoulsFormats.EMEVD.Event;
partial class Program
{
    // All choices are latched per wave. Late network updates cannot change its roster.
    const int partyFlags = 11102900, complete = 11102960, phases = 11102975;
    const int places = 18, rotations = places / 2;
    const int extraActor = 4650;
    static int PartyFlag(int w) => partyFlags + 4 * (w - 1);
    static int Formation(int w) => shared + rotations * (w - 1);
    static int CoopZone(Arena d, int k) => d.Base + 4820 + k % places;
    // Each rotation covers two adjacent host positions. Keep a two-slot buffer on either side.
    static readonly int[] offsets = [9, 4, 14, 6, 12, 7, 15, 5, 11, 8, 13, 10];
    static readonly string[][] guards = W("f+3660+e+s w+4100+3450+4280 4373+g+3610+4313 4165+3470+4321+4381 4376+4167+4385+4316 4374+4380+4314+3970 4375+4315+4163+3510 4383+7000+3300+4491");
    static readonly string[] elites = ["p", "3360", "4353", "b", "4356", "4354", "4355", "3300c"];
    record Fighter(int Id, int Players, int Phase, int Source, int Pick = -1, int Position = -1);
    static Fighter[][] PreparePartyMap(Arena d, int t)
    {
        var map = MSBE.Read(target + mapPath(d.Map));
        var points = Ring(d, t, places);
        var template = map.Regions.Others.Single(x => x.EntityID == Zone(d, 0));
        var arrival=(MSBE.Region.Other)template.DeepCopy();
        arrival.Name="GB_PartyArrival";
        arrival.EntityID=(uint)ArrivalZone(d);
        arrival.Position=d.Start;
        arrival.Shape=new MSB.Shape.Sphere(60f);
        map.Regions.Others.Add(arrival);
        for (int i = 0; i < places; i++)
        {
            var zone = (MSBE.Region.Other)template.DeepCopy();
            zone.Name = $"GB_Party_{i}";
            zone.EntityID = (uint)CoopZone(d, i);
            zone.Position = points[i];
            zone.Rotation = Turn(d.Start - zone.Position);
            map.Regions.Others.Add(zone);
        }
        // Reuse this arena's own parameters, AI and models, using only ordinary waves for escorts.
        var all = d.Waves.SelectMany((row, index) => row.Select(c => (unit:c, wave:index + 1)))
            .Select((x,i) => (x.unit, x.wave, id:d.Base + 4600 + i)).ToList();
        Check(4600 + all.Count <= extraActor, "Base actor ID range");
        var squads = new Fighter[15][];
        var used = map.Parts.GetEntries().Select(x => (int)x.EntityID)
            .Concat(map.Regions.GetEntries().Select(x => (int)x.EntityID)).ToHashSet();
        var free = new Queue<int>(Enumerable.Range(d.Base + extraActor, 4800 - extraActor)
            .Where(id => !used.Contains(id)));
        int seq = 0;
        for (int w = 1; w <= 15; w++)
        {
            var original = all.Where(x => x.wave == w).ToArray();
            var team = original.Select(x => new Fighter(x.id, 1, 0, x.id)).ToList();
            void Add(int source, int players, int phase)
            {
                var unit = (MSBE.Part.Enemy)map.Parts.Enemies.Single(x => x.EntityID == source).DeepCopy();
                Check(free.Count > 0, $"No free co-op actor IDs in {d.Map}");
                unit.EntityID = (uint)free.Dequeue();
                unit.InstanceID = 9800 + seq++;
                unit.Name = unit.ModelName + "_" + unit.InstanceID;
                unit.Position = points[offsets[team.Count]];
                unit.Rotation = Turn(d.Start - unit.Position);
                map.Parts.Enemies.Add(unit);
                team.Add(new Fighter((int)unit.EntityID, players, phase, source));
            }
            int Guard(string c) => all.Where(x => x.unit == c && x.wave % 5 != 0)
                .OrderBy(x => Math.Abs(x.wave - w)).First().id;
            if (w % 5 != 0)
            {
                // One complete copy of the base roster per player, including mixed groups.
                Check(4 * original.Length <= offsets.Length, "Wave exceeds formation capacity");
                for (int players = 2; players <= 4; players++)
                    foreach (var actor in original)
                        Add(actor.id, players, 0);
            }
            else if (w < 15)
            {
                for (int p = 2; p <= 4; p++)
                for (int j = 0; j < original.Length; j++)
                    Add(Guard(guards[t][((p - 2) * original.Length + j + (w == 10 ? 1 : 0)) % 4]), p, 0);
            }
            else
            {
                for (int j = 0; j < 4; j++)
                    Add(Guard(guards[t][j]), Math.Max(2, j + 1), 1);
                Add(Guard(elites[t]), 2, 2);
            }
            if (w % 5 != 0)
            {
                var choices = new List<Fighter>();
                for (int j = 0; j < team.Count; j++)
                {
                    var f = team[j];
                    if (j % original.Length != Slot(t,w)) continue;
                    team[j] = f with { Pick = 0 };
                    for (int v = 1; v <= 2; v++)
                    {
                        int source = Alternative(d,w,v), id = Alternative(d,w,v,f.Players);
                        if (id != source)
                        {
                            Check(used.Add(id), "Party variant ID collision");
                            var unit = (MSBE.Part.Enemy)map.Parts.Enemies.Single(x => x.EntityID == source).DeepCopy();
                            unit.EntityID = (uint)id;
                            unit.InstanceID = 9400 + (id - d.Base - 4850);
                            unit.Name = unit.ModelName + "_" + unit.InstanceID;
                            map.Parts.Enemies.Add(unit);
                        }
                        choices.Add(new Fighter(id, f.Players, 0, source, v, j));
                    }
                }
                team.AddRange(choices);
            }
            squads[w - 1] = team.ToArray();
        }
        map.Write(party + mapPath(d.Map));
        return squads;
    }

    static void Jump(int label) => I(1000, 103, B(label));
    static void ChooseParty(Arena d, int w)
    {
        int size = PartyFlag(w), pick = Formation(w);
        ToGuest(5);
        ChooseRoster(w, true);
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
        // If the host is on the ring, exclude the occupied pair and its neighbours.
        for (int k = 0; k < places; k++)
        {
            I(1003, 202, B(2), B(0), 10000, CoopZone(d,k), 1);
            Net(pick + k / 2);
            Jump(5);
        }
        Reset(randomSlot, randomSlot + 7);
        I(2003, 17, randomSlot, randomSlot + 7, B(1));
        for (int k = 0; k < 8; k++)
        {
            SkipOff(randomSlot + k, 1);
            Net(pick + k);
        }
        Label(5);
        if (w % 5 != 0) AwaitAny(Choice(w), 3);
        AwaitAny(size, 4);
        AwaitAny(pick, rotations);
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
    static void ForFighter(int w, Fighter f, Action emit)
    {
        if (f.Pick < 0) ForPlayers(w, f.Players, emit);
        else WhenSet(Choice(w) + f.Pick, () => ForPlayers(w, f.Players, emit));
    }
    static void SpawnTeam(Arena d, int w, Fighter[] team, int phase)
    {
        for (int j = 0; j < team.Length; j++)
        {
            var f = team[j];
            if (f.Phase != phase) continue;
            ForFighter(w, f, () =>
            {
                Enable(f.Id, 1);
                for (int k = 0; k < rotations; k++)
                {
                    SkipOff(Formation(w) + k, 1);
                    I(2004, 41, f.Id, B(1), CoopZone(d, 2 * k + offsets[f.Position < 0 ? j : f.Position]), -1);
                }
            });
        }
        I(1001, 1, 3);
        foreach (var f in team.Where(x => x.Phase == phase))
            ForFighter(w, f, () =>
            {
                int slot=f.Position<0?Array.IndexOf(team,f):f.Position;
                Check(slot>=0 && slot<12,"Trace slot overflow");
                I(2004, 2, f.Id, B(6));
                I(2004, 63, f.Id, 600f);
                Brain(f.Id, 1);
                I(2004, 11, f.Id, 10000);
                I(2004, 20, f.Id);
                I(2000,0,(w-1)*12+slot,d.Base+2490,f.Id,traceSlot+slot,
                    traceSlot+12+slot,traceSlot+24+slot,complete+w-1);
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
        Reset(traceSlot,traceSlot+35);
        Flag(traceWave+w-1);
        ChooseParty(d, w);
        Flag(traceWave+15+w-1);
        int key = msg + 100 + t * 20 + w;
        Msg(key);
        // Request streaming before the reveal, including boss reinforcements.
        foreach(var f in team)
            ForFighter(w,f,()=>
            {
                // Apply range and network ownership before the first visible frame.
                I(2004,63,f.Id,600f);
                I(2004,70,f.Id,B(0));
                I(1003,5,B(1),(sbyte)1);
                I(2004,28,f.Id,8192);
                I(2004,34,f.Id,B(1),(sbyte)0);
                I(2004,73,f.Id,B(0));
                I(2004,29,f.Id,B(0));
            });
        ToGuest(14);
        Wait(1.3f);
        Net(revealWave+w-1);
        Label(14);
        IfFlag(revealWave+w-1);
        Flag(traceWave+30+w-1);
        SpawnTeam(d, w, team, 0);
        Flag(traceWave+45+w-1);
        if (w % 5 == 0)
            for (short bar = 0; bar < d.Waves[w - 1].Length; bar++)
                I(2003, 11, (sbyte)1, team[bar].Id, bar, key);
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
            ForFighter(w, f, () => I(4, 0, (sbyte)1, f.Id, B(1), (sbyte)0, 1f));
        }
        I(0, 0, (sbyte)0, B(1), (sbyte)1);
        Net(complete + w - 1);
        Label(13);
        IfFlag(complete + w - 1);
        if (w % 5 == 0)
            for (short bar = 0; bar < d.Waves[w - 1].Length; bar++)
                I(2003, 11, (sbyte)0, team[bar].Id, bar, key);
        // Release the previous wave and unused reinforcements, not just their AI.
        foreach(var f in team)
            ForFighter(w,f,()=>
            {
                I(2004,34,f.Id,B(0),(sbyte)0);
                I(2004,29,f.Id,B(1));
            });
        Flag(traceWave+60+w-1);
        Flag(spawnSignal + w - 1, 0);
        Stop();
    }
}
