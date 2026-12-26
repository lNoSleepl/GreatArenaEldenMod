using SoulsFormats;
using static System.Console;
using Event = SoulsFormats.EMEVD.Event;
using Inst = SoulsFormats.EMEVD.Instruction;
partial class Program
{
    static string party => target + "../coop/";
    static void Net(int id, int on = 1) => I(2003, 69, B(0), id, B(on));
    static void ToGuest(int label) => I(1003, 105, B(label), (sbyte)1);
    static void HostOnly() => I(1003, 6, B(0), (sbyte)1);
    // A disconnected or still-loading guest must keep the full grace period.
    // Shorten only when the departure snapshot and live session agree.
    static void PartyDelay(float seconds)
    {
        I(1003,1,B(1),B(1),B(0),expectedGuests);
        I(1003,5,B(1),(sbyte)4);
        Wait(seconds);
    }
    static void BetweenWaves()
    {
        I(1003,5,B(4),(sbyte)1); // guests already wait on the next host signal
        Wait(1.4f);
        PartyDelay(.8f);
    }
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
    // Remember the expected number before the loading screen. Keep these
    // separate from Hardcore's original-party snapshot used for wipe detection.
    // Readiness is latched until the next departure, including reloads.
    static int ArrivalZone(Arena d)=>d.SpawnBase + ArenaOffset.ArrivalZone;

