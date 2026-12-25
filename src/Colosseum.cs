using SoulsFormats;

partial class Program
{
    // Keep the stock scenery and collision, including the stair covers.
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
    }
}
