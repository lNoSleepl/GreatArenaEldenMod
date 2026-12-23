using SoulsFormats;
partial class Program
{
    const int bellEvent=11102617, bellItem=8158;
    static int Stone(Arena d)=>d.Base-d.Base%10000+198;
    static void SpiritBell(EMEVD s)
    {
        // The original starter lot already contains the bell as its second row.
        // Repair older characters locally without repeating the entire gift.
        New(s,bellEvent,restartOnRest:true);
        LocalEvent();
        IfFlag(gift);
        Wait(2f);
        I(3,16,(sbyte)1,B(3),bellItem,B(1));
        I(1000,2,B(0),B(1),(sbyte)1);
        Give(lot+9001);
        Stop();
    }
    static void SpiritStone(MSBE map,Arena d,MSBE source)
    {
        int id=Stone(d),area=id+2000;
        Check(!map.Parts.GetEntries().Any(x=>x.EntityID==id || x.EntityID==area || x.Name=="c1000_9795") &&
            !map.Regions.GetEntries().Any(x=>x.EntityID==area || x.EntityID==id),"Spirit stone IDs "+d.Id);
        var npc=(MSBE.Part.Enemy)source.Parts.Enemies.Single(e=>e.EntityID==15000100).DeepCopy();
        if(!map.Models.Enemies.Any(x=>x.Name==npc.ModelName))
            map.Models.Enemies.Add((MSBE.Model.Enemy)source.Models.Enemies.Single(x=>x.Name==npc.ModelName).DeepCopy());
        npc.Name="c1000_9795";
        npc.InstanceID=9795;
        npc.EntityID=(uint)id;
        npc.MapStudioLayer=uint.MaxValue;
        npc.Position=d.Start;
        npc.CollisionPartName=null;
        System.Array.Clear(npc.EntityGroupIDs);
        map.Parts.Enemies.Add(npc);
        var zone=(MSBE.Region.Other)map.Regions.Others.Single(x=>x.EntityID==Zone(d,0)).DeepCopy();
        zone.RegionID=map.Regions.GetEntries().Max(x=>x.RegionID)+1;
        zone.Name="GB_SpiritSummon";
        zone.EntityID=(uint)area;
        zone.Position=d.Start;
        zone.Shape=new MSB.Shape.Sphere(80f);
        map.Regions.Others.Add(zone);
    }
    static void SpiritRow(Arena d)
    {
        // Native area-only monument, with no vanilla boss or enemy group dependency.
        int id=Stone(d);
        var row=CopyRow("BuddyStoneParam",1035500100,id);
        Set(row,"talkChrEntityId",id);
        Set(row,"summonedEventFlagId",id+2000);
        Set(row,"overwriteActivateRegionEntityId",id+2000);
        Set(row,"eliminateTargetEntityId",0);
    }
    static void SpiritReset(EMEVD s)
    {
        var enter=s.Events.Single(e=>e.ID==enterHub);
        // Reset on return to the Hold, never between waves.
        Prefix(enter,()=>{foreach(var (_,d) in Battles())Flag(Stone(d)+2000,0);});
    }
}