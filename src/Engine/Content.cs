using System.Text.Json;
using System.Text.Json.Serialization;

// Only read files embedded by the verified installer. A rebuilt DLL cannot see
// stale files left behind by a previous installation.
#nullable enable
internal static class Content
{
    static readonly JsonSerializerOptions Options = new() {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
        AllowDuplicateProperties = false
    };
    static readonly System.Reflection.Assembly assembly = typeof(Content).Assembly;
    static readonly Dictionary<string,string> files = assembly.GetManifestResourceNames()
        .ToDictionary(name => name.Replace('\\','/').TrimStart('.','/'));
    public static IEnumerable<string> Files(string prefix) =>
        files.Keys.Where(f => f.StartsWith(prefix, StringComparison.Ordinal)).Order(StringComparer.Ordinal);
    public static T Read<T>(string path)
    {
        try
        {
            using var stream = assembly.GetManifestResourceStream(files[path+".json"])!;
            return JsonSerializer.Deserialize<T>(stream, Options) ?? throw new InvalidDataException("Empty document");
        }
        catch (Exception e) { throw new InvalidDataException(path+".json — "+e.Message,e); }
    }

    public record Message(string Ru,string En);
    public record Dialogue(Message[] Introduction, Message[] Victory);
    public record Enemy(string Ru,string En,string Template);
    public record Template(string Map,int Param,int Think);
    public record Ring(float Length,float Width,float Height,float Slope,float OriginZ);
    public record Location(string Map,int Anchor,float[] Start,float[] Center,Ring Ring,int[] Suppress);
    public record Route(string Path,int Tier,string? UnlockAfter);
    public record Member(string Id,int Count);
    public record Swap(int Slot,string[] Choices);
    public record Wave([property:JsonPropertyName("wave")] int Number,string Type,Member[] Enemies,Swap? Variant);
    public record Encounter(string Id,string Ru,string En,string Location,string[] Guards,string Elite,Wave[] Waves);
    public record Balance(int Tier,int Scale,double Multiplier,int[] Hp,string[] Chapters);
    public record Combat(double WaveGrowth,double BossMultiplier,double MinibossMultiplier,
        double BossHealth,double RegularHealth,double Health,int Minimum,int OpeningDivisor);
    public record Drops(int Tier,int Rune,int Value,int Stone,int Somber,string[] Rare,string[] Bonus);
    public record Rewards(int[] Amounts,int[] OddsPerThousand,int BonusPerThousand,Drops[] Tiers);
    public record Vendor(string Id,string Name,int UnlockWave);
    public record Item(int Type,int Id);
    public record Row(string Item,string Vendor,int Rank,int Price,bool BossWeapon);
    public record Party(float ArrivalSeconds,float FirstPhase,float SecondPhase,int[] Offsets);
    public record Hardcore(int ShardPrice,int RetainedPercent,int InsuredPercent);
    public record Compatibility(string Version,string RegulationSHA256,string ExecutableVersion,string ExecutableSHA256,string[] Areas);
    public const string Game = "GameData/11730034/";
    public static readonly Compatibility Build = Read<Compatibility>(Game+"Compatibility");
    public static readonly Party Online = Read<Party>("Content/Modes/Party");
    public static readonly Hardcore Hard = Read<Hardcore>("Content/Modes/Hardcore");
    public static readonly Combat Health = Read<Combat>("Content/Balance/Combat");
    public static readonly Dialogue Story = Read<Dialogue>("Content/Story/Herald");
    public static readonly Dictionary<string,Message> Messages = Read<Dictionary<string,Message>>("Localization/Messages");
    public static int Keep(bool paid) => paid ? Hard.InsuredPercent : Hard.RetainedPercent;
    public static void Require(bool ok,string message)
    {
        if (!ok) throw new InvalidDataException(message);
    }
    public static void CheckSettings()
    {
        Require(Online.ArrivalSeconds is >= 1 and <= 300 && Online.FirstPhase < 1 &&
            Online.FirstPhase > Online.SecondPhase && Online.SecondPhase > 0 &&
            Online.Offsets.Length == 12 && Online.Offsets.Distinct().Count()==12 &&
            Online.Offsets.All(i=>i is >= 0 and < 18), "Modes/Party: invalid timing or formation");
        Require(Hard.ShardPrice>0 && Keep(false)>0 && Keep(false)<Keep(true) && Keep(true)<=100,
            "Modes/Hardcore: invalid retreat rules");
        Require(Health.Minimum>0 && Health.OpeningDivisor>0 && Health.WaveGrowth>=0 &&
            new[]{Health.BossHealth,Health.RegularHealth,Health.Health,Health.BossMultiplier,Health.MinibossMultiplier}
                .All(x=>x>0 && double.IsFinite(x)), "Balance/Combat: invalid health rules");
        Require(Story.Introduction.Length==4 && Story.Victory.Length==3 &&
            Messages.Values.Concat(Story.Introduction).Concat(Story.Victory)
                .All(x=>!string.IsNullOrWhiteSpace(x.Ru) && !string.IsNullOrWhiteSpace(x.En)), "Story: missing text");
    }
}
