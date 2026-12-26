using SoulsFormats;
using System.Numerics;
partial class Program
{
    const int twisted=11100981, hallKit=28995, hallStats=88009003, hallBlade=9100000;
    const int purple=898360, hallTint=931, soulPayout=898361, darkSoul=8988, soulLot=8989800;
    const int twistedName=msg+880, twistedLine=msg+881;
    const int hallFight=11102660, hallCall=11102661, hallLoot=11102662, hallStart=11102663;
    const int hallReady=11102664, hallActive=11102665, hallShadows=11102666, hallDead=11102667;
    const int hallSign=11101620, hallFree=11102668, hallLoss=11102669;
    static int hallWon=>FlagRegistry.Start("story.hall");
    static int soulReceived=>hallWon+1;

    static void HallStats()
    {
        // Preserve the player weapon and its dark-path hit observer.
        var blade=CopyRow("EquipParamWeapon",doomedKatana,hallBlade);
        var rivers=Tab("EquipParamWeapon").Rows.Single(r=>r.ID==riversOfBlood);
        foreach(var field in new[]{"swordArtsParamId","behaviorVariationId","spEffectBehaviorId0","spEffectBehaviorId2"})
            blade[field].Value=rivers[field].Value;
        for(int i=0;i<=10;i++) Set(blade,i==0?"originEquipWep":"originEquipWep"+i,hallBlade);

        var tint=CopyRow("PhantomParam",60,hallTint);
        void Color(string name,int r,int g,int b)
        {
            Set(tint,name+"ColorR",r); Set(tint,name+"ColorG",g); Set(tint,name+"ColorB",b);
        }
        Color("edge",134,44,221);
        Color("front",50,9,86);
        Color("diffMul",92,42,137);
        Color("specMul",164,93,225);
        Color("light",90,22,159);
        tint["edgeColorA"].Value=.14f;
        tint["frontColorA"].Value=.10f;
        var effect=CopyRow("SpEffectParam",18698,purple);
        var vfx=CopyRow("SpEffectVfxParam",Convert.ToInt32(effect["vfxId"].Value),purple);
        Set(vfx,"phantomParamOverwriteId",hallTint);
        Set(effect,"vfxId",purple);
        for(int n=0;n<2;n++)
        {
            bool boss=n==0;
            var kit=CopyRow("CharaInitParam",spiritKit,hallKit+n);
            Set(kit,"equip_Wep_Right",boss?hallBlade+5:1010006);
            Set(kit,"soulLv",80);
            Set(kit,"baseVit",boss?60:30);
            Set(kit,"baseWil",35);
            Set(kit,"baseEnd",40);
            Set(kit,"baseStr",22);
            Set(kit,"baseDex",boss?60:32);
            Set(kit,"baseMag",25);
            Set(kit,"baseFai",22);
            Set(kit,"baseLuc",boss?45:25);
            var npc=CopyRow("NpcParam",spiritStats,hallStats+n);
            Set(npc,"hp",boss?6000:800);
            Set(npc,"nameId",boss?twistedName:-1);
            Set(npc,"getSoul",0);
            Set(npc,"spEffectID4",purple);
        }
        var soul=CopyRow("EquipParamGoods",shadowShard,darkSoul);
        Set(soul,"iconId",Convert.ToInt32(Tab("EquipParamGoods").Rows.Single(x=>x.ID==2912)["iconId"].Value));
        Set(soul,"refId_default",-1);
        Lot(soulLot,darkSoul);
        Set(CopyRow("SpEffectParam",3269,soulPayout),"soul",100000);
    }

    static void HallText(int id,bool ru,Action<int,string> add)
    {
        if(id==18)add(twistedName,Text("twistedHerald",ru));
        if(id==34)add(twistedLine,Text("twistedCry",ru));
        if(id is 10 or 20 or 24)add(darkSoul,Text(id==10?"darkSoul":id==20?"darkSoulInfo":"darkSoulLore",ru));
    }

    static void HallActors(MSBE map,int brain)
    {
        // Use the native invader's floor collision and arrival point.
        var anchor=map.Parts.Enemies.Single(x=>x.EntityID==11100785);
        var pos=map.Regions.GetEntries().Single(x=>x.EntityID==11102385).Position;
        var center=map.Regions.GetEntries().Single(x=>x.EntityID==11102386).Position;
        var dir=Vector3.Normalize(new Vector3(center.X-pos.X,0,center.Z-pos.Z));
        var side=new Vector3(-dir.Z,0,dir.X);
        for(int i=0;i<3;i++)
        {
            var npc=(MSBE.Part.Enemy)anchor.DeepCopy();
            npc.EntityID=(uint)(twisted+i);
            npc.InstanceID=9740+i;
            npc.Name="c0000_"+npc.InstanceID;
            Check(!map.Parts.GetEntries().Any(p=>p.EntityID==npc.EntityID||p.Name==npc.Name),"Hall actor collision");
            npc.Position=pos+dir*(i==0?1.5f:12f)+side*(i==0?0:i==1?3:-3);
            npc.Rotation=Turn(dir);
            npc.NPCParamID=hallStats+Math.Min(i,1);
            npc.CharaInitID=hallKit+Math.Min(i,1);
            npc.ThinkParamID=brain;
            npc.TalkID=0;
            Array.Clear(npc.EntityGroupIDs);
            Array.Clear(npc.SpEffectSetParamID);
            map.Parts.Enemies.Add(npc);
        }
    }

