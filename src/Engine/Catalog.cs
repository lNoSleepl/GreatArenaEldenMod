using System.Numerics;
using static Content;

internal record Unit(int Param,string Ru,string En,string Map,int Think);
internal record Arena(string Id,int Tier,string Map,int Base,string Ru,string En,int Anchor,Vector3 Start,
    Vector3 Center,int Scale,string[][] Waves,int AshTier,string[] Escorts,string Elite,Swap[] Variants,
    Ring Geometry,int[] Suppress,int PartyZones)
{
    // The +300 event offset on Ash maps would place spawn regions in the
    // native 5100 entity groups. Use Loretta's map-relative slots for waves.
    public int SpawnBase => AshTier>0 ? Base-Base%10000 : Base;
}

// The file name, JSON enumeration order and the translated name never determine a save slot.
internal sealed class Catalog
{
    record MapBlock(int Base,int PartyZones);
    public static readonly Catalog Current = new();
    public readonly Dictionary<string,Unit> Units = new(StringComparer.Ordinal);
    public readonly Balance[] Tiers = Read<Balance[]>("Content/Balance/Tiers").OrderBy(b=>b.Tier).ToArray();
    public readonly Rewards Loot = Read<Rewards>("Content/Rewards/Drops");
    public readonly Vendor[] Vendors = Read<Vendor[]>("Content/Merchants/Vendors");
    public readonly Dictionary<string,Item> Items = Read<Dictionary<string,Item>>(Game+"Items");
    public readonly Row[] Stock = Read<Row[]>("Content/Merchants/Stock");
    public readonly Arena[] Memory, Ash;

    Catalog()
    {
        CheckSettings();
        var templates = Read<Dictionary<string,Template>>(Game+"Characters");
        foreach (var (key,enemy) in Read<Dictionary<string,Enemy>>("Content/Enemies"))
        {
            Require(templates.ContainsKey(enemy.Template), $"Enemies/{key}: missing {enemy.Template}");
            var source = templates[enemy.Template];
            Units.Add(key,new(source.Param,enemy.Ru,enemy.En,source.Map,source.Think));
        }
        ValidateEconomy();
        var routes = Read<Dictionary<string,Route>>("Content/Progression");
        var maps = Read<Dictionary<string,Location>>(Game+"Maps");
        var bases = Read<Dictionary<string,MapBlock>>("Registry/Arenas");
        Memory = new Arena[Tiers.Length];
        Ash = new Arena[Tiers.Length];
        var loaded = new HashSet<string>();
        foreach (var file in Files("Content/Arenas/"))
        {
            var data = Read<Encounter>(file[..^5]);
            var id = data.Id;
            Require(loaded.Add(id) && routes.ContainsKey(id) && bases.ContainsKey(id) && maps.ContainsKey(data.Location),
                $"{file}: duplicate or missing route, location or ID for {id}");
            var route = routes[id];
            int t = route.Tier-1;
            Require(t>=0 && t<Tiers.Length && (t==0 ? route.Path=="introduction" : route.Path is "ash" or "memory"),
                $"{id}: invalid path or tier");
            var path = route.Path=="ash" ? Ash : Memory;
            Require(path[t]==null,$"{id}: occupied {route.Path} tier {t+1}");
            path[t] = Compile(data,t,path==Ash,maps[data.Location],bases[id]);
        }
        Require(loaded.SetEquals(routes.Keys) && loaded.SetEquals(bases.Keys) &&
            Memory.All(a=>a!=null) && Ash.Skip(1).All(a=>a!=null), "Progression: incomplete paths or orphaned entries");
        foreach(var path in new[]{Memory,Ash})
        {
            string previous = null;
            for(int i=0;i<path.Length;i++)
            {
                var a = i==0 ? Memory[0] : path[i];
                Require(routes[a.Id].UnlockAfter==previous,$"{a.Id}: expected predecessor {previous}");
                previous = a.Id;
            }
        }
        var arenas = Memory.Concat(Ash.Skip(1)).ToArray();
        Require(arenas.Select(a=>a.Map).Distinct().Count()==arenas.Length,"Maps: two encounters target the same physical map");
        var starts = bases.Values.Select(b=>b.Base).Order().ToArray();
        Require(starts[0]>0 && starts[^1]<int.MaxValue-5000 &&
            starts.Zip(starts.Skip(1)).All(p=>p.Second-p.First>=5000),"Registry/Arenas: overlapping generated ID blocks");
    }

