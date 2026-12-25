using SoulsFormats;
using System.Numerics;
using Event = SoulsFormats.EMEVD.Event;
partial class Program
{
    // Request and three bits of opponent index. Permanent receipts belong to the six item lots.
    static int runeDuel => FlagRegistry.Start("story.duel");
    static int duelWin => FlagRegistry.Start("story.duel.win");
    static int arcOpen => duelWin+1;
    static int runeClaims => FlagRegistry.Start("story.greatrunes");
    const int runeGuide=11100696, runeTalk=700001110, runeButton=button+11, runeText=msg+840;
    const int arcShop=shardShop-1, duelTier=2, duelLot=8989800;
    static Arena Lake => ashPath[duelTier];
    static int DuelActor(int i)=>Lake.Base+660+i;
    static int DuelEvent(int i)=>Lake.Base+2460+i;
    record Champion(string Ru,string En,string Map,int Actor,int Good,int Hp,int Scale);
    static readonly Champion[] champions=[
        new("Маргит, Ужасное Знамение","Margit, the Fell Omen","m10_00_00_00",10000850,0,2521,7030),
        new("Годрик Сторукий","Godrick the Grafted","m10_00_00_00",10000800,191,3354,7040),
        new("Реннала Полнолунная","Rennala, Queen of the Full Moon","m14_00_00_00",14000800,10080,3600,7070),
        new("Радан Бич Звёзд","Starscourge Radahn","m60_13_09_02",1052380800,192,3800,7100),
        new("Годфри, золотая тень","Godfrey, Golden Shade","m11_00_00_00",11000850,0,3900,7110),
        new("Морготт, король знамений","Morgott, the Omen King","m11_00_00_00",11000800,193,4100,7110),
        new("Рикард, богохульный владыка","Rykard, Lord of Blasphemy","m16_00_00_00",16000800,194,4300,7120),
        new("Мог, Повелитель Крови","Mohg, Lord of Blood","m12_05_00_00",12050800,195,4500,7180)
    ];
    static int[] DuelGates(int i)=>i==0?[Top(1)]:[Access(i+1,false),Access(i+1,true)];
    static byte[] DuelVisible(int i)
    {
        var bytes=new List<byte>();
        foreach(int gate in DuelGates(i))
        {
            if(bytes.Count>0) bytes.Add(0xA6);
            bytes.AddRange([0x4F,0x82,..BitConverter.GetBytes(gate),0x85,0x41,0x95]);
        }
        if(i>0) bytes.Add(0x98);
        bytes.Add(0xA1);
        return bytes.ToArray();
    }
    static void RuneDialogue(BND4 archive)
    {
        var src=BND4.Read(Get(talkPath)).Files.Single(f=>f.Name.Contains("600001110"));
        var e=ESD.Read(src.Bytes);
        e.Name="t"+runeTalk;
        var m=e.StateGroups[2147483644];
        var leave=m[15].EntryCommands.Last();
        var back=m[4].Conditions.Last();
        var first=m[4].Conditions.First();
        m[2].EntryCommands=[];
        m[2].Conditions[0].TargetState=3;
        m[4].Conditions=[];
        int[] states=[9,5,6,10,11,12,13,14];
        for(int i=0;i<champions.Length;i++)
        {
            int st=states[i];
            m[2].EntryCommands.Add(new ESD.CommandCall(5,19,DuelVisible(i),Number(i+1),Number(runeText+i+1),Number(-1)));
            if(i==0){first.TargetState=st;m[4].Conditions.Add(first);}
            else m[4].Conditions.Add(new ESD.Condition(st,[0xAF,B(0x41+i),0x95,0xA1]));
            m[st].EntryCommands=[TalkFlag(runeDuel),TalkFlag(pickArena+i),TalkFlag(yes)];
            m[st].Conditions=[new ESD.Condition(24,[0x41,0xA1])];
        }
        m[2].EntryCommands.Add(leave);
        m[4].Conditions.Add(back);
        e.StateGroups[2147483647][2].EntryCommands[0].Arguments[0]=Number(runeButton);
        string name=src.Name.Replace("600001110",runeTalk.ToString());
        Check(!archive.Files.Any(x=>x.Name==name),"Duel talk collision");
        archive.Files.Add(new BinderFile(src.Flags,archive.Files.Max(f=>f.ID)+1,name,e.Write()));
    }
    static void RuneText(FMG text,int id,bool ru)
    {
        if(id==32) text.Entries.Add(new(text,runeText,ru?"Хранитель Великих рун":"Keeper of Great Runes"));
        if(id is 18 or 33)
            for(int i=0;i<champions.Length;i++)
                text.Entries.Add(new(text,runeText+i+1,ru?champions[i].Ru:champions[i].En));
    }
    static void PositionRuneGuide(MSBE map,MSBE.Part.Enemy actor)
    {
        var other=map.Parts.Enemies.Single(x=>x.EntityID==stranger);
        actor.Position=other.Position;
        actor.Rotation=other.Rotation;
    }
    static void PlaceRuneGuide(MSBE map)
    {
        var actor=(MSBE.Part.Enemy)map.Parts.Enemies.Single(x=>x.EntityID==herald).DeepCopy();
        var kit=CopyRow("CharaInitParam",actor.CharaInitID,28994);
        foreach(var c in kit.Cells.Where(c=>c.Def.InternalName.StartsWith("equip_")&&c.Def.InternalName.Contains("wep_",StringComparison.OrdinalIgnoreCase)))
            Set(kit,c.Def.InternalName,-1);
        Set(kit,"equip_Helm",900000);
        Set(kit,"equip_Armer",900100);
        Set(kit,"equip_Gaunt",900200);
        Set(kit,"equip_Leg",900300);
        actor.EntityID=runeGuide;
        actor.InstanceID=9716;
        actor.Name="c0000_9716";
        actor.CharaInitID=kit.ID;
        actor.TalkID=runeTalk;
        PositionRuneGuide(map,actor);
        map.Parts.Enemies.Add(actor);
        Set(CopyRow("ActionButtonParam",button,runeButton),"textId",runeText);
        var shop=CopyRow("ShopLineupParam",100000,arcShop);
        Set(shop,"equipId",190);
        Set(shop,"equipType",3);
        Set(shop,"value",4000);
        Set(shop,"sellQuantity",-1);
        Set(shop,"eventFlag_forStock",0);
        Set(shop,"eventFlag_forRelease",arcOpen);
        Set(shop,"setNum",1);
        Set(shop,"costType",0);
    }
    static void RuneEntry()
    {
        Reset(runeDuel,runeDuel+3);
        Flag(duelWin,0);
        Enable(runeGuide,0);
        I(2004,29,runeGuide,B(1));
        Goto(17,Top(1),0);
        Goto(17,darkPath);
        Enable(runeGuide,1);
        I(2004,29,runeGuide,B(0));
        I(2004,15,runeGuide,B(1));
        Label(17);
    }
    static void ArcUnlock(EMEVD s)
    {
        New(s,11102624,true,true);
        LocalEvent();
        EndIf(arcOpen);
        foreach(var boss in champions.Where(b=>b.Good!=0))
            I(3,16,(sbyte)-1,B(3),boss.Good,B(1));
        I(0,0,(sbyte)0,B(1),(sbyte)-1);
        Flag(arcOpen);
        Save();
    }
    static void DuelRoute()
    {
        WhenSet(runeDuel,()=>{
            Goto(8,darkPath);
            Goto(8,Top(1),0);
            for(int i=0;i<champions.Length;i++)
                WhenSet(pickArena+i,()=>{
                    foreach(int gate in DuelGates(i)) Goto(8,gate,0);
                    for(int bit=0;bit<3;bit++) Flag(runeDuel+1+bit,(i>>bit)&1);
                    Flag(runeDuel);
                    Flag(singleArena);
                    Flag(ashRun);
                    Goto(duelTier,runeDuel);
                });
            Goto(8,runeDuel);
        });
    }
    static void PlaceChampions(MSBE map)
    {
        var anchor=map.Parts.Enemies.Single(x=>x.EntityID==Lake.Anchor);
        int claim=0;
        for(int i=0;i<champions.Length;i++)
        {
            var b=champions[i];
            var src=Map(b.Map);
            var template=src.Parts.Enemies.Single(x=>x.EntityID==b.Actor);
            if(!map.Models.Enemies.Any(x=>x.Name==template.ModelName))
                map.Models.Enemies.Add((MSBE.Model.Enemy)src.Models.Enemies.Single(x=>x.Name==template.ModelName).DeepCopy());
            var actor=(MSBE.Part.Enemy)template.DeepCopy();
            Check(!map.Parts.GetEntries().Any(x=>x.EntityID==DuelActor(i)) &&
                !map.Regions.GetEntries().Any(x=>x.EntityID==DuelActor(i)),"Duel actor collision");
            actor.EntityID=(uint)DuelActor(i);
            actor.InstanceID=9800+i;
            actor.Name=actor.ModelName+"_"+actor.InstanceID;
            actor.Position=Lake.Center+Vector3.Normalize(Lake.Center-Lake.Start)*(i==6?16f:6f);
            actor.Rotation=Turn(Lake.Start-actor.Position);
            actor.CollisionPartName=anchor.CollisionPartName;
            actor.MapStudioLayer=anchor.MapStudioLayer;
            actor.WalkRouteName=null;
            actor.PlatoonID=0;
            actor.TalkID=0;
            actor.ChrActivateCondParamID=0;
            actor.BackupEventAnimID=-1;
            actor.GameEditionDisable=0;
            Array.Clear(actor.EntityGroupIDs);
            actor.EntityGroupIDs[0]=(uint)SpiritTargets(Lake);
            Array.Clear(actor.SpEffectSetParamID);
            var row=CopyRow("NpcParam",template.NPCParamID,88009200+i);
            Set(row,"hp",b.Hp);
            Set(row,"spEffectID3",b.Scale);
            Set(row,"teamType",6);
            Set(row,"disableRespawn",0);
            Set(row,"disableInitializeDead",0);
            Set(row,"itemLotId_enemy",-1);
            Set(row,"itemLotId_map",-1);
            Set(row,"getSoul",0);
            Set(row,"estusFlaskRecoveryParamId",-1);
            actor.NPCParamID=row.ID;
            map.Parts.Enemies.Add(actor);
            if(b.Good==0)continue;
            int id=duelLot+10*i;
            Lot(id,b.Good);
            Set(Tab("ItemLotParam_map").Rows.Single(r=>r.ID==id),"getItemFlagId",runeClaims+claim++);
        }
    }
    static void AttachDuels(EMEVD s)
    {
        Prefix(s.Events.Single(x=>x.ID==50),()=>{
            for(int i=0;i<champions.Length;i++){
                int id=DuelActor(i);
                Enable(id,0);
                Brain(id,0);
                I(2004,29,id,B(1));
            }
        });
        var fight=s.Events.Single(x=>x.ID==Lake.Base+ArenaOffset.Battle);
        Prefix(fight,()=>WhenSet(runeDuel,()=>{
            for(int i=0;i<champions.Length;i++) Init(DuelEvent(i));
            Stop();
        }));
        for(int i=0;i<champions.Length;i++) New(s,DuelEvent(i),false);
    }
    static void DuelFights(EMEVD s,bool online,bool hard)
    {
        for(int i=0;i<champions.Length;i++)
        {
            Rebuild(s,DuelEvent(i));
            EndIf(runeDuel,0);
            for(int bit=0;bit<3;bit++) EndIf(runeDuel+1+bit,1-((i>>bit)&1));
            if(hard){EndIf(retired);EndIf(wiped);EndIf(retreat);}
            EndIf(death);
            EndIf(active+duelTier,0);
            Goto(1,duelWin);
            int id=DuelActor(i);
            if(online){
                IfFlag(partyReady);
                I(2004,70,id,B(0));
                I(1003,5,B(1),(sbyte)1);
                I(2004,28,id,8192);
                I(2004,73,id,B(0));
            }
            I(2004,63,id,600f);
            I(2004,34,id,B(1),(sbyte)0);
            I(2004,29,id,B(0));
            Enable(id,1);
            I(2004,15,id,B(0));
            I(2004,2,id,B(6));
            Wait(1.5f);
            I(2003,11,(sbyte)1,id,(short)0,runeText+i+1);
            Brain(id,1);
            I(2004,11,id,10000);
            I(2004,20,id);
            Wait(0.6f);
            if(online)ToGuest(0);
            I(4,0,(sbyte)0,id,B(1),(sbyte)0,1f);
            if(!online) Alive();
            EndIf(death);
            if(hard){EndIf(retreat);EndIf(wiped);EndIf(retired);}
            if(champions[i].Good!=0)
                I(2003,online?36:4,duelLot+10*i);
            if(online){Net(duelWin);Label(0);IfFlag(duelWin);}
            else Flag(duelWin);
            Label(1);
            I(2003,11,(sbyte)0,id,(short)0,runeText+i+1);
            if(online){Net(attempt,0);Net(active+duelTier,0);}
            else {Flag(attempt,0);Flag(active+duelTier,0);}
            Save();
            Wait(3f);
            Home();
            Stop();
        }
    }
}