    static void HallHide(int id)
    {
        Brain(id,0);
        Enable(id,0);
        I(2004,29,id,B(1));
    }
    static void HallShow(int id)
    {
        I(2004,70,id,B(0));
        I(1003,5,B(1),(sbyte)1);
        I(2004,28,id,8192);
        I(2004,73,id,B(0));
        I(2004,63,id,600f);
        I(2004,34,id,B(1),(sbyte)0);
        I(2004,29,id,B(0));
        Enable(id,1);
        I(2004,2,id,B(6));
    }
    static void HallAttack(int id)
    {
        I(2004,15,id,B(0));
        Brain(id,1);
        I(2004,11,id,10000);
        I(2004,20,id);
    }
    static void HallEvents(EMEVD s)
    {
        var ctor=s.Events.Single(x=>x.ID==0);
        // Replace the native invasion exit with a voluntary return, without its invasion flags.
        ctor.Instructions.RemoveAll(i=>i.Bank==2000 && i.ID==0 && Int(i.ArgData,4)==11102620);
        Prefix(s.Events.Single(x=>x.ID==50),()=>{
            for(int i=0;i<3;i++){HallHide(twisted+i);HallHide(inquisitor+i);}
        });
        New(s,hallFight,restartOnRest:true);
        LocalEvent();
        for(int i=0;i<3;i++){HallHide(twisted+i);HallHide(inquisitor+i);}
        I(2005,3,hallSign,B(0));
        ToGuest(0);
        foreach(int f in new[]{hallReady,hallActive,hallShadows,hallDead,hallFree,churchFight}) Net(f,0);
        Goto(3,darkPath);
        Goto(1,hallWon);
        Jump(4);
        Label(3);
        Goto(1,inquisitionWon);
        Net(churchFight);
        Label(4);
        Net(hallReady);
        Label(0);
        IfFlag(hallReady);
        Goto(5,churchFight);
        HallShow(twisted);
        I(2004,15,twisted,B(1));
        IfFlag(hallActive);
        Msg(twistedLine);
        Wait(5f);
        I(2003,11,(sbyte)1,twisted,(short)0,twistedName);
        HallAttack(twisted);
        ToGuest(2);
        I(4,0,(sbyte)0,twisted,B(1),(sbyte)0,1f);
        Net(hallDead);
        Label(2);
        IfFlag(hallDead);
        I(2003,11,(sbyte)0,twisted,(short)0,twistedName);
        HallHide(twisted+1);
        HallHide(twisted+2);
        Stop();
        Label(5);
        InquisitionFight();
        Label(1);
        Net(hallFree);
        Stop();

        New(s,hallStart,restartOnRest:true);
        LocalEvent();
        IfFlag(hallReady);
        I(3,2,(sbyte)0,B(1),10000,lowerHall,1);
        EndIf(hallDead);
        I(2004,21,10000,9621);
        EndIf(hallActive);
        Net(hallActive);

        New(s,hallCall,restartOnRest:true);
        LocalEvent();
        IfFlag(hallActive);
        EndIf(churchFight);
        ToGuest(0);
        I(4,2,(sbyte)0,twisted,(sbyte)3,.5f,(sbyte)0,1f);
        I(4,2,(sbyte)1,twisted,(sbyte)5,0f,(sbyte)0,1f);
        I(1000,2,B(0),B(1),(sbyte)1);
        EndIf(hallDead);
        Net(hallShadows);
        Label(0);
        IfFlag(hallShadows);
        EndIf(hallDead);
        for(int i=1;i<=2;i++)
        {
            HallShow(twisted+i);
            HallAttack(twisted+i);
        }

        New(s,hallLoot,restartOnRest:true);
        LocalEvent();
        IfFlag(hallActive);
        IfFlag(hallDead);
        Goto(1,churchFight);
        EndIf(hallWon);
        EndIf(darkPath);
        Goto(0,soulReceived);
        Give(soulLot);
        I(2004,8,10000,soulPayout);
        Flag(soulReceived);
        Label(0);
        Flag(hallWon);
        Save();
        Stop();
        Label(1);
        EndIf(darkPath,0);
        Flag(inquisitionWon);
        Save();
        Stop();

        New(s,returnFromHall,restartOnRest:true);
        LocalEvent();
        IfFlag(hallFree,1,-1);
        IfFlag(hallDead,1,-1);
        I(0,0,(sbyte)0,B(1),(sbyte)-1);
        I(2005,3,hallSign,B(1));
        I(2006,4,hallSign,190,1300);
        Label(0);
        I(3,24,(sbyte)0,9290,hallSign);
        I(2004,42,10000,B(1),tableSpawn,-1,graceActor);
        Wait(1f);
        Jump(0);
    }

    // Use the existing hardcore respawn decision. A local death is not a party wipe.
    static void HardHall(EMEVD s)
    {
        New(s,hallLoss,restartOnRest:true);
        LocalEvent();
        EndIf(retired);
        EndIf(wiped);
        IfFlag(hubReady);
        IfFlag(hallActive);
        EndIf(hallDead);
        EndIf(attempt);
        ToGuest(0);
        for(int n=1;n<=3;n++)
        {
            Flag(initialGuests+n,0);
            I(1003,9,B(1),B(3),B(n));
            Flag(initialGuests+n);
        }
        Label(0);
        I(4,0,(sbyte)0,10000,B(1),(sbyte)0,1f);
        EndIf(hallDead);
        EndIf(attempt);
        I(3,2,(sbyte)1,B(1),10000,lowerHall,1);
        I(1000,2,B(0),B(0),(sbyte)1);
        RecordFall();
        Flag(participant);
        HostOnly();
        Flag(attempt);
        Net(lastStand);
        Save();
        IfFlag(hallDead);
        Flag(attempt,0);
        Net(lastStand,0);
        Save();
    }
}
