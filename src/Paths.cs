using SoulsFormats;
using System.Numerics;
partial class Program
{
    // The two paths share reward tiers, never their travel unlocks.
    const int ashRequest=11100645, ashRun=11100646, forkSaved=11100647, leaveCourt=11100648, courtReturn=11100649;
    const int guide=11100608, courtHerald=1035500698, fieldTalk=688006000;
    const string fieldArchive="script/talk/m60_00_00_00.talkesdbnd.dcx";
    static int Access(int tier,bool ash) => tier<=1 ? Top(tier) : (ash ? 11100660 : 11100650)+tier;
    static int Tier(Arena d)=>d.AshTier>0 ? d.AshTier : Array.IndexOf(stages,d);
    static int WaveKey(Arena d,int w)=>msg+(d.AshTier>0?500:100)+Tier(d)*20+w;
    static IEnumerable<(int t,Arena d)> Battles() =>
        stages.Concat(ashPath.Skip(1)).Select(d=>(Tier(d),d));

    // Offset generated IDs by 300 to avoid vanilla EMEVD 12022440 and occupied
    // spawn regions in the new maps. The anchor IDs below are unmodified.
    static readonly Arena[] ashPath = [
        null,
        new("m45_02_00_00",45020300,"Колизей Замогилья","Limgrave Colosseum",45020100,
            new(0,.36f,0),new(0,.36f,10),7020,
            W("4100+4161 4101+4100 4377+4161 4100+4377 4090 4161+4101 4377+3450 4100+4100+4161 3450+4101 4120 4101+3450 4377+4100+4100 3450+4161+4161 4101+3450+4377 4130"),1),
        new("m14_00_00_00",14000300,"Озеро полной луны","Full Moon Lake",14000800,
            new(49,-838.45f,-25),new(61,-838.45f,-25),7040,
            W("4372+2275 4312+m 3850+4372 3702+2275 2274 4312+3850+4372 3702+4312 3860+4372 3850+3702 3704 4352+4372 3702+3850+4312 4352+m+2275 4352+3702+4372 4601"),2),
        new("m12_02_00_00",12020300,"Мост Ложной Слезы","Mimic Tear Crossing",12020860,
            new(1003,-617.28f,1143),new(1013,-617.28f,1138),7060,
            W("7000+7000b+7000c 3300+7000 7000c+3300b 7000b+7000+3300 3300c 3300b+7000c 7000+3300+7000b 3300+3300b 7000c+3300b+7000c 4290 3300b+3300+7000 3300+7000c+7000b 2010+7000c 3300b+2010+7000 4690"),3),
        new("m12_09_00_00",12090300,"Чертог царственного предка","Regal Ancestor Hall",12090800,
            new(1184,-1538.08f,1900),new(1184,-1538.08f,1911),7090,
            W("w+3360+w 4101+3450 3360+3370+w 4200+3360+4101 3180 3370+4101+w 3360+3360+3450 3170+w+w 3360+3370+4200 4560 3170+3360+4101 3370+3450+3360 3170+3170+w 3370+3360+3170 4630"),4),
        new("m45_01_00_00",45010300,"Колизей Звёздных пустошей","Caelid Colosseum",45010100,
            new(0,.51f,0),new(0,.51f,10),7120,
            W("4040+4374+4381 4314+3950 4374+3900+4381 3950+4040+4314 4354 3900+3950+4374 4314+3901+4381 3900+3901 3950+3950+4381 3910 3901+3900+4040 3560+3950 3901+4314+4374 3560+3900+4381 4910"),5),
        new("m12_01_00_00",12010300,"Трон Нокстеллы","Nokstella Throne",12010801,
            new(-131,-224.01f,104),new(-143,-224.01f,113),7120,
            W("3750+2271+4230 4280+3750+4180 4281+4280 3750+4230+3750 2270 4281+4180+4280 4220+3750 4281+3750+2271 4220+4280+4180 4420 4281+4281+3750 4220+3750+4180 4281+3300+3750 3300b+3300+4281 4770"),6),
        new("m13_00_00_00",13000300,"Храм угасающей бури","Temple of the Fading Storm",13000801,
            new(191,-32.22f,365),new(198,-32.22f,375),7120,
            W("4163+3970+4163 4162+4163+4210 3970+4210+3970 3970+4162+4163 4270 3970+4163+4210 4600+4162 3970+3970+4162 4602+4210+4163 4580 3570+3970 3560+4162+4163 3570+3970+4210 3560+3570 2110"),7)
    ];
    static readonly string[][] ashGuards=W("- 4100+4161+4377+4101 4372+4312+3850+2275 7000+7000b+7000c+3300 w+3360+4101+3450 4374+4314+4381+3950 3750+4280+4230+2271 4163+3970+4210+4162");
    static readonly string[] ashElite=["","3450","4352","3300b","3170","3900","4281","3970"];
    static string[] Escorts(Arena d)=>d.AshTier==0?guards[Tier(d)]:ashGuards[d.AshTier];
    static string Elite(Arena d)=>d.AshTier==0?elites[Tier(d)]:ashElite[d.AshTier];
    static void WarpPath(int t)
    {
        if(t>0)
        {
            SkipOff(ashRun,2);
            Warp(ashPath[t].Map,ashPath[t].Base+997);
            Stop();
        }
        Warp(stages[t].Map,stages[t].Base+997);
        Stop();
    }

