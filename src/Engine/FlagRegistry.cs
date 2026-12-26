using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using static Content;

internal static class FlagRegistry
{
    internal record Block(int Start,int Count);
    internal record Layout(int Version,Dictionary<string,string> Slots);
    static readonly Dictionary<string,Block> Legacy = Read<Dictionary<string,Block>>("Registry/Flags");
    static readonly Dictionary<string,Block> Extensions = Read<Dictionary<string,Block>>("Registry/Extensions");
    static readonly Layout Saves = Read<Layout>("Registry/SaveLayout");

    // Reserved gaps within the existing persistent flag bank. No reuse of released IDs.
    static readonly (int First,int Last)[] Free = [
        (11100491,11100499), (11100510,11100519), (11100534,11100539),
        (11100548,11100549), (11100558,11100559), (11100567,11100569), (11100579,11100579), (11100670,11100679), (11100681,11100689), (11100716,11100719), (11100771,11100779), (11100928,11100949), (11100951,11100954), (11100960,11100978)
    ];
    internal static int Start(string key) => Legacy.TryGetValue(key,out var b) ? b.Start : Extensions[key].Start;
    internal static IEnumerable<int> Additional => Extensions.Values.SelectMany(b=>Enumerable.Range(b.Start,b.Count));

    internal static void Validate()
    {
        // Fingerprint sorted keys so reformatting does not break the frozen 0.28 layout.
        string text=string.Join("\n",Legacy.OrderBy(x=>x.Key,StringComparer.Ordinal)
            .Select(x=>FormattableString.Invariant($"{x.Key}={x.Value.Start}+{x.Value.Count}")));
        Require(Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)))==
            "47C45E17D531BF0FB6233CB658B2E8F0D2B1CEDA3D2BD6EFF8ADBBE9E2D892A1",
            "Registry/Flags: released bindings changed. A save migration is required.");
        var used = new HashSet<int>();
        foreach(var (key,b) in Legacy.Concat(Extensions))
        {
            Require(b.Count>0 && b.Count<=1000 && Enumerable.Range(b.Start,b.Count).All(used.Add),
                $"Registry: overlapping or invalid block {key}");
        }
        foreach(var (key,b) in Extensions)
            Require(!Legacy.ContainsKey(key) && Regex.IsMatch(key,@"^[a-z][a-z0-9_.]{1,63}$") &&
                Free.Any(r=>r.First<=b.Start && (long)b.Start+b.Count-1<=r.Last),$"Registry: invalid extension {key}");
        Require(DeathCode.First-DeathCode.Fall.Length*8==deathStamp &&
            DeathCode.First+DeathCode.Stamp.Length*8==deathStamp+Legacy[nameof(deathStamp)].Count,"Hardcore slot markers");
        var routes=Read<Dictionary<string,Route>>("Content/Progression");
        Require(Saves.Version==2 && Saves.Slots.Count==routes.Count &&
            routes.All(kv=>Saves.Slots.TryGetValue(kv.Key,out var slot) && slot==$"{kv.Value.Path}_{kv.Value.Tier}"),
            "SaveLayout: route moved or missing. Define an explicit migration first.");
        Console.WriteLine($"VERIFIED save layout v{Saves.Version}, {used.Count} reserved flags and {routes.Count} routes.");
    }

    internal static Block Allocate(string key,int count,Dictionary<string,Block> entries)
    {
        Require(Regex.IsMatch(key,@"^[a-z][a-z0-9_.]{1,63}$") && !Legacy.ContainsKey(key) &&
            count is >=1 and <=10,"Invalid flag name or size");
        if (entries.TryGetValue(key,out var existing))
        {
            Require(existing.Count==count,"Refusing to resize a persistent block");
            return existing;
        }
        var occupied=Legacy.Values.Concat(entries.Values).SelectMany(b=>Enumerable.Range(b.Start,b.Count)).ToHashSet();
        foreach (var (first,last) in Free)
        for (int i=first;i<=last-count+1;i++)
            if (!Enumerable.Range(i,count).Any(occupied.Contains)) return entries[key]=new(i,count);
        throw new InvalidOperationException("No contiguous flags available. Existing ranges have not been changed.");
    }
    // Development command. The caller runs from the project root after rebuilding.
    internal static void Reserve(string key,int count)
    {
        const string file="Registry/Extensions.json";
        var options=new System.Text.Json.JsonSerializerOptions {
            WriteIndented=true, PropertyNamingPolicy=System.Text.Json.JsonNamingPolicy.CamelCase,
            AllowDuplicateProperties=false, RespectRequiredConstructorParameters=true,
            UnmappedMemberHandling=System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow
        };
        var current=System.Text.Json.JsonSerializer.Deserialize<Dictionary<string,Block>>(File.ReadAllText(file),options);
        Require(Extensions.All(e=>current.TryGetValue(e.Key,out var b) && b==e.Value),"Released flag changed");
        var block=Allocate(key,count,current);
        var temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
        File.WriteAllText(temp,System.Text.Json.JsonSerializer.Serialize(current,options)+"\n");
        File.Move(temp,file,true);
        Console.WriteLine($"{key}: {block.Start} (+{block.Count}). Rebuild before use.");
    }
}