    Arena Compile(Encounter data,int t,bool ash,Location map,MapBlock block)
    {
        string id=data.Id;
        Require(map.Start.Length==3 && map.Center.Length==3 && map.Ring.Length>0 && map.Ring.Width>0 &&
            (map.Start[0]!=map.Center[0] || map.Start[2]!=map.Center[2]), $"{id}: invalid spawn geometry");
        Require(data.Waves.Length==15,$"{id}: the current event protocol requires 15 waves");
        var waves = new string[data.Waves.Length][];
        var variants = new Swap[waves.Length];
        foreach (var wave in data.Waves)
        {
            int n=wave.Number;
            string at=$"{id}, wave {n}";
            Require(n>=1 && n<=waves.Length && waves[n-1]==null,$"{at}: invalid or duplicate number");
            Require(wave.Type==(n==15?"boss":n%5==0?"miniboss":"normal"),$"{at}: unexpected wave type");
            Require(wave.Enemies.Length is >=1 and <=3,$"{at}: invalid member count");
            foreach (var m in wave.Enemies)
                Require(m.Count is >=1 and <=3 && Units.ContainsKey(m.Id),$"{at}: bad count or unknown enemy {m.Id}");
            var group=waves[n-1]=wave.Enemies.SelectMany(m=>Enumerable.Repeat(m.Id,m.Count)).ToArray();
            Require(group.Length<=3 && (n%5!=0)==(wave.Variant!=null),$"{at}: capacity or boss randomization");
            if (wave.Variant is { } swap)
            {
                Require(swap.Slot>=1 && swap.Slot<=group.Length && swap.Choices.Length==2 &&
                    swap.Choices.Distinct().Count()==2 && swap.Choices.All(k=>Units.ContainsKey(k) && k!=group[swap.Slot-1]),
                    $"{at}: invalid variant slot or substitutions");
                variants[n-1]=swap;
            }
        }
        Require(block.PartyZones>=ArenaOffset.Zones+8 && block.PartyZones+places<=ArenaOffset.ArrivalZone,$"{id}: party zones overlap");
        return new(id,t,map.Map,block.Base,data.Ru,data.En,map.Anchor,new Vector3(map.Start),new Vector3(map.Center),
            Tiers[t].Scale,waves,ash?t:0,data.Guards,data.Elite,variants,map.Ring,map.Suppress,block.PartyZones);
    }

    void ValidateEconomy()
    {
        Require(Tiers.Length is >=2 and <=8 && Tiers.Length==Loot.Tiers.Length,
            "Progression: out of reserved save slots or missing reward tiers");
        Require(Loot.Amounts.Length==15 && Loot.Amounts.All(n=>n is >=1 and <=255) &&
            Loot.OddsPerThousand.Length==3 && Loot.OddsPerThousand.Append(Loot.BonusPerThousand).All(n=>n is >0 and <=1000),
            "Rewards/Drops: invalid count or probability");
        Array.Sort(Loot.Tiers,(a,b)=>a.Tier.CompareTo(b.Tier));
        for(int t=0;t<Tiers.Length;t++)
        {
            var b=Tiers[t];
            var r=Loot.Tiers[t];
            Require(b.Tier==t+1 && r.Tier==b.Tier && b.Multiplier>0 && b.Hp.Length==15 &&
                b.Hp.All(h=>h>0) && b.Chapters.Length==8 && r.Value>0 && r.Bonus.Length==3 && r.Rare.Length==3 &&
                r.Rare.Concat(r.Bonus).All(k=>Items.TryGetValue(k,out var item) && item.Type==0),
                $"Balance or rewards: invalid tier {t+1}");
        }
        Require(Vendors.Length==6 && Vendors.Select(v=>v.Id).Distinct().Count()==Vendors.Length &&
            Vendors.All(v=>v.UnlockWave is 1 or 5 or 10),"Merchants: invalid vendor slots");
        foreach(var row in Stock)
            Require(Items.TryGetValue(row.Item,out var item) && item.Type is >=0 and <=4 && row.Price>0 &&
                row.Rank>=1 && row.Rank<=Tiers.Length*3 && Vendors.Any(v=>v.Id==row.Vendor),
                $"Merchants/Stock: invalid offer {row.Item}");
        Require(Stock.Select(r=>Items[r.Item]).Distinct().Count()==Stock.Length,"Merchants: duplicate item");
    }
}
