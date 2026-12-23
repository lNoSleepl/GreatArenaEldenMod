global using static GamePaths;

internal static class GamePaths
{
    internal record World(string Hub,string Chapel,string Sea,string Haligtree,string FieldTalkMap,
        string GraceTalkMap,int DuelAnchor,int DuelPlayer,int DuelRegion,int DuelSource,int DuelPhase,int[] DuelHelpers);
    internal record Placement(int Source,float[] Position,float? Rotation);
    internal static readonly World world=Content.Read<World>(Content.Game+"World");
    static readonly Dictionary<string,Placement> actors=Content.Read<Dictionary<string,Placement>>("Content/Story/Roundtable");
    internal static Placement Actor(int slot) => actors[slot switch {
        0=>"herald", 7=>"memory", 8=>"ash", 9=>"guard", _=>catalog.Vendors[slot-1].Id
    }];
    internal static string hub => world.Hub;
    internal static string sea => world.Sea;
    internal static string chapel => world.Chapel;
    internal static string haligtree => world.Haligtree;
    static string Archive(string map) => $"script/talk/{map}.talkesdbnd.dcx";
    internal static string talkPath => Archive(hub);
    internal static string fieldArchive => Archive(world.FieldTalkMap);
    internal static string graceTalk => Archive(world.GraceTalkMap);
}
