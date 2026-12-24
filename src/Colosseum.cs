using SoulsFormats;

partial class Program
{
    // Keep the arena shell, boundaries, lighting and background. Remove
    // native match logic before adding the mod's own roster and regions.
    static bool ColosseumProp(string model) => model is
        "AEG099_052" or "AEG400_244" or "AEG400_248" or "AEG400_249" or
        "AEG400_257" or "AEG400_258" or "AEG400_281" or "AEG400_282" or
        "AEG400_291" or "AEG400_292";

    static void ClearColosseum(MSBE map, EMEVD script)
    {
        // Retain the script format and shared library links, with an empty
        // constructor so none of the vanilla PvP initializers can execute.
        script.Events.Clear();
        script.Events.Add(new EMEVD.Event(0,EMEVD.Event.RestBehaviorType.Default));
        map.Regions.InvasionPoints.Clear();
        map.Regions.Others.Clear();
        map.Parts.Enemies.Clear();
        map.Parts.Players.Clear();
        map.Parts.Assets.RemoveAll(p=>ColosseumProp(p.ModelName));
        map.Models.Assets.RemoveAll(p=>ColosseumProp(p.Name));
        // Trigger used only by the original summon monument at the gate.
        map.Parts.Collisions.RemoveAll(p=>p.Name=="h900020");
        map.Models.Collisions.RemoveAll(p=>p.Name=="h900020");
    }
}