    static void PlaceGuides(MSBE map)
    {
        for(int i=0;i<2;i++)
        {
            var npc=(MSBE.Part.Enemy)map.Parts.Enemies.Single(x=>x.EntityID==(i==0?11100770:11100765)).DeepCopy();
            var source=map.Parts.Enemies.Single(x=>x.EntityID==herald);
            npc.EntityID=(uint)(guide+i);
            npc.TalkID=696001110+i*1000000;
            npc.Name="c0000_"+(9710+i);
            npc.InstanceID=9710+i;
            npc.Position=i==0 ? new(-331.39f,-21.96f,-307.78f) : new(-331.02f,-21.96f,-303.50f);
            npc.Rotation=new(0,i==0?90f:119f,0);
            npc.CollisionPartName=source.CollisionPartName;
            npc.WalkRouteName=null;
            npc.BackupEventAnimID=-1;
            Array.Clear(npc.EntityGroupIDs);
            map.Parts.Enemies.Add(npc);
        }
    }
    static void ShowGuides()
    {
        // Old saves visited only the first path. Never repeat this migration after an Ash clear.
        Goto(12,forkSaved);
        for(int t=2;t<=stageCount;t++){
            SkipOff(t==stageCount?won:Top(t),1);
            Flag(Access(t,false));
        }
        Flag(forkSaved);
        Label(12);
        foreach(int id in new[]{herald,guide,guide+1})
        {
            Enable(id,0);
            I(2004,29,id,B(1));
            int label=id==herald?13:id==guide?14:15;
            Goto(label,Top(1),id==herald?1:0);
            Enable(id,1);
            I(2004,29,id,B(0));
            I(2004,15,id,B(1));
            Label(label);
        }
    }
    static void PlaceCourtHerald(MSBE map,MSBE.Part.Enemy anchor,Arena d)
    {
        var hubMap=Map(hub);
        var npc=(MSBE.Part.Enemy)hubMap.Parts.Enemies.Single(x=>x.EntityID==11100730).DeepCopy();
        // c0000 is the shared player model, already registered by this map's spawn points.
        Check(map.Parts.Players.Any(x=>x.ModelName==npc.ModelName),"Court player model");
        npc.EntityID=courtHerald;
        npc.InstanceID=9712;
        npc.Name="c0000_9712";
        npc.TalkID=fieldTalk;
        npc.CollisionPartName=anchor.CollisionPartName;
        npc.MapStudioLayer=anchor.MapStudioLayer;
        npc.Position=d.Start+Vector3.Normalize(d.Center-d.Start)*3;
        npc.Rotation=Turn(d.Start-npc.Position);
        npc.WalkRouteName=null;
        npc.BackupEventAnimID=-1;
        npc.ChrActivateCondParamID=0;
        npc.GameEditionDisable=0;
        Array.Clear(npc.EntityGroupIDs);
        map.Parts.Enemies.Add(npc);
    }
    static string[] AshSwap(Arena d,int w)
    {
        var group=d.Waves[w-1];
        int slot=group.Length-1;
        var options=Escorts(d).Where(id=>id!=group[slot]).ToArray();
        return [slot.ToString(),options[w%options.Length],options[(w+1)%options.Length]];
    }
}
