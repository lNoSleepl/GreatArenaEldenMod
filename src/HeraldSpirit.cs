using SoulsFormats;
partial class Program
{
    const int spiritActor=1035500696, spiritKit=28993, spiritStats=88009002;
    const int riversOfBlood=9040000, spiritName=msg+96, victoryText=msg+97;
    static int spiritRun=>FlagRegistry.Start("story.herald.spirit");
    static int victoryHeard=>spiritRun+1;
    static int SpiritEvent(Arena d)=>d.Base+2493;

    static void StrangerVictory(ESD talk)
    {
        var m=talk.StateGroups[2147483644];
        byte[] Is(int flag,int value=1)=>[0x4F,0x82,..BitConverter.GetBytes(flag),0x85,B(0x40+value),0x95,0xA1];
        m[8].Conditions.Insert(0,new ESD.Condition(34,Is(heraldSlain)));
        m.Add(34,new ESD.State{Conditions=[new ESD.Condition(1,Is(victoryHeard)),new ESD.Condition(35,[0x41,0xA1])]});
        m.Add(35,new ESD.State{
            EntryCommands=[new ESD.CommandCall(1,17,Number(7),Number(victoryText),Number(1),Number(0),Number(1))],
            Conditions=[new ESD.Condition(36,Convert.FromHexString(dialogClosed))]});
        m.Add(36,new ESD.State{EntryCommands=[TalkFlag(victoryHeard),TalkFlag(strangerMet)],
            Conditions=[new ESD.Condition(1,[0x41,0xA1])]});
        // Both alternatives use the existing first choice and court warp.
        var choices=m[2].EntryCommands;
        choices[0]=new ESD.CommandCall(5,19,Is(heraldSlain,0),Number(1),Number(msg+30),Number(-1));
        choices.Insert(1,new ESD.CommandCall(5,19,Is(heraldSlain),Number(1),Number(spiritName),Number(-1)));
    }

    static void SelectSpirit()
    {
        Flag(spiritRun,0);
        SkipOff(pickArena,2);
        SkipOff(heraldSlain,1);
        Flag(spiritRun);
    }

    static void PlaceHeraldSpirit(MSBE map)
    {
        var actor=(MSBE.Part.Enemy)map.Parts.Enemies.Single(x=>x.EntityID==heraldEnemy).DeepCopy();
        actor.EntityID=spiritActor;
        actor.InstanceID=9714;
        actor.Name="c0000_9714";
        actor.CharaInitID=spiritKit;
        actor.NPCParamID=spiritStats;
        Check(!map.Parts.GetEntries().Any(x=>x.EntityID==spiritActor || x.Name==actor.Name),"Spirit collision");
        map.Parts.Enemies.Add(actor);
        var kit=CopyRow("CharaInitParam",heraldKit,spiritKit);
        Set(kit,"equip_Wep_Right",riversOfBlood);
        Set(kit,"baseLuc",20);
        var stats=CopyRow("NpcParam",heraldStats,spiritStats);
        Set(stats,"hp",checked(2*Convert.ToInt32(stats["hp"].Value)));
    }

    static void AttachSpirit(EMEVD s,Arena d)
    {
        Prefix(s.Events.Single(e=>e.ID==0),()=>{
            Enable(spiritActor,0);
            Brain(spiritActor,0);
            I(2004,29,spiritActor,B(1));
        });
        var fight=s.Events.Single(e=>e.ID==d.Base+ArenaOffset.Battle);
        var code=fight.Instructions;
        int at=code.FindIndex(i=>i.Bank==1003 && i.ID==101 && Int(i.ArgData,4)==retryRun);
        Check(at>=0 && fight.Parameters.Count==0,"Missing court entry");
        ev=new EMEVD.Event(0);
        SkipOff(spiritRun,2);
        Init(SpiritEvent(d));
        Stop();
        code.InsertRange(at,ev.Instructions);
        New(s,SpiritEvent(d),false);
        SpiritFight(s,d,false,false);
    }

    static void SpiritFight(EMEVD s,Arena d,bool online,bool hard)
    {
        Rebuild(s,SpiritEvent(d));
        if(hard){EndIf(retired);EndIf(wiped);EndIf(retreat);}
        EndIf(death);
        EndIf(trialWon);
        if(online)
        {
            I(2004,70,spiritActor,B(0));
            I(1003,5,B(1),(sbyte)1);
            I(2004,28,spiritActor,8192);
            I(2004,73,spiritActor,B(0));
        }
        I(2004,63,spiritActor,600f);
        I(2004,34,spiritActor,B(1),(sbyte)0);
        I(2004,29,spiritActor,B(0));
        Enable(spiritActor,1);
        I(2004,15,spiritActor,B(0));
        I(2004,2,spiritActor,B(6));
        Wait(0.8f);
        I(2004,8,spiritActor,18698); // Red tint only, HP is already doubled.
        I(2003,11,(sbyte)1,spiritActor,(short)0,spiritName);
        Brain(spiritActor,1);
        I(2004,11,spiritActor,10000);
        I(2004,20,spiritActor);
        Wait(0.6f);
        if(online) ToGuest(0);
        I(4,0,(sbyte)0,spiritActor,B(1),(sbyte)0,1f);
        if(online){Net(trialWon);Label(0);IfFlag(trialWon);}
        else {Alive();Flag(trialWon);}
        EndIf(death);
        if(hard) EndIf(retreat);
        I(2003,11,(sbyte)0,spiritActor,(short)0,spiritName);
        // Online rewards are recorded by the local Court observer.
        if(!online)
        {
            SkipOff(heraldSlain,1);
            Flag(spiritDefeated);
        }
        if(online){Net(active,0);Net(finalClear);}
        else {Flag(active,0);Flag(finalClear);}
        Save();
        Wait(2f);
        Home();
        Stop();
    }
}
