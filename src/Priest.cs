using SoulsFormats;
using System.Numerics;
partial class Program
{
    const int priest=11100695, priestKit=28997, priestTalk=701001110, priestButton=button+12;
    const int priestText=msg+900, bearerText=msg+920, priestEvent=11102670;
    static int handover=>FlagRegistry.Start("story.priest");
    static int accepted=>handover+1;
    static int briefed=>handover+2;
    static int prayer=>handover+3;
    static int shadeRequest=>handover+5;
    static int shadeRun=>handover+6;
    static int hasSoul=>handover+7;
    static int BearerClaim(int i)=>FlagRegistry.Start(i<7?"story.bearers.memory":"story.bearers.ash")+i%7;
    static readonly Content.Message[] priestLines=Content.Read<Content.Message[]>("Content/Story/Priest");
    static void PriestText(int id,bool ru,Action<int,string> add)
    {
        for(int i=0;i<priestLines.Length;i++)
            if(id==(i==0?32:33))add(priestText+i,ru?priestLines[i].Ru:priestLines[i].En);
        if(id==11)add(purifiedBlade,ru?"Клинок Очищенных Душ":"Blade of Purified Souls");
        if(id==21)add(purifiedBlade,ru?"Двуручный меч, отмеченный даром Аэлиора.":"A greatsword blessed by Aelior.");
        if(id==25)add(purifiedBlade,ru
            ?"Меч, созданный из энергии разрушаемых тёмных душ и скованный светлым даром бога Аэлиора."
            :"A sword formed from the energy of dark souls as they were destroyed, forged by the radiant gift of the god Aelior.");
        if(id is 18 or 33 or 34)
            for(int i=0;i<bearers.Length;i++)
                add(bearerText+i,ru?"Носитель тёмной души — "+bearers[i].Ru:"Bearer of a Dark Soul — "+bearers[i].En);
    }

    static void PlacePriest(MSBE a)
    {
        var fia=a.Parts.Enemies.Single(x=>x.EntityID==11100740);
        var actor=(MSBE.Part.Enemy)a.Parts.Enemies.Single(x=>x.EntityID==herald).DeepCopy();
        actor.Name="c0000_9744";
        actor.InstanceID=9744;
        actor.EntityID=priest;
        actor.CharaInitID=priestKit;
        actor.TalkID=priestTalk;
        actor.CollisionPartName=fia.CollisionPartName;
        actor.Position=new Vector3(-285.45f,-21.61f,-321.94f);
        actor.Rotation=Turn(a.Parts.Assets.Single(x=>x.EntityID==11101740).Position-actor.Position);
        Check(!a.Parts.GetEntries().Any(x=>x.EntityID==priest || x.Name==actor.Name),"Priest placement");
        a.Parts.Enemies.Add(actor);
    }
    static void PriestOutfit()
    {
        var kit=CopyRow("CharaInitParam",23221,priestKit);
        foreach(var c in kit.Cells.Where(c=>c.Def.InternalName.StartsWith("equip_") && c.Def.InternalName.Contains("wep_",StringComparison.OrdinalIgnoreCase)))
            Set(kit,c.Def.InternalName,-1);
        Set(kit,"equip_Helm",740000);
        Set(kit,"equip_Armer",900100);
        Set(kit,"equip_Gaunt",900200);
        Set(kit,"equip_Leg",900300);
        Set(CopyRow("ActionButtonParam",button,priestButton),"textId",priestText);
    }

