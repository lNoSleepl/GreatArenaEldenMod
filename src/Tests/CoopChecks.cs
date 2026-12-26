using SoulsFormats;
using System.Text.Json;
using Event = SoulsFormats.EMEVD.Event;
partial class Program
{
    static int partyChecks;
    static readonly Lazy<Dictionary<(int, int), int[]>> coopLengths = new(() =>
    {
        using var layout = JsonDocument.Parse(File.ReadAllText(sb + "EMEVD/Layouts/ER.json"));
        return layout.RootElement.GetProperty("Classes").EnumerateArray().SelectMany(b =>
            b.GetProperty("Instructions").EnumerateArray().Select(i => (b:b.GetProperty("Bank").GetInt32(),
                n:i.GetProperty("ID").GetInt32(), sizes:i.GetProperty("Lengths").EnumerateArray().Select(l => l.GetInt32()).ToArray())))
            .ToDictionary(x => (x.b, x.n), x => x.sizes);
    });
    static void CheckWaveDelay(Event battle)
    {
        var code=battle.Instructions;
        int count=0;
        for(int at=0;at<code.Count;at++)
        {
            var op=code[at];
            if(op.Bank!=1001 || op.ID!=0 || BitConverter.ToSingle(op.ArgData)!=1.4f) continue;
            count++;
            foreach(bool guest in new[]{false,true})
            foreach(bool solo in new[]{false,true})
            foreach(bool expected in new[]{false,true})
            {
                float seconds=0;
                for(int k=at-1;k<at+4;k++)
                {
                    var i=code[k];var a=i.ArgData;
                    if(i.Bank==1001 && i.ID==0) seconds+=BitConverter.ToSingle(a);
                    if(i.Bank==1003 && i.ID==1 && Int(a,4)==expectedGuests && expected==(a[1]==1)) k+=a[0];
                    if(i.Bank==1003 && i.ID==5 && (a[1]==1?guest:a[1]==4 && solo)) k+=a[0];
                    Check(k<at+4,"Delay skips next instruction");
                }
                Check(Math.Abs(seconds-(guest?0:solo&&!expected?1.4f:2.2f))<.001f,"Intermission duration");
            }
        }
        Check(count==14,"Only shorten intervals between waves");
    }
    static void CheckArrival(EMEVD s,MSBE map,int t,Arena d,bool hardcore)
    {
        var area=map.Regions.Others.Single(x=>x.EntityID==ArrivalZone(d));
        Check(map.Regions.GetEntries().Count(r=>r.RegionID==area.RegionID)==1,"Unique arrival region "+d.Id);
        Check(area.Position==d.Start && area.Shape is MSB.Shape.Sphere sphere && sphere.Radius>=40f,"Arrival area");
        var ctor=s.Events.Single(x=>x.ID==0).Instructions;
        List<EMEVD.Instruction> Code(int offset)=>s.Events.Single(x=>x.ID==d.Base+offset).Instructions;
        foreach(int n in new[]{ArenaOffset.Arrival,ArenaOffset.Timeout,ArenaOffset.Cancel,ArenaOffset.Trace,ArenaOffset.Confirm,ArenaOffset.WaveTicket})
        {
            Check(ctor.Count(i=>i.Bank==2000 && i.ID==0 && Int(i.ArgData,4)==d.Base+n)==1,"Arrival initializer");
            foreach(var i in Code(n))
                Check(coopLengths.Value.TryGetValue((i.Bank,i.ID),out var sizes) && sizes.Contains(i.ArgData.Length),"Arrival layout "+i.Bank+"/"+i.ID);
        }
        if(t==0)
        {
            var send=Code(ArenaOffset.Relay);
            int relay=ctor.FindIndex(i=>i.Bank==2000 && i.ID==0 && Int(i.ArgData,4)==d.Base + ArenaOffset.Relay);
            int main=ctor.FindIndex(i=>i.Bank==2000 && i.ID==0 && Int(i.ArgData,4)==d.Base + ArenaOffset.Battle);
            Check(relay>=0 && relay<main && send.Any(i=>i.Bank==3 && i.ID==0 && Int(i.ArgData,4)==leaveCourt)
                && send.Any(i=>i.Bank==2003 && i.ID==69 && Int(i.ArgData,4)==courtReturn)
                && Code(ArenaOffset.Battle).Any(i=>i.Bank==3 && i.ID==0 && Int(i.ArgData,4)==courtReturn),"Party court conversation");
        }
        var observer=s.Events.Single(e=>e.ID==d.Base + ArenaOffset.Monitor);
        foreach(var i in observer.Instructions)
            Check(coopLengths.Value.TryGetValue((i.Bank,i.ID),out var lengths) && lengths.Contains(i.ArgData.Length),"Observer layout "+i.Bank+"/"+i.ID);
        Check(observer.Parameters.Count==10 && observer.Instructions.Count(i=>i.Bank==4 && i.ID is 7 or 9)==2,"Trace observer");
        CheckPartyReplan(observer);
        var poll=Code(ArenaOffset.Arrival);
        var timer=Code(ArenaOffset.Timeout);
        var cancel=Code(ArenaOffset.Cancel);
        bool Waits(EMEVD.Instruction i,int flag)=>i.Bank==3 && i.ID==0 && Int(i.ArgData,4)==flag && i.ArgData[1]==1;
        bool Publishes(EMEVD.Instruction i,int flag,int value)=>i.Bank==2003 && i.ID==69 && Int(i.ArgData,4)==flag && i.ArgData[8]==value;
        var fight=Code(ArenaOffset.Battle);
        CheckWaveDelay(s.Events.Single(e=>e.ID==d.Base+ArenaOffset.Battle));
        int first=ctor.FindIndex(i=>i.Bank==2000 && i.ID==0 && Int(i.ArgData,4)==d.Base+ArenaOffset.Arrival);
        Check(first>=5 && !fight.Any(i=>i.Bank==2007 && i.ID==4 && Int(i.ArgData)==msg+66),"Unconditional arrival prompt");
        foreach(bool guest in new[]{false,true})
        foreach(bool expected in new[]{false,true})
        {
            bool group=guest||expected, soloReady=false;
            int prompts=0;
            var calls=new List<int>();
            int k=first-5;
            for(;k<first+4;k++){
                var i=ctor[k];var a=i.ArgData;
                Check(coopLengths.Value.TryGetValue((i.Bank,i.ID),out var sizes) && sizes.Contains(a.Length),"Arrival dispatch layout");
                if(i.Bank==1003 && i.ID==5 && a[1]==1 && guest) k+=a[0];
                if(i.Bank==1003 && i.ID==1 && Int(a,4)==expectedGuests && expected==(a[1]==1)) k+=a[0];
                if(i.Bank==2003 && i.ID==66 && Int(a,4)==partyReady && a[8]==1) soloReady=true;
                if(i.Bank==1000 && i.ID==3) k+=a[0];
                if(i.Bank==2007 && i.ID==4 && Int(a)==msg+66) prompts++;
                if(i.Bank==2000 && i.ID==0) calls.Add(Int(a,4));
            }
            Check(k==first+4 && soloReady==!group && prompts==(group?1:0) &&
                calls.SequenceEqual(group?Enumerable.Range(d.Base+ArenaOffset.Arrival,3).Append(d.Base+ArenaOffset.Confirm):Array.Empty<int>()),"Solo/party arrival routing");
        }
        CheckConfirmation(Code(ArenaOffset.Confirm),d);
        int gate=fight.FindIndex(i=>Waits(i,partyReady));
        Check(gate>=0 && gate<fight.FindIndex(i=>i.Bank==2003 && i.ID==66 && Int(i.ArgData,4)==spawnSignal),"Early start");
        Check(Code(ArenaOffset.Watch).Any(i=>Waits(i,partyReady)),"Loss before party ready");
        if(hardcore) foreach(int n in new[]{ArenaOffset.Retreat,ArenaOffset.Exit}) Check(Code(n).Any(i=>Waits(i,partyReady)),"Exit before party ready");
        Check(timer.Any(i=>i.Bank==1 && i.ID==0 && BitConverter.ToSingle(i.ArgData,4)==Content.Online.ArrivalSeconds)
            && timer.Any(i=>Waits(i,partyReady)) && timer.Any(i=>Publishes(i,attempt,0))
            && timer.Any(i=>Publishes(i,arrivalCancelled,1)) && cancel.Any(i=>Waits(i,arrivalCancelled))
            && cancel.Any(i=>i.Bank==2003 && i.ID==14 && Int(i.ArgData,4)==homePlayer),"Timeout must return without loss");
        // A guest may have been treated as host when the map loaded.
        bool HostGuard(EMEVD.Instruction i)=>i.Bank==1003 && i.ID==6 && i.ArgData[0]==0 && i.ArgData[1]==1;
        int elapsed=timer.FindIndex(i=>i.Bank==0 && i.ID==0);
        int cancelAt=timer.FindIndex(i=>Publishes(i,attempt,0));
        Check(elapsed>=0 && cancelAt>elapsed && timer.Skip(elapsed+1).Take(cancelAt-elapsed-1).Any(HostGuard),
            "Guest timer cannot cancel the party after a role change");
        foreach(int wait in Enumerable.Range(0,poll.Count).Where(k=>poll[k].Bank==1001 && poll[k].ID==0))
            Check(HostGuard(poll[wait+1]),"Recheck host after each arrival wait");
        Check(!timer.Concat(cancel).Any(i=>i.Bank==2003 && i.ID is 66 or 69 && Int(i.ArgData,4)!=attempt &&
            Int(i.ArgData,4)!=arrivalCancelled),"Timeout cannot publish defeat or rewards");
        foreach(int guard in new[]{partyReady,retreat,cleared})
        {
            var during=new HashSet<int>{attempt,guard,active+t};
            Collect(s.Events.Single(e=>e.ID==d.Base + ArenaOffset.Timeout),during);
            Check(!during.Contains(arrivalCancelled) && during.Contains(attempt),"Timeout during play or retreat");
        }
        var waiting=new HashSet<int>{attempt,active+t};
        Collect(s.Events.Single(e=>e.ID==d.Base + ArenaOffset.Timeout),waiting);
        Check(waiting.Contains(arrivalCancelled) && !waiting.Contains(attempt),"Arrival timeout");
        // Execute one polling iteration before and after the stability delay.
        for(int expected=1;expected<=3;expected++)
        for(int before=0;before<=3;before++)
        for(int after=0;after<=3;after++)
        for(int mask=0;mask<8;mask++)
        {
            int clients=before,reads=0;
            bool started=false,inside=false;
            for(int k=0;k<poll.Count;k++)
            {
                var i=poll[k];var a=i.ArgData;
                if(i.Bank==1003 && i.ID==2 && (mask&4)!=0) break;
                if(i.Bank==1003 && i.ID==1 && Int(a,4)-expectedGuests>=expected) k+=a[0];
                if(i.Bank==1003 && i.ID==9 && clients<a[2]) k+=a[0];
                if(i.Bank==1000 && i.ID==3) k+=a[0];
                if(i.Bank==1000 && i.ID==4) break;
                if(i.Bank==3 && i.ID==7)
                {
                    Check(a[1]==1 && Int(a,4)==ArrivalZone(d),"Wrong group area");
                    inside=(mask&(1<<reads++))!=0;
                }
                if(i.Bank==1000 && i.ID==2 && !inside)break;
                if(i.Bank==1001 && i.ID==0 && BitConverter.ToSingle(a)==1f) clients=after;
                if(Publishes(i,partyReady,1))started=true;
            }
            Check(started==(before>=expected && after>=expected && mask==3),"Party loading race");
        }
    }
    static void CheckPartyReplan(Event observer)
    {
        var ops=observer.Instructions;
        int combat=ops.FindIndex(i=>i.Bank==4 && i.ID==9 && i.ArgData[8]==3);
        int at=ops.FindIndex(i=>i.Bank==1003 && i.ID==6);
        int plan=ops.FindIndex(i=>i.Bank==2004 && i.ID==20);
        Check(combat>0 && at>combat && plan>at && observer.Parameters.Any(p=>p.InstructionIndex==plan &&
            p.TargetStartByte==0 && p.SourceStartByte==0 && p.ByteCount==4),"Combat replan binding");
        foreach(int role in new[]{0,1,4})
        for(int w=1;w<=15;w++)
        {
            int count=0;
            foreach(var op in ops.Skip(at)){
                if(op.Bank==1003 && op.ID==6 && op.ArgData[1]==role)break;
                if(op.Bank==1003 && op.ID==2 && Int(op.ArgData,4)==spawnSignal+w-1)break;
                if(op.Bank==2004 && op.ID==20)count++;
            }
            Check(count==(role==0 && w%5!=0?1:0),"Replan ordinary waves on the party host only");
        }
    }
    static void CheckPartyWave(EMEVD s, MSBE map, Event moves, Arena d, int w, int? forcedShadow=null, bool darkWaves=false)
    {
        string where = d.Map + "/" + w;
        void Test(bool ok, string reason) => Check(ok, $"{where}: {reason}");
        if (w == 1)
        {
            CheckColosseumMap(s,map,d);
            CheckAshSpawns(s,map,d);
            var reserved = Enumerable.Range(partyFlags, phases + 4 - partyFlags).Concat(Enumerable.Range(rosterFlags,45)).Concat(Enumerable.Range(rosterRoll,3))
                .Concat(Enumerable.Range(shared, 15 * rotations)).Concat(Enumerable.Range(trace,20))
                .Concat(Enumerable.Range(traceSlot,36)).Concat(Enumerable.Range(traceWave,75))
                .Concat(Enumerable.Range(traceKey,32)).ToHashSet();
            var shadow=Enumerable.Range(shadowFlags,30).Concat(Enumerable.Range(shadowRoll,5))
                .Concat(Enumerable.Range(shadowTrace,33)).ToArray();
            Test(!reserved.Overlaps(shadow) && !FlagRegistry.Additional.Intersect(shadow).Any(),"shadow flag conflict");
            reserved.UnionWith(shadow);
            var hubEvents = EMEVD.Read(party + evPath(hub)).Events;
            Test(!hubEvents.Any(e => reserved.Contains((int)e.ID)), "hub event / party flag conflict");
            Test(!reserved.Contains(hubReady) && !reserved.Overlaps(Enumerable.Range(spawnSignal, 15))
                && !reserved.Overlaps(Enumerable.Range(randomSlot, 8)), "party signal conflict");
        }
        var ins = moves.Instructions;
        var labels = ins.Select((i, index) => (i, index)).Where(x => x.i.Bank == 1014).ToDictionary(x => x.i.ID, x => x.index);
        foreach (var i in ins)
            Test(coopLengths.Value.TryGetValue((i.Bank,i.ID), out var sizes) && sizes.Contains(i.ArgData.Length), $"layout {i.Bank}[{i.ID}]");
        var ctor = s.Events.Single(e => e.ID == 0).Instructions;
        var fight = s.Events.Single(e => e.ID == d.Base + ArenaOffset.Battle).Instructions;
        Test(fight.Count(i => i.Bank == 3 && i.ID == 0 && Int(i.ArgData,4) == spawnSignal + w - 1 && i.ArgData[1] == 0) == 1, "wave handshake");
        Test(!fight.Any(i => i.Bank == 4 && i.ID == 0), "stale solo kill gate");
        var possible = ins.Where(i => i.Bank == 2004 && i.ID == 5).Select(i => Int(i.ArgData)).ToHashSet();
        foreach (int actor in possible)
        {
            Test(map.Parts.GetEntries().Count(p => p.EntityID == actor) == 1 && !map.Regions.GetEntries().Any(p => p.EntityID == actor), $"missing or conflicting actor {actor}");
            var mob = map.Parts.Enemies.Single(x => x.EntityID == actor);
            Test(mob.ThinkParamID >= thinkBase && map.Parts.Enemies.Any(x => x.EntityID >= d.SpawnBase + ArenaOffset.Actors && (x.EntityID < d.SpawnBase+extraActor || x.EntityID == Alternative(d,w,1) || x.EntityID == Alternative(d,w,2)) &&
                x.NPCParamID == mob.NPCParamID && x.ModelName == mob.ModelName && x.ThinkParamID == mob.ThinkParamID), "actor stats");
            Test((s.Events.SingleOrDefault(e=>e.ID==50)?.Instructions??ctor)
                .Any(i=>i.Bank==2004 && i.ID==29 && Int(i.ArgData)==actor && i.ArgData[4]==1),"inactive actor loaded");
            Test(ctor.Any(i => i.Bank == 2004 && i.ID == 5 && Int(i.ArgData) == actor && i.ArgData[4] == 0), "actor not hidden");
        }
        var zones = map.Regions.Others.Where(x => x.EntityID >= CoopZone(d,0) && x.EntityID < CoopZone(d,0) + places).ToDictionary(x => (int)x.EntityID);
        Test(zones.Count == places && zones.Values.Select(x => x.Position).Distinct().Count() == places, "spawn ring");
        var npc = map.Parts.Enemies.Where(x => possible.Contains((int)x.EntityID))
            .ToDictionary(x => (int)x.EntityID, x => x.NPCParamID);
        var original = npc.Where(x => x.Key < d.SpawnBase + extraActor).Select(x => x.Value).Order().ToArray();
        if (w % 5 == 0)
        {
            int count = d.Id=="limgrave_colosseum" && w==5 ? 1 : d.Waves[w-1].Length;
            CheckBossBars(moves, Selected(d,w,0).Take(count).ToArray());
            Test(ins.Count(i=>i.Bank==2003 && i.ID==11)==2*count,"escort health bars");
        }
        Test(original.Length == d.Waves[w - 1].Length, "base roster");
        // Outcomes: reach both thresholds, lethal burst before 70%, lethal burst after 70%.
        for (int pick = 0; pick < (w % 5 == 0 ? 1 : 3); pick++)
        for (int players = 1; players <= 6; players++)
        for (int slot = -places; slot < 8; slot++)
        for (int outcome = 0; outcome < (w == 15 ? 3 : 1); outcome++)
        {
            // The sixth case exercises a multiplayer lobby whose count has not updated yet.
            int size = players == 6 ? 2 : Math.Min(players,4);
            int clients = players == 6 ? 0 : players - 1;
            int roll=forcedShadow??((players+slot+places+pick)%6-1);
            bool empowered=roll==0;
            var sent = new HashSet<int>();
            var boosted=new HashSet<int>();
            Dictionary<int,(int point,int phase)> RunPeer(bool guest)
            {
                var flags = new HashSet<int>(sent) { spawnSignal + w - 1 };
                if(!guest && roll>=0) flags.Add(heraldSlain);
                var red=new HashSet<int>();
                var filled=new HashSet<int>();
                var darkUnits=new HashSet<int>();
                var darkHeals=new HashSet<int>();
                if(darkWaves) flags.Add(shadeRun);
                var hud=new Dictionary<int,int>();
                var coords = new Dictionary<int,(int point,int phase)>();
                var enabled = new HashSet<int>();
                var monitored = new Dictionary<int,int>();
                var streaming = new HashSet<int>();
                var ranged = new HashSet<int>();
                var networked = new HashSet<int>();
                var fixedRate = new HashSet<int>();
                var authority = new HashSet<int>();
                bool released=false;
                int placementFrames=0;
                var awake = new HashSet<int>();
                var killed = new HashSet<int>();
                bool ready = false, lethal = false, finished = false;
                int phase = 0, boss = -1;
                for (int k = 0; k < ins.Count; k++)
                {
                    var i = ins[k];
                    var a = i.ArgData;
                    switch ((i.Bank, i.ID))
                    {
                        case (1003, 105):
                            if (a[1] == 1 ? guest : players > 1)
                            {
                                if (guest && a[0] is 7 or 10) phase++;
                                k = labels[a[0]];
                            }
                            break;
                        case (1003, 9):
                            Test(!guest && a[1] == 3, "client count authority");
                            if (clients < a[2]) k += a[0];
                            break;
                        case (1000, 103): k = labels[a[0]]; break;
                        case (1003, 101):
                            if (flags.Contains(Int(a,4)) == (a[1] == 1)) k = labels[a[0]];
                            break;
                        case (2003, 17):
                            if(Int(a)==shadowRoll)
                            {
                                Test(!guest && roll>=0 && Int(a,4)==shadowRoll+4,"shadow roll");
                                flags.Add(shadowRoll+roll);
                                break;
                            }
                            if (Int(a) == rosterRoll)
                            {
                                Test(!guest && w % 5 != 0 && Int(a,4) == rosterRoll + 2, "roster authority");
                                flags.Add(rosterRoll + pick);
                                break;
                            }
                            Test(!guest && slot >= 0, "formation RNG");
                            flags.Add(Int(a) + slot);
                            break;
                        case (1003, 1):
                            if (flags.Contains(Int(a,4)) == (a[1] == 1)) k += a[0];
                            break;
                        case (1003, 5):
                            if (guest) k += a[0];
                            break;
                        case (1003, 202):
                            Test(!guest && a[1] == 0, "host exclusion");
                            if (slot >= 0 || Int(a,8) != CoopZone(d,-1-slot)) k += a[0];
                            break;
                        case (2003, 69):
                            Test(!guest && sent.Add(Int(a,4)), "duplicate or client flag");
                            flags.Add(Int(a,4));
                            break;
                        case (3, 0):
                            if(Int(a,4)==revealWave+w-1) released=true;
                            if (a[0] == 255) ready |= flags.Contains(Int(a,4));
                            else Test(flags.Contains(Int(a,4)), "missing signal");
                            break;
                        case (0, 0):
                            if (a[2] == 255) { Test(ready, "missing selection"); ready = false; }
                            if (a[2] == 1) Test(killed.SetEquals(enabled), "kill gate");
                            break;
                        case (2000, 0):
                            if(Int(a,4)==d.Base + ArenaOffset.Monitor) monitored.Add(Int(a,12),Int(a,8));
                            if(Int(a,4)==d.Base+hudEvent) hud.Add(Int(a,12),Int(a,8));
                            break;
                        case (2004,8):
                            if(Int(a,4)==redPower) Test(red.Add(Int(a)),"double red");
                            if(Int(a,4)==shadePower) Test(darkUnits.Add(Int(a)),"duplicate dark effect");
                            if(Int(a,4)==redFill){
                                bool dark=k>0 && ins[k-1].Bank==2004 && ins[k-1].ID==8 && Int(ins[k-1].ArgData,4)==shadePower;
                                Test((dark?darkHeals:filled).Add(Int(a)),"double heal");
                            }
                            break;
                        case (2004, 28): Test(!guest && authority.Add(Int(a)), "guest authority"); break;
                        case (2004, 63): if(BitConverter.ToSingle(a,4)==600f) ranged.Add(Int(a)); break;
                        case (2004, 70): if(a[4]==0)networked.Add(Int(a)); break;
                        case (2004, 34):
                            if(a[4]==1 && a[5]==0)fixedRate.Add(Int(a));
                            else fixedRate.Remove(Int(a));
                            break;
                        case (2004, 29):
                            int id=Int(a);
                            if(a[4]==0)
                                Test(!released && streaming.Add(id) && ranged.Contains(id) && networked.Contains(id)
                                    && fixedRate.Contains(id) && (guest || authority.Contains(id)), "preload order");
                            else Test(flags.Contains(complete+w-1) && streaming.Remove(id),"early unload");
                            break;
                        case (2004, 5):
                            Test(released && streaming.Contains(Int(a)), "spawn before host reveal");
                            Test(enabled.Add(Int(a)), "duplicate spawn"); break;
                        case (2004, 41):
                            Test(enabled.Contains(Int(a)), "party transfer before activation");
                            placementFrames=0;
                            coords.Add(Int(a), (Int(a,8),phase)); break;
                        case (1001, 1): placementFrames+=Int(a); break;
                        case (2004, 1):
                            if(a[4]==1){
                                Test(coords.ContainsKey(Int(a)) && placementFrames==(w%5!=0 && size>1?1:3),
                                    "AI timing after placement");
                                awake.Add(Int(a));
                            }
                            break;
                        case (2003, 11): if (a[0] == 1) boss = Int(a,4); break;
                        case (4, 2):
                            Test(!guest && Int(a,4) == boss && a[8] == 5, "boss HP gate");
                            if (a[0] == 254)
                            {
                                phase++;
                                Test(BitConverter.ToSingle(a,12) == (phase == 1 ? Content.Online.FirstPhase : Content.Online.SecondPhase), "HP threshold");
                                lethal |= outcome == phase;
                            }
                            else Test(a[0] == 2 && BitConverter.ToSingle(a,12) == 0, "lethal check");
                            break;
                        case (1000, 101): if (lethal) k = labels[a[0]]; break;
                        case (4, 0): if (a[0] == 1) killed.Add(Int(a,4)); break;
                        case (2003, 66): finished = Int(a,4) == spawnSignal + w - 1 && a[8] == 0; break;
                    }
                }
                Test(enabled.SetEquals(monitored.Values),"Missing observer or duplicate slot");
                Test(enabled.SetEquals(hud.Values) && red.SetEquals(filled) && red.IsSubsetOf(enabled),"shadow HUD");
                Test(darkUnits.SetEquals(darkHeals) && (darkWaves?enabled.SetEquals(darkUnits):darkUnits.Count==0),"dark wave isolation");
                Test(red.Count==(empowered?(w%5==0?BossCount(d,w):1):0),"shadow count");
                if(guest) Test(red.SetEquals(boosted),"shadow sync"); else boosted.UnionWith(red);
                if(empowered && w%5==0) Test(red.SetEquals(Selected(d,w,0).Take(BossCount(d,w))),"boosted escorts");
                Test(streaming.Count==0 && fixedRate.Count==0,"Leaked streaming or network slot");
                Test(finished && flags.Contains(complete + w - 1), "no completion");
                Test(enabled.SetEquals(coords.Keys) && awake.SetEquals(enabled), "AI or position");
                Test(coords.Values.Select(x => x.point).Distinct().Count() == enabled.Count && coords.Values.All(x => zones.ContainsKey(x.point)), "overlapping placements");
                if (slot < 0)
                {
                    var occupied = zones[CoopZone(d,-1-slot)].Position;
                    Test(coords.Values.All(x => System.Numerics.Vector3.Distance(occupied, zones[x.point].Position) > 8.4f), "host overlap");
                }
                return coords;
            }
            var host = RunPeer(false);
            var peer = RunPeer(true);
            Test(host.SequenceEqual(peer), $"desync {players} {outcome} {slot}");
            int start = w == 15 ? 1 : d.Id=="limgrave_colosseum" && w==5 ? size+2 : d.Waves[w-1].Length*size;
            if (w % 5 == 0)
                Test(host.Keys.Count(id => original.Contains(npc[id])) == original.Length, "Boss count");
            if (w % 5 != 0)
            {
                Test(sent.Contains(Choice(w) + pick) && sent.Count(x => x >= Choice(w) && x < Choice(w)+3) == 1, "shared roster");
                var copies = Enumerable.Range(0, size).SelectMany(_ => Selected(d,w,pick).Select(id => npc[id])).Order();
                if(empowered) start++;
                Test(host.Keys.Except(boosted).Select(id => npc[id]).Order().SequenceEqual(copies) &&
                    boosted.All(id=>copies.Contains(npc[id])), "proportional roster");
            }
            Test(host.Values.Count(x => x.phase == 0) == start, $"wrong starting size p={players} slot={slot} expected={start} got={host.Count} flags={string.Join(',',sent)}");
            Test(host.Values.Count(x => x.phase == 1) == (w == 15 && size > 1 && outcome != 1 ? size : 0), "first reinforcement");
            Test(host.Values.Count(x => x.phase == 2) == (w == 15 && size > 1 && outcome == 0 ? 1 : 0), "second reinforcement");
            partyChecks++;
        }
    }
}