    // Read-only diagnostics consume these markers. Gameplay never waits on them.
    // 11100610..641: host's four octal digits, refreshed before each arena.
    // 11102540..575, 11102630..649, 11102690..764: local observations, see CoopLog.c.
    static void TraceKey()
    {
        I(2003,63,traceKey,traceKey+31,B(0));
        for(int digit=0;digit<4;digit++)
        {
            int first=traceKey+8*digit;
            Reset(randomSlot,randomSlot+7);
            I(2003,17,randomSlot,randomSlot+7,B(1));
            for(int i=0;i<8;i++) { SkipOff(randomSlot+i,1); Net(first+i); }
        }
    }
    static void TraceActor(EMEVD script,Arena d)
    {
        // An independent observer per selected spawn slot. Never delay AI or
        // the kill gate if a peer doesn't see the NPC enter combat.
        New(script,d.Base + ArenaOffset.Monitor,false);
        LocalEvent();
        void Arg(int target,int source)=>ev.Parameters.Add(new EMEVD.Parameter(ev.Instructions.Count,target,source,4));
        Arg(4,4);
        Flag(0);
        for(int n=0;n<2;n++)
        {
            Arg(4,0);
            I(4,n==0?7:9,(sbyte)-1,0,B(n==0?1:3),(sbyte)0,1f);
            Arg(4,16);
            IfFlag(0,1,-1);
            I(0,0,(sbyte)0,B(1),(sbyte)-1);
            Arg(4,16);
            EndIf(0);
            Arg(4,8+4*n);
            Flag(0);
        }
        // The initial replan can run before the actor has acquired a target.
        // Retry once on the authority after backread and the combat transition.
        HostOnly();
        I(1003,6,B(0),(sbyte)4);
        for(int w=5;w<=15;w+=5) EndIf(spawnSignal+w-1);
        Arg(0,0);
        I(2004,20,0);
        Stop();
    }
    static void SnapshotParty()
    {
        int start=ev.Instructions.Count;
        TraceKey();
        Net(personalWin,0);
        Net(waveReceipt,0);
        Net(shadeReceipt,0);
        Net(arrivalCancelled,0);
        Net(partyReady,0);
        I(2003,63,revealWave,revealWave+14,B(0));
        for(int n=1;n<=3;n++)
        {
            Flag(expectedGuests+n-1,0);
            I(1003,9,B(1),B(3),B(n));
            Flag(expectedGuests+n-1);
        }
        // A multiplayer session can be visible before its first guest count.
        I(1003,5,B(1),(sbyte)4);
        Flag(expectedGuests);
        ev.Instructions.Insert(start,new Inst(1003,5,new object[]{checked((byte)(ev.Instructions.Count-start)),(sbyte)1}));
    }
    // Scene flags immediately after the last ShadowSide pair, before partyFlags.
    // A stuck AllPlayersInArea check must not be replaced by a fixed start timer.
    const int arrivalRequest=11102883,arrivalReply=arrivalRequest+1;
    static void PartyConfirm(EMEVD s,Arena d)
    {
        New(s,d.Base+ArenaOffset.Confirm,false);
        LocalEvent();
        void Pending(){
            EndIf(partyReady);
            EndIf(arrivalCancelled);
            EndIf(retreat);
            EndIf(cleared);
        }
        void Inside(){
            I(1003,202,B(1),B(1),10000,ArrivalZone(d),1);
            Stop(1);
        }
        // Seamless may finish assigning the client role well after the warp.
        // A former host must restart as a responder instead of ending this event.
        void StillHost(){
            Pending();
            I(1003,6,B(1),(sbyte)1); // restart if now a client
            EndIf(active+Tier(d),0,1);
            EndIf(expectedGuests,0,1);
            I(1003,5,B(1),(sbyte)2);
            Stop(1);
        }
        Wait(.25f);
        Pending();
        ToGuest(0);
        StillHost();
        // Each retry starts with a low request interval so a guest can
        // acknowledge once per round, even if two replies previously collided.
        Net(arrivalRequest,0);
        Wait(2f);
        StillHost();
        Inside();
        I(2003,63,arrivalReply,arrivalReply+2,B(0));
        Wait(.5f);
        StillHost();
        Net(arrivalRequest);
        Wait(4f);
        void VerifyReplies(){
            StillHost();
            Inside();
            EndIf(arrivalReply,0,1);
            for(int n=2;n<=3;n++){
                SkipOff(expectedGuests+n-1,4);
                EndIf(arrivalReply+n-1,0,1);
                I(1003,9,B(1),B(3),B(n));
                I(1000,3,B(1));
                Stop(1);
            }
        }
        VerifyReplies();
        Wait(1f);
        VerifyReplies();
        Net(partyReady);
        Stop();

        Label(0);
        EndIf(arrivalRequest,0,1);
        // Spread responses; a collision loses one vote, never adds one.
        I(1001,2,.15f,2.5f);
        Pending();
        EndIf(arrivalRequest,0,1);
        I(1003,5,B(1),(sbyte)1);
        Stop(1);
        I(1003,202,B(1),B(1),10000,ArrivalZone(d),1);
        Jump(4);
        for(int i=0;i<3;i++)Goto(1+i,arrivalReply+i,0);
        Jump(4);
        for(int i=0;i<3;i++){
            Label(1+i);
            Net(arrivalReply+i);
            Jump(4);
        }
        Label(4);
        IfFlag(arrivalRequest,0,-1);
        IfFlag(partyReady,1,-1);
        IfFlag(arrivalCancelled,1,-1);
        I(3,6,(sbyte)-1,(sbyte)0);
        I(0,0,(sbyte)0,B(1),(sbyte)-1);
        Stop(1);
    }
    static void DispatchArrival(Event ctor,Arena d)
    {
        int at=ctor.Instructions.FindIndex(i=>i.Bank==2000 && i.ID==0 && Int(i.ArgData,4)==d.Base+ArenaOffset.Arrival);
        Check(at>=0 && Enumerable.Range(0,3).All(n=>Int(ctor.Instructions[at+n].ArgData,4)==
            d.Base+ArenaOffset.Arrival+n),"Arrival block");
        // Only the host owns the pre-warp snapshot. A loading guest may temporarily
        // be invisible to a live player count, so never use that count on arrival.
        var gate=new Inst[]{
            new(1003,5,new object[]{B(3),(sbyte)1}), // guest -> group
            new(1003,1,new object[]{B(2),B(1),B(0),expectedGuests}), // host with guests -> group
            new(2003,66,new object[]{B(0),partyReady,B(1)}),
            new(1000,3,new object[]{B(5)}), // solo skips the prompt and all four arrival events
            new(2007,4,new object[]{msg+66})
        };
        foreach(var p in ctor.Parameters.Where(p=>p.InstructionIndex>=at)) p.InstructionIndex+=gate.Length;
        ctor.Instructions.InsertRange(at,gate);
    }
    static void ArrivalEvents(EMEVD s,Arena d,Event ctor)
    {
        int at=ctor.Instructions.FindIndex(i=>i.Bank==2000 && i.ID==0 && Int(i.ArgData,4)==d.Base + ArenaOffset.Battle);
        Check(at>=0,"Missing co-op combat initializer");
        for(int j=0;j<3;j++)
            ctor.Instructions.Insert(at+j,new Inst(2000,0,new object[]{0,d.Base + ArenaOffset.Arrival+j,0}));

        ctor.Instructions.Insert(at+3,new Inst(2000,0,new object[]{0,d.Base+ArenaOffset.Confirm,0}));
        PartyConfirm(s,d);

        // Poll both client count and native all-player presence. Empty slots
        // during loading must not be mistaken for a solo run.
        New(s,d.Base + ArenaOffset.Arrival,false);
        HostOnly();
        Flag(trace+9,0);
        Wait(0.25f);
        void RequireParty()
        {
            HostOnly();
            EndIf(arrivalCancelled);
            EndIf(partyReady);
            Flag(trace+7,0); // enough connected guests
            Flag(trace+8,0); // everyone inside the arrival zone
            for(int n=1;n<=3;n++)
            {
                SkipOff(expectedGuests+n-1,3);
                I(1003,9,B(1),B(3),B(n));
                I(1000,3,B(1));
                Stop(1);
            }
            Flag(trace+7);
            I(3,7,(sbyte)1,B(1),ArrivalZone(d));
            I(1000,2,B(1),B(0),(sbyte)1);
            Flag(trace+8);
        }
        RequireParty();
        Flag(trace+9);
        Wait(1f);
        RequireParty();
        Net(partyReady);
        Stop();

        New(s,d.Base + ArenaOffset.Timeout,false);
        HostOnly();
        // Retire the timer when the gate opens, even if the next arena
        // resets partyReady while this map is unloading.
        IfFlag(partyReady,1,-1);
        I(1,0,(sbyte)-1,Content.Online.ArrivalSeconds);
        I(0,0,(sbyte)0,B(1),(sbyte)-1);
        HostOnly(); // a loading guest may also have started this timer
        EndIf(partyReady);
        EndIf(arrivalCancelled);
        EndIf(active+Tier(d),0);
        EndIf(cleared);
        EndIf(retreat);
        Net(attempt,0);
        Net(arrivalCancelled);
        Save();
        Stop();

        ctor.Instructions.Insert(at,new Inst(2000,0,new object[]{0,d.Base + ArenaOffset.Trace,0}));
        DispatchArrival(ctor,d);
        New(s,d.Base + ArenaOffset.Trace,false);
        LocalEvent();
        Reset(trace,trace+19);
        Reset(traceSlot,traceSlot+35);
        Reset(traceWave,traceWave+74);
        I(1003,5,B(1),(sbyte)1);
        Flag(trace);
        Flag(trace+1);
        Flag(trace+10+Tier(d));
        Stop();
        New(s,d.Base + ArenaOffset.Cancel,false);
        LocalEvent();
        IfFlag(arrivalCancelled);
        EndIf(partyReady);
        EndIf(retreat);
        EndIf(cleared);
        Msg(msg+67);
        Wait(1.5f);
        Home();
        Stop();
    }
    static void CoopLobby()
    {
        var s = Built(hub);
        ShadowOwner(s,shadowHoldEvent);
        New(s,traceHub);
        LocalEvent();
        Reset(trace,trace+19);
        Reset(traceSlot,traceSlot+35);
        Reset(traceWave,traceWave+74);
        Flag(trace+2);
        Stop();
        var settle = s.Events.Single(x => x.ID == settleRun);
        // The host settles progress. Wave bundles are claimed locally on each peer.
        foreach (var i in settle.Instructions)
        {
            if (i.Bank == 2003 && i.ID == 4)
                i.ID = 36;
            if (i.Bank == 2003 && i.ID == 66 && Int(i.ArgData, 4) != hubReady)
                Share(i);
            if (i.Bank == 2003 && i.ID == 22)
                Share(i);
        }
        MoveStoryRewards(s,settle);
        LocalWaveRewards(s,settle);
        Prefix(settle, () => { HostOnly(); PartyDelay(2f); });
        var lobby = s.Events.Single(x => x.ID == launchArena);
        foreach (var i in lobby.Instructions)
        {
            if (i.Bank == 2003 && i.ID == 66 && Int(i.ArgData, 4) == yes)
                continue;
            Share(i);
        }
        // Insert after the host accepts the destination, before publishing active.
        var travel=lobby.Instructions.ToList();
        Rebuild(s,launchArena);
        ToGuest(9);
        foreach(var i in travel)
        {
            if(i.Bank==2003 && i.ID==69 && Int(i.ArgData,4)>=active && Int(i.ArgData,4)<active+stageCount && i.ArgData[8]==1)
                SnapshotParty();
            ev.Instructions.Add(i);
        }
        ev = lobby;
        Label(9);
        AwaitAny(active, stageCount);
        for (int t = 0; t < stageCount; t++)
            Goto(10 + t, active + t);
        Stop();
        for (int t = 0; t < stageCount; t++)
        {
            Label(10 + t);
            I(2003, 23, tableSpawn);
            Wait(0.25f);
            WarpPath(t);
        }
        var hall=MSBE.Read(party+mapPath(hub));
        PlacePriest(hall);
        hall.Write(party+mapPath(hub));
        PriestHub(s);
        PriestRewards(s,false);
        s.Write(party + evPath(hub));
    }
    static void CoopArena(int t,Arena d)
    {
        var s = Built(d.Map);
        var zero = s.Events.Single(x => x.ID == 0);
        var teams = PreparePartyMap(d, t);
        // Disabled actors still consume streaming slots. Keep all inactive
        // variants out of backread, including on maps with no preconstructor.
        void ParkTeams()
        {
            foreach(int id in teams.SelectMany(team=>team).Select(f=>f.Id).Distinct())
                I(2004,29,id,B(1));
        }
        var pre=s.Events.SingleOrDefault(e=>e.ID==50);
        if(d.AshTier>0)
        {
            Prefix(pre,()=>{
                ParkTeams();
                foreach(var f in teams.SelectMany(team=>team).Where(f=>f.Id!=f.Source))
                {
                    Enable(f.Id,0);
                    Brain(f.Id,0);
                }
            });
        }
        else Prefix(pre??zero,ParkTeams);
        Prefix(zero, () =>
        {
            // A late client must not erase a selection already sent by the host.
            I(1003,5,B(6),(sbyte)1);
            I(2003,63,shadowFlags,shadowFlags+29,B(0));
            I(2003,63,ShadowSide(1),ShadowSide(15)+1,B(0));
            I(2003,63,rosterFlags,rosterFlags+44,B(0));
            I(2003,63,partyFlags,phases+3,B(0));
            I(2003,63,shared,shared+15*rotations-1,B(0));
            I(2003,63,revealWave,revealWave+14,B(0));
            foreach (var f in teams.SelectMany(team => team).Where(f => f.Id != f.Source))
            {
                Enable(f.Id, 0);
                Brain(f.Id, 0);
            }
        });
        for (int w = 1; w <= 15; w++)
            CoopPositions(s, d, t, w, teams[w - 1]);
        // Only the encounter is shared. The decision belongs to the player who landed the hit.
        Rebuild(s,d.Base+ArenaOffset.BladeWatcher);
        BladeWatcher(t,true);
        if(t==0)
        {
            // The host starts this observer only after combat is live. Guests
            // wait for its receipt, even when their own actor has streamed out.
            New(s,d.Base+ArenaOffset.HeraldDeath,false);
            HostOnly();
            I(4,0,(sbyte)0,heraldEnemy,B(1),(sbyte)0,1f);
            Net(trialWon);
            Stop();
            // A surviving member can speak when the host is spectating.
            int insert=zero.Instructions.FindIndex(i=>i.Bank==2000 && i.ID==0 && Int(i.ArgData,4)==d.Base + ArenaOffset.Battle);
            zero.Instructions.Insert(insert,new Inst(2000,0,new object[]{0,d.Base + ArenaOffset.Relay,0}));
            New(s,d.Base + ArenaOffset.Relay,false);
            LocalEvent();
            IfFlag(leaveCourt);
            Net(courtReturn);
            Stop();
        }
        TraceActor(s,d);
        ArrivalEvents(s,d,zero);
        RegisterWaveGuest(s,d,zero);
        var watcher = s.Events.Single(x => x.ID == d.Base + ArenaOffset.Watch);
        // A downed host can spectate. Seamless handles the party wipe and respawn.
        foreach (var i in watcher.Instructions)
            Share(i);
        Prefix(watcher, ()=>{HostOnly();IfFlag(partyReady);});
        var fight = s.Events.Single(x => x.ID == d.Base + ArenaOffset.Battle);
        var code = fight.Instructions.ToList();
        Rebuild(s, d.Base + ArenaOffset.Battle);
        IfFlag(partyReady);
        Flag(trace+3);
        // The wave event now owns AI, boss bars, and the entire kill gate.
        bool inCombat = false;
        int replaced = 0;
        foreach (var i in code)
        {
            var arg = i.ArgData;
            if(t==0 && i.Bank==3 && i.ID==0 && Int(arg,4)==leaveCourt)
            {
                IfFlag(courtReturn);
                continue;
            }
            if(t==0 && i.Bank==2004 && i.ID==63 && Int(arg)==heraldEnemy)
            {
                I(2004,70,heraldEnemy,B(0));
                I(1003,5,B(1),(sbyte)1);
                I(2004,28,heraldEnemy,8192);
                I(2004,73,heraldEnemy,B(0));
            }
            if(t==0 && i.Bank==4 && i.ID==0 && Int(arg,4)==heraldEnemy)
            {
                Init(d.Base+ArenaOffset.HeraldDeath);
                IfFlag(trialWon);
                continue;
            }
            if(t==0 && i.Bank==2003 && i.ID==66 && Int(arg,4)==trialWon) continue;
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
            if(i.Bank==1001 && i.ID==0)
            {
                float delay=BitConverter.ToSingle(arg);
                // Move the warning window to the wave event. Guests await
                // host selection instead of accumulating inter-wave drift.
                if(delay==2.5f || delay==1.3f) continue;
                if(replaced<15 && delay==2.2f) { BetweenWaves(); continue; }
                if(replaced<15 && delay==1f) I(1003,5,B(1),(sbyte)1);
            }
            if(i.Bank==2007 && i.ID==4 && Int(arg)>WaveKey(d,0) && Int(arg)<=WaveKey(d,15)) continue;
            if (i.Bank == 2003 && i.ID == 66)
            {
                var flag = Int(arg, 4);
                if (flag >= active && flag < active + stageCount && arg[8] == 1)
                {
                    SnapshotParty();
                    Net(death, 0);
                }
                if (flag!=heraldSlain && flag!=heraldRetry && flag!=retryLinePending && (flag < spawnSignal || flag >= spawnSignal + 15))
                    Share(i);
            }
            if (i.Bank == 2003 && i.ID == 22)
                Share(i);
            ev.Instructions.Add(i);
        }
        Check(replaced == 15 && !inCombat, "Coop wave conversion");
        AttachCounter(s,d,true);
        if(t==0) SpiritFight(s,d,true,false);
        if(d==Lake) DuelFights(s,true,false);
        ShadowOwner(s,d.Base+2492);
        if(t>0)
        {
            var map=MSBE.Read(party+mapPath(d.Map));
            BearerMap(map,d,MSBE.Read(party+mapPath(stages[0].Map)));
            map.Write(party+mapPath(d.Map));
            BearerWaves(s,d);
        }
        s.Write(party + evPath(d.Map));
    }
    static void BuildCoop()
    {
        Directory.CreateDirectory(party);
        foreach (var p in Directory.EnumerateFiles(target, "*", SearchOption.AllDirectories))
        {
            string rel = Path.GetRelativePath(target, p);
            if (!rel.EndsWith(".dcx") && rel != "regulation.bin" && rel.Replace(Path.DirectorySeparatorChar,'/') != compassPath)
                continue;
            Directory.CreateDirectory(Path.GetDirectoryName(party + rel));
            File.Copy(p, party + rel, true);
        }
        CoopLobby();
        foreach (var (t,d) in Battles())
            CoopArena(t,d);
    }
    static void VerifyCoop()
    {
        Check(File.ReadAllBytes(target + "regulation.bin").SequenceEqual(File.ReadAllBytes(party + "regulation.bin")), "Coop balance");
        var s = EMEVD.Read(party + evPath(hub));
        var archive=SFUtil.DecryptERRegulation(party+"regulation.bin");
        CheckControls(archive);
        CheckShadowItems(archive);
        CheckRuneTrials(party,archive,true,false);
        CheckShadowOwner(s,shadowHoldEvent);
        VerifyStory(party,SFUtil.DecryptERRegulation(party+"regulation.bin"));
        CheckGrace(s, MSBE.Read(party + mapPath(hub)));
        Check(File.ReadAllBytes(target + graceTalk).SequenceEqual(File.ReadAllBytes(party + graceTalk)), "Party grace dialogue");
        Check(File.ReadAllBytes(target + talkPath).SequenceEqual(File.ReadAllBytes(party + talkPath)), "Party level-up dialogue");
        var awards = s.Events.Single(e => e.ID == settleRun).Instructions;
        Check(awards[0].Bank == 1003 && awards[0].ID == 6 && awards[0].ArgData[1] == 1, "Host payout guard");
        CheckPriest(party,false);
        CheckPurification(s,archive);
        var ordinary=Built(hub).Events.Single(e=>e.ID==settleRun).Instructions.Where(i=>i.Bank==2003 && i.ID==4).Select(i=>Int(i.ArgData));
        CheckGuestWaves(s,false);
        CheckPersonalRewards(s,false);
        ordinary=ordinary.Where(id=>!StoryLot(id));
        var partyAwards=awards.Where(i=>i.Bank==2003 && i.ID is 4 or 36).Select(i=>Int(i.ArgData)).ToList();
        Check(partyAwards.Where(id=>id<ShadeLot(1,1,0)||id>ShadeLot(7,15,0)).SequenceEqual(ordinary) &&
            partyAwards.Count==ordinary.Count()+7*15,"Party rewards");
        var lobby = s.Events.Single(e => e.ID == launchArena).Instructions;
        foreach (var (t,d) in Battles())
        {
            s = EMEVD.Read(party + evPath(d.Map));
            CheckShadowOwner(s,d.Base+2492);
            CheckStoryRun(s,d);
            Check(lobby.Count(i => i.Bank == 2003 && i.ID == 14 && Int(i.ArgData, 4) == d.Base + ArenaOffset.PlayerEntry) == 2, "Host and guest routes");
            Check(!s.Events.Single(e => e.ID == d.Base + ArenaOffset.Battle).Instructions.Any(i => i.Bank == 1003 && i.ID == 2 && Int(i.ArgData, 4) == death), "Spectator stall");
            var map = MSBE.Read(party + mapPath(d.Map));
            CheckArrival(s,map,t,d,false);
            if(t>0) CheckBearer(s,map,d);
            for (int w = 1; w <= 15; w++)
            {
                var moves = s.Events.Single(e => e.ID == d.Base + ArenaOffset.Position + w);
                CheckPartyWave(s, map, moves, d, w);
                if(t>0 && w is 1 or 5 or 14) CheckPartyWave(s,map,moves,d,w,darkWaves:true);
            }
        }
        WriteLine($"Simulated {partyChecks} co-op encounters with host and guest.");
        WriteLine($"Co-op validated: {Battles().Count()} guest routes, {Battles().Sum(x=>x.d.Waves.Length)} party waves, one host payout path.");
    }
}