    static void PriestDialogue(BND4 archive)
    {
        var source=archive.Files.Single(x=>x.Name.EndsWith("t600001110.esd"));
        var e=ESD.Read(source.Bytes);
        e.Name="t"+priestTalk;
        var m=e.StateGroups[2147483644];
        static byte[] On(int flag)=>[0x4F,0x82,..BitConverter.GetBytes(flag),0x85,0x41,0x95,0xA1];
        static ESD.Condition Go(int state)=>new(state,[0x41,0xA1]);
        static ESD.Condition Is(int flag,int state)=>new(state,On(flag));
        static ESD.Condition Pick(int value,int next)=>new(next,value==1?
            Convert.FromHexString("5784A74195A1"):[0xAF,B(0x40+value),0x95,0xA1]);
        void Say(int state,int line,int next)
        {
            m.Add(state,new ESD.State {
                EntryCommands=[new ESD.CommandCall(1,17,Number(7),Number(priestText+line),Number(1),Number(0),Number(1))],
                Conditions=[new ESD.Condition(next,Convert.FromHexString(dialogClosed))]
            });
        }
        m[8].Conditions=[Is(briefed,48),Is(accepted,40),Is(hasSoul,41),Is(prayer,32),Is(prayer+1,34),Go(30)];
        for(int i=0;i<3;i++)
        {
            Say(30+i*2,i+1,31+i*2);
            m.Add(31+i*2,new ESD.State{EntryCommands=[TalkFlag(prayer,i==0?1:0),TalkFlag(prayer+1,i==1?1:0)],Conditions=[Go(24)]});
        }
        Say(40,7,42);
        m.Add(42,new ESD.State{EntryCommands=[TalkFlag(briefed)],Conditions=[Go(48)]});
        Say(41,4,43);
        m.Add(43,new ESD.State{EntryCommands=m[1].EntryCommands,Conditions=[Go(44)]});
        m.Add(44,new ESD.State{EntryCommands=[
            new ESD.CommandCall(1,19,Number(1),Number(priestText+5),Number(-1)),
            new ESD.CommandCall(1,19,Number(2),Number(priestText+6),Number(-1))],Conditions=[Go(45)]});
        m.Add(45,new ESD.State{EntryCommands=m[3].EntryCommands,Conditions=[new ESD.Condition(46,m[3].Conditions[0].Evaluator)]});
        m.Add(46,new ESD.State{Conditions=[Pick(1,47),Go(24)]});
        m.Add(47,new ESD.State{EntryCommands=[TalkFlag(handover)],Conditions=[Go(50)]});
        m.Add(48,new ESD.State());
        Say(49,8,24);
        Say(50,9,24);

        var leave=m[15].EntryCommands.Last();
        m[2].EntryCommands=[];
        m[2].Conditions=[Go(3)];
        m[4].Conditions=[];
        for(int i=0;i<bearers.Length;i++)
        {
            int t=i%7+1;
            bool ash=i>=7;
            m[48].Conditions.Add(Is(Access(t+1,ash),1));
            m[2].EntryCommands.Add(new ESD.CommandCall(5,19,On(Access(t+1,ash)),Number(i+1),Number(bearerText+i),Number(-1)));
            m[4].Conditions.Add(Pick(i+1,60+i));
            m.Add(60+i,new ESD.State{EntryCommands=[TalkFlag(ashRequest,ash?1:0),TalkFlag(pickArena+t),TalkFlag(shadeRequest),TalkFlag(yes)],Conditions=[Go(24)]});
        }
        m[48].Conditions.Add(Is(hasSoul,1));
        m[48].Conditions.Add(Go(49));
        m[2].EntryCommands.Add(new ESD.CommandCall(5,19,On(hasSoul),Number(15),Number(priestText+10),Number(-1)));
        m[4].Conditions.Add(Pick(15,47));
        m[2].EntryCommands.Add(leave);
        m[4].Conditions.Add(Go(24));
        e.StateGroups[2147483647][2].EntryCommands[0].Arguments[0]=Number(priestButton);
        archive.Files.Add(new BinderFile(source.Flags,archive.Files.Max(f=>f.ID)+1,source.Name.Replace("600001110",priestTalk.ToString()),e.Write()));
    }

    static void PriestHub(EMEVD s)
    {
        PriestTransfer(s);
        PriestRoute(s);
    }

    static void PriestTransfer(EMEVD s)
    {
        if(s.Events.Any(e=>e.ID==priestEvent))Rebuild(s,priestEvent);
        else New(s,priestEvent,restartOnRest:true);
        LocalEvent();
        Enable(priest,1);
        I(2004,29,priest,B(0));
        I(2004,15,priest,B(1));
        Flag(hasSoul,0);
        Flag(shadeRequest,0);
        EndIf(purifiedReceived);
        EndIf(darkPath);
        Goto(3,forgePending);
        Goto(0,handover);
        I(3,16,(sbyte)0,B(3),darkSoul,B(1));
        Flag(hasSoul);
        IfFlag(handover);
        Label(0);
        Flag(hasSoul,0);
        Goto(1,accepted);
        // The first gift opens the quest. Later gifts consume the entire offered stack.
        I(3,16,(sbyte)0,B(3),darkSoul,B(1));
        I(2003,24,B(3),darkSoul,1);
        Flag(accepted);
        Flag(handover,0);
        Save();
        Stop(1);
        Label(1);
        I(3,16,(sbyte)1,B(3),darkSoul,B(1));
        I(1000,101,B(2),B(0),(sbyte)1);
        I(2003,24,B(3),darkSoul,1);
        Wait(.1f);
        Stop(1);
        Label(2);
        Flag(handover,0);
        for(int i=0;i<bearers.Length;i++) Goto(4,BearerClaim(i),0);
        Flag(forgePending);
        Save();
        Label(3);
        Give(purifiedLot);
        IfFlag(purifiedReceived);
        Flag(forgePending,0);
        Save();
        Stop();
        Label(4);
        Save();
        Stop(1);
    }

    static void PriestRoute(EMEVD s)
    {
        var launch=s.Events.Single(x=>x.ID==launchArena).Instructions;
        int at=launch.FindIndex(x=>x.Bank==2003 && x.ID==69 && Int(x.ArgData,4)==singleArena);
        Check(at>=0,"Priest departure anchor");
        ev=new EMEVD.Event(0);
        Net(shadeRun,0);
        WhenSet(shadeRequest,()=>{
            Flag(shadeRequest,0);
            Goto(8,accepted,0);
            Goto(8,briefed,0);
            Goto(8,runeDuel);
            Goto(8,pickArena);
            for(int t=1;t<=lastStage;t++)
                WhenSet(pickArena+t,()=>{
                    SkipOff(ashRequest,1);
                    Goto(8,Access(t+1,true),0);
                    I(1003,1,B(1),B(1),B(0),ashRequest);
                    Goto(8,Access(t+1,false),0);
                    Net(shadeRun);
                });
        });
        launch.InsertRange(at,ev.Instructions);
    }
}
