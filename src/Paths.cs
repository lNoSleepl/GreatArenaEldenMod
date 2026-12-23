using SoulsFormats;
using System.Numerics;
partial class Program
{
    // The two paths share reward tiers, never their travel unlocks.
    static void WarpPath(int t)
    {
        if(t>0)
        {
            SkipOff(ashRun,2);
            Warp(ashPath[t].Map,ashPath[t].Base + ArenaOffset.PlayerEntry);
            Stop();
        }
        Warp(stages[t].Map,stages[t].Base + ArenaOffset.PlayerEntry);
        Stop();
    }

    static void PlaceGuides(MSBE map)
    {
        for(int i=0;i<2;i++)
        {
            var npc=(MSBE.Part.Enemy)map.Parts.Enemies.Single(x=>x.EntityID==Actor(7+i).Source).DeepCopy();
            var source=map.Parts.Enemies.Single(x=>x.EntityID==herald);
            npc.EntityID=(uint)(guide+i);
            npc.TalkID=696001110+i*1000000;
            npc.Name="c0000_"+(9710+i);
            npc.InstanceID=9710+i;
            npc.Position=new Vector3(Actor(7+i).Position);
            npc.Rotation=new(0,Actor(7+i).Rotation.Value,0);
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
    }
}
