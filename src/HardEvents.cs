using SoulsFormats;
using Event = SoulsFormats.EMEVD.Event;
using Inst = SoulsFormats.EMEVD.Instruction;
partial class Program
{
    static void LocalEvent() => I(2000,2,B(0));
    static void RecordFall()
    {
        for(int i=0;i<DeathCode.Fall.Length*8;i++)
            Flag(DeathCode.First-DeathCode.Fall.Length*8+i,(DeathCode.Fall[i/8]>>(i%8))&1);
    }
    static void MarkLost()
    {
        for(int i=0;i<DeathCode.Stamp.Length*8;i++)
            Flag(DeathCode.First+i,(DeathCode.Stamp[i/8]>>(i%8))&1);
        Flag(retired);
        Flag(hubReady,0);
        Save();
        Msg(msg+50);
        Stop();
    }
    static void HardHub(string root,bool online)
    {
        string path=root+evPath(hub);
        var s=EMEVD.Read(path);
        var launch=s.Events.Single(e=>e.ID==launchArena);
        var start=launch.Instructions.Single(i=>i.Bank==2003 && i.ID is 66 or 69 && Int(i.ArgData,4)==singleArena && i.ArgData[8]==0);
        start.ArgData[8]=1;
        if(online)
        {
            // Snapshot thresholds on the host before the warp. Do not infer
            // a wipe if fewer clients return, including after a disconnect.
            int at=launch.Instructions.IndexOf(start);
            for(int n=1;n<=3;n++)
            {
                launch.Instructions.Insert(at++,new Inst(2003,66,new object[]{B(0),initialGuests+n,B(0)}));
                launch.Instructions.Insert(at++,new Inst(1003,9,new object[]{B(1),B(3),B(n)}));
                launch.Instructions.Insert(at++,new Inst(2003,66,new object[]{B(0),initialGuests+n,B(1)}));
            }
        }
        if(online) HardHall(s);
        Prefix(launch,()=>{EndIf(retired);EndIf(wiped);});
        New(s,hardWatch);
        LocalEvent();
        // A prologue respawn must finish before arming either loss detector.
        IfFlag(duel,0);
        Goto(0,retired);
        if(online)
        {
            // Spectating is not a loss. Only a host respawning at the table after
            // falling in a still-open arena may publish the party wipe.
            Goto(1,wiped);
            ToGuest(1);
            EndIf(attempt,0);
            EndIf(participant,0);
            EndIf(lastStand,0);
            EndIf(finalClear);
            EndIf(retreat);
            for(int n=1;n<=3;n++)
            {
                SkipOff(initialGuests+n,3);
                I(1003,9,B(1),B(3),B(n));
                Jump(2+n);
                Stop();
                Label(2+n);
            }
            Net(wiped);
            Label(1);
            IfFlag(wiped);
            EndIf(finalClear);
            EndIf(retreat);
            EndIf(lastStand,0);
            EndIf(participant,0);
            MarkLost();
        }
        else
        {
            Goto(1,death);
            IfFlag(joined);
            I(4,0,(sbyte)0,10000,B(1),(sbyte)0,1f);
            Label(1);
            RecordFall();
            MarkLost();
        }
        Label(0);
        Msg(msg+50);
        Stop();
        if(online)
        {
            New(s,partyReturnEvent);
            LocalEvent();
            Wait(1f);
            EndIf(wiped);
            Flag(participant,0);
            Reset(DeathCode.First-DeathCode.Fall.Length*8,DeathCode.First-1);
        }
        // A charge lasts for the entire visit, including arena reloads.
        New(s,checkFeather);
        LocalEvent();
        SkipOff(featherArmed,1);
        I(2004,12,10000,B(0));
        SkipOff(featherShield,1);
        I(2004,15,10000,B(0));
        Reset(featherSpent,featherShield);
        New(s,lossWatch);
        LocalEvent();
        EndIf(retired);
        EndIf(wiped);
        EndIf(legacySignGiven,0);
        Wait(0.7f);
        I(2003,24,B(3),legacySign,1);
        Flag(legacySignGiven,0);
        Save();
        // A normal starter already owns Memory of Grace. Only fill a missing slot.
        New(s,hardSettlement);
        LocalEvent();
        if(online) HostOnly();
        EndIf(retired);
        EndIf(wiped);
        Wait(1f);
        I(3,4,(sbyte)0,B(3),memoryOfGrace,B(0));
        Give(memoryExitLot);
        Save();
        var payout=s.Events.Single(e=>e.ID==settleRun);
        var body=payout.Instructions.ToList();
        payout.Instructions.Clear();
        ev=payout;
        if(online) { HostOnly(); Wait(0.25f); }
        EndIf(retired);
        EndIf(wiped);
        EndIf(death);
        Goto(19,retreat,0);
        if(online) PartyDelay(2f);
        Wait(1.1f);
        I(1003,1,B(2),B(1),B(0),60000);
        Give(2000);
        Flag(60000);
        // Retain the hub fallback for older saves and solo retreats.
        if(online) Goto(17,exitAwarded);
        for(int t=0;t<stageCount;t++)
        {
            SkipOff(lastTier+t,ExitWaves(t)*5);
            for(int w=1;w<=ExitWaves(t);w++)
            {
                SkipOff(lastWave+w-1,4);
                SkipOff(insured,1);
                Give(ExitLot(t,w,true));
                I(1003,1,B(1),B(1),B(0),insured);
                Give(ExitLot(t,w,false));
            }
        }
        if(online) Label(17);
        SkipOff(insured,1);
        Msg(msg+52);
        I(1003,1,B(1),B(1),B(0),insured);
        Msg(msg+51);
        Jump(18);
        Label(19);
        // Only the completed-run path falls through to the trophy. Both exits
        // and an empty settlement jump directly to label 18.
        int endOfRun=body.FindIndex(i=>i.Bank==1014 && i.ID==18);
        Check(endOfRun>0,"Missing settlement cleanup");
        ev.Instructions.AddRange(body.Take(endOfRun));
        if(!online) foreach(var (t,arena) in Battles())
        {
            bool ash=arena.AshTier>0;
            int branch=t==0?0:1;
            SkipOff(finalClear,5);
            SkipOff(firstTier+t,4);
            if(t==0) I(1003,1,B(2),B(1),B(0),retryRun);
            SkipOff(lastTier+t,2+branch);
            SkipOff(lastWave+14,1+branch);
            if(t!=0) I(1003,1,B(1),B(ash?0:1),B(0),ashRun);
            Give(TrophyLot(t,ash));
        }
        ev.Instructions.AddRange(body.Skip(endOfRun));
        int cleanup=ev.Instructions.FindIndex(i=>i.Bank==1014 && i.ID==18)+1;
        if(online) ev.Instructions.Insert(cleanup,new Inst(2003,66,new object[]{B(0),exitAwarded,B(0)}));
        ev.Instructions.Insert(cleanup,new Inst(2003,22,new object[]{retreat,insured,B(0)}));
        ev.Instructions.Insert(cleanup,new Inst(2003,66,new object[]{B(0),lastStand,B(0)}));
        if(online)
            foreach(var i in ev.Instructions)
            {
                if(i.Bank==2003 && i.ID==4 && !IsWaveBundle(Int(i.ArgData))) i.ID=36;
                if(i.Bank==2003 && (i.ID==66 && Int(i.ArgData,4)!=hubReady || i.ID==22)) Share(i);
            }
        if(online)
        {
            PersonalRewards(s,true);
            PriestRewards(s,true);
        }
        s.Write(path);
    }
    static void WatchKills(EMEVD s,int start,bool online)
    {
        // Arena enemies give zero runes. Hook the actual activation so skipped
        // variants and cancelled reinforcements never count as kills. Replacing
        // one instruction preserves all nested team-size and roster skip counts.
        int slot=0;
        int id=start+2426;
        foreach(var source in s.Events.Where(e=>online ? e.ID>start+2430 && e.ID<=start+2445 : e.ID==start+2420))
        {
            var code=source.Instructions;
            for(int j=0;j<code.Count;j++)
            {
                var ai=code[j];
                if(ai.Bank!=2004 || ai.ID!=20) continue;
                code[j]=new Inst(2000,0,new object[]{slot++,id,Int(ai.ArgData)});
            }
        }
        Check(slot>=15,"Missing kill watchers");
        New(s,id,false);
        LocalEvent();
        // Both instructions take the spawned character from the event argument.
        ev.Parameters.Add(new EMEVD.Parameter(ev.Instructions.Count,0,0,4));
        I(2004,20,0);
        ev.Parameters.Add(new EMEVD.Parameter(ev.Instructions.Count,4,0,4));
        I(4,0,(sbyte)0,0,B(1),(sbyte)0,1f);
        EndIf(retreat);
        EndIf(retired);
        EndIf(wiped);
        Alive();
        I(4,5,(sbyte)1,10000,898012,B(1),(sbyte)0,1f);
        I(1000,2,B(0),B(0),(sbyte)1);
        I(2004,8,10000,898023);
        Stop();
    }
    static void RelicArena(EMEVD s,EMEVD.Event ctor,int init,int t,Arena d)
    {
        void Local(int offset)
        {
            int id=d.Base+offset;
            ctor.Instructions.Insert(init++,new Inst(2000,0,new object[]{0,id,0}));
            New(s,id,false);
            LocalEvent();
            EndIf(retired);
            EndIf(wiped);
            EndIf(retreat);
        }
        void Hp(int group,int comparison)=>I(4,14,(sbyte)group,10000,(sbyte)comparison,1,(sbyte)0,1f);
        void Equipped(int group,int effect,int state)=>I(4,5,(sbyte)group,10000,effect,B(state),(sbyte)0,1f);
        // Ignore already cleared waves on reload. Check the local wearer only at the transition.
        for(int w=0;w<15;w++)
        {
            Local(2470+w);
            EndIf(cleared+w);
            IfFlag(cleared+w);
            EndIf(retreat);
            EndIf(wiped);
            EndIf(retired);
            Alive();
            Equipped(1,heartEffect,1);
            I(1000,2,B(0),B(0),(sbyte)1);
            I(2004,8,10000,waveHeal);
            Stop();
        }
        Local(2425);
        EndIf(featherSpent);
        Equipped(1,featherEffect,1);
        Hp(1,2); // Require more than one HP before arming.
        IfFlag(active+t,1,1);
        I(0,0,(sbyte)0,B(1),(sbyte)1);
        EndIf(retreat);
        EndIf(wiped);
        EndIf(retired);
        Flag(featherArmed);
        I(2004,12,10000,B(1));
        Hp(-1,0);
        Equipped(-1,featherEffect,0);
        IfFlag(active+t,0,-1);
        IfFlag(retreat,1,-1);
        IfFlag(wiped,1,-1);
        I(0,0,(sbyte)0,B(1),(sbyte)-1);
        Hp(1,0);
        I(1000,101,B(0),B(1),(sbyte)1);
        I(2004,12,10000,B(0));
        Flag(featherArmed,0);
        Stop(1);
        Label(0);
        Flag(featherSpent);
        Flag(featherShield);
        I(2004,15,10000,B(1));
        I(2004,12,10000,B(0));
        Flag(featherArmed,0);
        I(2004,8,10000,rescueHeal);
        Msg(msg+53);
        Save();
        Wait(3f);
        // Retreat takes ownership of invincibility until the warp.
        EndIf(retreat);
        I(2004,15,10000,B(0));
        Flag(featherShield,0);
        Stop();
    }
    static void HardArena(string root,bool online,int t,Arena d)
    {
        string path=root+evPath(d.Map);
        var s=EMEVD.Read(path);
        var ctor=s.Events.Single(e=>e.ID==0);
        int init=ctor.Instructions.FindIndex(i=>i.Bank==2000 && i.ID==0 && Int(i.ArgData,4)==d.Base + ArenaOffset.Watch);
        Check(init>=0,"Hardcore arena initializer");
        for(int n=2;n<=4;n++)
            ctor.Instructions.Insert(init,new Inst(2000,0,new object[]{0,d.Base + ArenaOffset.Battle+n,0}));
        WatchKills(s,d.Base,online);
        if(t==0) SpiritFight(s,d,online,true);
        if(d==Lake) DuelFights(s,online,true);
        RelicArena(s,ctor,init,t,d);
        var fight=s.Events.Single(e=>e.ID==d.Base + ArenaOffset.Battle);
        var code=fight.Instructions;
        // Cut off wave progression once the exit handshake has started.
        for(int i=code.Count-1;i>=0;i--)
            if(code[i].Bank==2003 && code[i].ID is 66 or 69 &&
                (Int(code[i].ArgData,4)>=cleared && Int(code[i].ArgData,4)<cleared+15 ||
                 Int(code[i].ArgData,4)>=spawnSignal && Int(code[i].ArgData,4)<spawnSignal+15))
                code.Insert(i,new Inst(1003,2,new object[]{B(0),B(1),B(0),retreat}));
        if(t==0)
        {
            int finish=code.FindIndex(i=>i.Bank==2003 && i.ID==66 && Int(i.ArgData,4)==heraldSlain);
            Check(finish>0,"Missing Herald victory");
            code.Insert(finish-1,new Inst(1003,2,new object[]{B(0),B(1),B(0),retreat}));
        }
        Prefix(fight,()=>{EndIf(retired); EndIf(wiped); EndIf(retreat);});
        Rebuild(s,d.Base + ArenaOffset.Watch);
        LocalEvent();
        if(online) IfFlag(partyReady);
        EndIf(retired);
        EndIf(wiped);
        I(4,0,(sbyte)0,10000,B(1),(sbyte)0,1f);
        EndIf(retreat);
        RecordFall();
        if(online)
        {
            // Local proof of a fall, even for guests. A newly joined, living
            // character must never inherit another group's elimination.
            Flag(participant);
            HostOnly();
            Net(lastStand);
            Save();
            Stop();
        }
        else
        {
            Flag(death);
            MarkLost();
        }
        foreach(bool paid in new[]{false,true})
        {
            New(s,d.Base+(paid?ArenaOffset.Exit:ArenaOffset.Retreat),false);
            // The host alone owns the item and publishes the team award.
            if(online) HostOnly(); else LocalEvent();
            EndIf(retired);
            EndIf(wiped);
            if(online) IfFlag(partyReady);
            int effect=paid ? shardEffect : memoryEffect;
            I(2004,21,10000,effect);
            I(4,5,(sbyte)0,10000,effect,B(1),(sbyte)0,1f);
            if(online) Flag(trace+(paid?5:4));
            EndIf(retreat);
            if(online) { EndIf(exitAwarded); EndIf(arrivalCancelled); }
            EndIf(lastStand);
            EndIf(death);
            if(t==0)
            {
                EndIf(trialWon);
                I(1003,1,B(1),B(1),B(0),heraldRetry);
            }
            EndIf(cleared+14);
            EndIf(finalClear);
            EndIf(active+t,0);
            if(paid)
            {
                I(3,4,(sbyte)0,B(3),shard,B(1));
                I(2003,24,B(3),shard,1);
            }
            I(2004,15,10000,B(1));
            if(online)
            {
                // Award while all peers are still in the arena. A fast host can
                // otherwise settle in the hub before a slow guest has arrived.
                Net(insured,paid?1:0);
                for(int w=1;w<=ExitWaves(t);w++)
                {
                    SkipOff(lastWave+w-1,1);
                    I(2003,36,ExitLot(t,w,paid));
                }
                Net(exitAwarded);
                Net(retreat);
            }
            else {Flag(insured,paid?1:0);Flag(retreat);}
            Save();
            Stop();
        }
        New(s,d.Base + ArenaOffset.Return,false);
        LocalEvent();
        if(online)
        {
            IfFlag(retreat,1,-1);
            IfFlag(exitAwarded,1,-1);
            I(0,0,(sbyte)0,B(1),(sbyte)-1);
        }
        else IfFlag(retreat);
        EndIf(retired);
        EndIf(wiped);
        if(online)
        {
            I(2004,15,10000,B(1));
            Flag(trace+6);
            Reset(personalTicket,personalTicket+3);
            // Keep the host on the arena until the guests start their warp.
            I(1003,5,B(1),(sbyte)1);
            Wait(2f);
        }
        Wait(0.75f);
        Home();
        Stop();
        s.Write(path);
    }
}
