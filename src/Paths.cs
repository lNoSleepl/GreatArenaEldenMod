using SoulsFormats;
using System.Numerics;
partial class Program
{
    // The two paths share reward tiers, never their travel unlocks.
    static void WarpPath(int t)
    {
        SkipOff(heraldSlain,1);
        I(2012,12,0f); // Clear the Hold's lighting on both host and guest departures.
        if(t>0)
        {
            SkipOff(ashRun,2);
            Warp(ashPath[t].Map,ashPath[t].Base + ArenaOffset.PlayerEntry);
            Stop();
        }
        Warp(stages[t].Map,stages[t].Base + ArenaOffset.PlayerEntry);
        Stop();
    }

    const int stranger=11100697, strangerKit=28992, strangerTalk=699001110;
    const int strangerButton=button+10, strangerName=msg+93, strangerGreeting=msg+94;
    static int strangerMet=>FlagRegistry.Start("story.stranger.met");
    static Vector3 StrangerStairs(MSBE map)
    {
        var start=map.Parts.Enemies.Single(n=>n.EntityID==herald).Position;
        var door=map.Parts.Assets.Single(a=>a.EntityID==11101548).Position;
        var axis=Vector3.Normalize((door-start) with {Y=0});
        return (start+axis*4.65f) with {Y=-21.36f};
    }
    static void PlaceStranger(MSBE map)
    {
        var speaker=(MSBE.Part.Enemy)map.Parts.Enemies.Single(n=>n.EntityID==herald).DeepCopy();
        Check(!map.Parts.GetEntries().Any(n=>n.EntityID==stranger || n.Name=="c0000_9715") &&
            !map.Regions.GetEntries().Any(n=>n.EntityID==stranger),"Stranger placement");
        // Keep the friendly, stationary talk actor. Only its appearance and dialogue change.
        var kit=CopyRow("CharaInitParam",speaker.CharaInitID,strangerKit);
        foreach(var cell in kit.Cells)
        {
            string key=cell.Def.InternalName;
            if(key.StartsWith("equip_") && key.Contains("wep_",StringComparison.OrdinalIgnoreCase)) Set(kit,key,-1);
            if(key.StartsWith("wepParamType_")) Set(kit,key,0);
        }
        Set(kit,"equip_Helm",930000); // Skeletal Mask
        Set(kit,"equip_Armer",1940100); // Fia's Robe
        Set(kit,"equip_Gaunt",880200);
        Set(kit,"equip_Leg",880300);
        var prompt=CopyRow("ActionButtonParam",button,strangerButton);
        Set(prompt,"textId",strangerName);
        speaker.EntityID=stranger;
        speaker.Position=StrangerStairs(map);
        speaker.InstanceID=9715;
        speaker.Name="c0000_9715";
        speaker.CharaInitID=strangerKit;
        speaker.TalkID=strangerTalk;
        map.Parts.Enemies.Add(speaker);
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
        foreach(int id in new[]{herald,stranger,guide,guide+1})
        {
            Enable(id,0);
            I(2004,29,id,B(1));
            int label=id==herald?13:id==guide?14:id==guide+1?15:16;
            if(id==herald) Goto(label,darkPath);
            if(id==stranger) { Goto(label,darkPath,0); Goto(label,spiritDefeated); }
            else Goto(label,Top(1),id==herald?1:0);
            Enable(id,1);
            I(2004,29,id,B(0));
            I(2004,15,id,B(1));
            Label(label);
        }
    }
    static void PlaceCourtHerald(MSBE map,MSBE.Part.Enemy anchor,Arena d)
    {
        var hubMap=Map(hub);
        var npc=(MSBE.Part.Enemy)hubMap.Parts.Enemies.Single(x=>x.EntityID==Actor(0).Source).DeepCopy();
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
        PlaceHostileHerald(map,npc,d);
    }
}
