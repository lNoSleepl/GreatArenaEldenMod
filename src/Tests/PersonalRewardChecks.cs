using SoulsFormats;
partial class Program
{
    static void StoryReturn(HashSet<int> f,Arena d)
    {
        f.UnionWith([personalMigrated,waveReceipt,personalWin,lastTier+Tier(d),lastWave+14]);
        if(d.AshTier>0)f.Add(ashRun);else f.Remove(ashRun);
        for(int b=0;b<4;b++)
            if((RouteNumber(d)&(1<<b))!=0)f.Add(personalTicket+b);
    }
    static void CheckPersonalRewards(EMEVD h,bool hard)
    {
        var e=h.Events.Single(x=>x.ID==personalSettlement);
        var host=h.Events.Single(x=>x.ID==settleRun);
        Check(h.Events.Single(x=>x.ID==0).Instructions.Count(i=>i.Bank==2000 && i.ID==0 &&
            Int(i.ArgData,4)==personalSettlement)==1,"Personal settlement init");
        Check(h.Events.Single(x=>x.ID==launchArena).Instructions.Count(i=>i.Bank==2003 && i.ID==69 &&
            Int(i.ArgData,4)==personalWin && i.ArgData[8]==0)==stageCount,"Stale victory receipt");
        Check(e.Instructions[0].Bank==2000 && e.Instructions[0].ID==2 &&
            !e.Instructions.Any(i=>i.Bank==2003 && i.ID is 36 or 69 or 63) &&
            !host.Instructions.Any(i=>i.Bank==2003 && i.ID is 4 or 36 && StoryLot(Int(i.ArgData))),"Personal event isolation");
        foreach(var i in e.Instructions)
        {
            Check(coopLengths.Value[(i.Bank,i.ID)].Contains(i.ArgData.Length),"Story settlement layout");
            if(i.Bank==1003 && i.ID==101 || i.Bank==1000 && i.ID==103)
                Check(e.Instructions.Count(x=>x.Bank==1014 && x.ID==i.ArgData[0])==1,"Story reward label");
        }
        foreach(var (t,d) in Battles())
        {
            bool ash=d.AshTier>0;
            int clear=PersonalClear(t,ash);
            var hostFlags=new HashSet<int>{attempt,firstTier+t,lastTier+t,lastWave+14,finalClear,60000,singleArena,seedEligible};
            if(ash)hostFlags.Add(ashRun);
            var lots=Collect(host,hostFlags);
            Check(hostFlags.Contains(personalWin)&&hostFlags.Contains(waveReceipt)&&!lots.Any(StoryLot),"Host receipt");
            var legacy=new HashSet<int>{Access(t+1,ash),milestoneBase+t};
            Check(!Collect(e,legacy).Contains(extra) && legacy.Contains(clear),"Legacy clear");
            foreach(bool dark in new[]{false,true})
            {
                var f=new HashSet<int>{Access(t+1,ash)};
                if(dark)f.Add(darkPath);
                StoryReturn(f,d);
                foreach(int blocked in new[]{arrivalCancelled,retreat,death,wiped,retired,shadeReceipt,personalWin,waveReceipt,lastWave+14})
                {
                    var bad=new HashSet<int>(f);
                    if(blocked==personalWin||blocked==waveReceipt||blocked==lastWave+14)bad.Remove(blocked);else bad.Add(blocked);
                    Check(!Collect(e,bad).Any()&&!bad.Contains(clear),"Ineligible story return "+blocked);
                }
                var paid=Collect(e,f);
                Check(f.Contains(clear) && paid.Count(x=>x==extra)==1 && paid.Count(x=>x==FirstRuneLot(t))==1 &&
                    paid.Contains(TrophyLot(t,ash))==hard && paid.Contains(PhysickLot(t))==(t>0&&!ash) &&
                    paid.Count(x=>x==memoryLot)==1 && paid.Contains(tearLot)==(t==1),"Story payout "+d.Id);
                if(hard)f.Add(t==0?pumpkinClaim:relics.Single(r=>r.Tier==t&&r.Ash==ash).Claim);
                StoryReturn(f,d);
                Check(Collect(e,f).All(x=>!ash&&t>0&&x==PhysickLot(t)),"No duplicate firsts "+d.Id);
                if(t==0)continue;
                var other=(ash?stages:ashPath)[t];
                StoryReturn(f,other);
                var second=Collect(e,f);
                Check(second.Contains(extra) && !second.Contains(memoryLot) && !second.Contains(tearLot) &&
                    second.Contains(PhysickLot(t)) && f.Contains(PersonalClear(t,!ash)),"Both paths "+d.Id);
            }
        }
        Console.WriteLine("PASS personal story settlement, 15 arenas, legacy saves, replay and mixed paths, hardcore="+hard);
    }
    static void CheckStoryRun(EMEVD s,Arena d)
    {
        var ev=s.Events.Single(e=>e.ID==d.Base+ArenaOffset.StoryTicket);
        Check(s.Events.Single(e=>e.ID==d.Base+ArenaOffset.WaveTicket).Instructions.Count(op=>
            op.Bank==2000 && op.ID==0 && Int(op.ArgData,4)==ev.ID)==1,"Story ticket initializer");
        foreach(var op in ev.Instructions)
            Check(coopLengths.Value[(op.Bank,op.ID)].Contains(op.ArgData.Length),"Personal run layout");
        List<int> Run(EMEVD.Event code,HashSet<int> f,bool win=true)
        {
            var lots=new List<int>();
            var ops=code.Instructions;
            for(int pc=0;pc<ops.Count;pc++)
            {
                var i=ops[pc];var a=i.ArgData;
                bool Match()=>f.Contains(Int(a,4))==(a[1]==1);
                switch(i.Bank,i.ID){
                    case (3,0):
                        int key=Int(a,4);
                        if(win && (key==trialWon||key==duelWin||key==complete+14))f.Add(key);
                        if(!Match())return lots;break;
                    case (1003,2):if(Match())return lots;break;
                    case (1003,101):if(Match())pc=ops.FindIndex(x=>x.Bank==1014 && x.ID==a[0]);break;
                    case (2003,66):if(a[8]==1)f.Add(Int(a,4));else f.Remove(Int(a,4));break;
                    case (2003,22):f.RemoveWhere(k=>k>=Int(a)&&k<=Int(a,4));break;
                    case (2003,4):lots.Add(Int(a));break;
                    case (1000,4):return lots;
                    case (2000,2):case (2000,5):case (1014,_):case (2004,8):break;
                    default:throw new Exception("Personal story opcode "+i.Bank+"/"+i.ID);
                }
            }
            return lots;
        }
        var party=new HashSet<int>{active+Tier(d),partyReady};
        Run(ev,party);
        for(int b=0;b<4;b++)Check(party.Contains(personalTicket+b)==((RouteNumber(d)&(1<<b))!=0),"Local route");
        foreach(bool dark in new[]{false,true})
        foreach(bool win in new[]{false,true})
        foreach(bool eligible in new[]{false,true})
        {
            var f=new HashSet<int>(party);
            if(dark)f.Add(darkPath);
            if(Tier(d)==0){
                f.Add(spiritRun);
                if(eligible)f.Add(heraldSlain);
                Run(ev,f,win);
                Check(f.Contains(spiritDefeated)==(eligible&&dark&&win),"Spirit path");
            }else{
                f.UnionWith([shadeRun,spawnSignal+14,accepted,briefed]);
                if(eligible)f.Add(PersonalClear(Tier(d),d.AshTier>0));
                var receipt=s.Events.Single(e=>e.ID==d.Base+2496);
                foreach(int missing in new[]{accepted,briefed}){
                    var incomplete=new HashSet<int>(f);
                    incomplete.Remove(missing);
                    Check(Run(receipt,incomplete,win).Count==0,"Bearer quest prerequisite");
                }
                Check(Run(receipt,f,win).SequenceEqual(eligible&&!dark&&win?new[]{soulLot}:Array.Empty<int>()) &&
                    Run(receipt,f,win).Count==0,"Bearer path "+d.Id);
            }
            if(d!=Lake)continue;
            int claim=0;
            for(int i=0;i<champions.Length;i++){
                var duel=new HashSet<int>{partyReady,active+duelTier,runeDuel};
                if(dark)duel.Add(darkPath);
                if(eligible)duel.UnionWith([PersonalClear(i,false),PersonalClear(i,true)]);
                for(int bit=0;bit<3;bit++)if((i&(1<<bit))!=0)duel.Add(runeDuel+1+bit);
                var expected=eligible&&!dark&&win&&champions[i].Good!=0;
                foreach(bool ash in new[]{true,false}){
                    var oneSide=new HashSet<int>(duel);
                    oneSide.Remove(PersonalClear(i,ash));
                    Check(Run(ev,oneSide,win).Count==0,"Unfinished pair");
                }
                Check(Run(ev,duel,win).SequenceEqual(expected?new[]{duelLot+10*i}:Array.Empty<int>()),"Duel path "+i);
                if(champions[i].Good!=0){
                    duel.Remove(duelWin);duel.Add(runeClaims+claim++);
                    Check(Run(ev,duel,win).Count==0,"Duel replay");
                }
            }
        }
    }
}
