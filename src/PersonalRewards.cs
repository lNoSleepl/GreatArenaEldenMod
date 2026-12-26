using SoulsFormats;
using Event = SoulsFormats.EMEVD.Event;
partial class Program
{
    const int personalSettlement=11102485;
    static int personalReady=>FlagRegistry.Start("rewards.personal.ready");
    static int personalWin=>FlagRegistry.Start("rewards.personal.won");
    static int personalTicket=>FlagRegistry.Start("rewards.personal.ticket");
    static int personalMigrated=>FlagRegistry.Start("rewards.personal.migrated");
    static int PersonalClear(int tier,bool ash)=>ash && tier>0
        ?FlagRegistry.Start("rewards.personal.ash")+tier-1
        :FlagRegistry.Start("rewards.personal.memory")+tier;
    static int RouteNumber(Arena d)=>1+Tier(d)+(d.AshTier>0?lastStage:0);
    static bool StoryLot(int id)=>id==extra || id==memoryLot || id==tearLot ||
        Enumerable.Range(0,stageCount).Any(t=>id==FirstRuneLot(t) || t>0 && id==PhysickLot(t));

    static void RequireBearerPath(Arena d)
    {
        EndIf(darkPath);
        EndIf(accepted,0);
        EndIf(briefed,0);
        EndIf(PersonalClear(Tier(d),d.AshTier>0),0);
    }

    // This event is started alongside the wave ticket on both host and guests.
    // The map, not the host's guide menu, identifies the participant's route.
    static void RegisterStoryRun(EMEVD s,Arena d)
    {
        New(s,d.Base+ArenaOffset.StoryTicket,false);
        LocalEvent();
        Flag(personalReady,0);
        Reset(personalTicket,personalTicket+3);
        IfFlag(partyReady);
        EndIf(arrivalCancelled);
        EndIf(active+Tier(d),0);
        EndIf(wiped);
        EndIf(retired);
        EndIf(retreat);
        if(d==Lake) Goto(0,runeDuel);
        if(Tier(d)==0) Goto(0,spiritRun);
        EndIf(shadeRun);
        for(int bit=0;bit<4;bit++)
            if((RouteNumber(d)&(1<<bit))!=0) Flag(personalTicket+bit);
        Stop();
        if(d!=Lake && Tier(d)!=0)return;

        Label(0);
        bool spirit=d!=Lake;
        int win=spirit?trialWon:duelWin;
        EndIf(win);
        IfFlag(win);
        EndIf(death);
        EndIf(retreat);
        EndIf(wiped);
        EndIf(retired);
        if(spirit)
        {
            EndIf(darkPath,0);
            EndIf(heraldSlain,0);
            EndIf(spiritDefeated);
            Flag(spiritDefeated);
            Save();
            Stop();
            return;
        }
        EndIf(darkPath);
        int claim=0;
        for(int i=0;i<champions.Length;i++)
        {
            if(champions[i].Good==0)continue;
            for(int bit=0;bit<3;bit++) Goto(i+1,runeDuel+1+bit,1-((i>>bit)&1));
            EndIf(PersonalClear(i,false),0);
            EndIf(PersonalClear(i,true),0);
            EndIf(runeClaims+claim++);
            Give(duelLot+10*i);
            Save();
            Stop();
            Label(i+1);
        }
        Stop();
    }

    static void MoveStoryRewards(EMEVD s,Event settle)
    {
        // Retain the host's wave and travel logic. Remove only the contiguous
        // first-clear and permanent unlock sections of the old settlement.
        var c=settle.Instructions;
        int LotAt(int lotId)=>c.FindIndex(i=>i.Bank==2003 && i.ID==36 && Int(i.ArgData)==lotId);
        int first=LotAt(extra)-2;
        int physickAt=LotAt(PhysickLot(1))-1;
        int cleanup=c.FindIndex(i=>i.Bank==2003 && i.ID==69 && Int(i.ArgData,4)==seedEligible);
        Check(first>0 && Int(c[first].ArgData,4)==finalClear && Int(c[first+1].ArgData,4)==seedEligible &&
              physickAt>first && Int(c[physickAt].ArgData,4)==Access(2,false) && cleanup>physickAt,"Story settlement anchors");
        c.RemoveRange(physickAt,cleanup-physickAt);
        c.RemoveRange(first,3+2*stageCount);
        Check(!c.Any(i=>i.Bank==2003 && i.ID==36 && StoryLot(Int(i.ArgData))),"Shared story grant");
        Rebuild(s,FireEvent(null));
        FireEffect(null,true);
        New(s,personalSettlement,true,true);
        PersonalRewards(s,false);
    }

    static void PersonalRewards(EMEVD s,bool hard)
    {
        Rebuild(s,personalSettlement);
        LocalEvent();
        EndIf(wiped);
        EndIf(retired);
        // Import pre-patch progress once, before the next party departure.
        // There is no reliable record of which old consumables were spent.
        Goto(16,personalMigrated);
        foreach(var (t,d) in Battles())
            WhenSet(Access(t+1,d.AshTier>0),()=>Flag(PersonalClear(t,d.AshTier>0)));
        Flag(personalMigrated);
        Save();
        Label(16);
        for(int bit=0;bit<4;bit++) Goto(17,personalTicket+bit);
        Jump(18);
        Label(17);
        Goto(18,arrivalCancelled);
        Goto(18,retreat);
        Goto(18,death);
        IfFlag(waveReceipt);
        Wait(.5f);
        Goto(18,waveReceipt,0);
        Goto(18,personalWin,0);
        Goto(18,shadeReceipt);
        Goto(18,retreat);
        Goto(18,arrivalCancelled);
        EndIf(wiped);
        EndIf(retired);
        foreach(var (t,d) in Battles())
        {
            int n=RouteNumber(d);
            bool ash=d.AshTier>0;
            for(int bit=0;bit<4;bit++) Goto(n,personalTicket+bit,1-((n>>bit)&1));
            // Retrying the Herald is a Court victory without another 15 waves.
            if(t==0) Goto(19,retryRun);
            Goto(18,lastTier+t,0);
            Goto(18,lastWave+14,0);
            if(t==0) Label(19);
            else Goto(18,ashRun,ash?0:1);
            int clear=PersonalClear(t,ash);
            I(1003,1,B(3),B(1),B(0),clear);
            Give(extra);
            Give(FirstRuneLot(t));
            Flag(clear);
            if(hard)
            {
                int claim=t==0?pumpkinClaim:relics.Single(r=>r.Tier==t && r.Ash==ash).Claim;
                if(t==0)Goto(18,retryRun);
                I(1003,1,B(1),B(1),B(0),claim);
                Give(TrophyLot(t,ash));
            }
            Jump(18);
            Label(n);
        }
        Label(18);
        Reset(personalTicket,personalTicket+3);
        // A milestone belongs to the tier, independently of which guide was first.
        for(int t=0;t<=lastStage;t++)
        {
            int steps=t==1?3:2;
            I(1003,1,B(steps+2),B(1),B(0),milestoneBase+t);
            I(1003,1,B(1),B(1),B(0),PersonalClear(t,false));
            SkipOff(PersonalClear(t,true),steps);
            Give(memoryLot);
            if(t==1) Give(tearLot);
            Flag(milestoneBase+t);
        }
        // Native per-item receipts restore missing tears, including partial bundles.
        for(int t=1;t<=lastStage;t++)
            WhenSet(PersonalClear(t,false),()=>Give(PhysickLot(t)));
        Flag(personalReady);
        Save();
        Stop();
    }
}
