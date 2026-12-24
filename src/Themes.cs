using SoulsFormats;
partial class Program
{
    static void CheckRoster()
    {
        Check(stages.Length == stageCount && chapters.Length == stageCount && waveHp.Length == stageCount && runes.Length == stageCount, "Arena definitions");
        var used = Battles().Select(p=>p.d).SelectMany(a => a.Waves).SelectMany(x => x).ToHashSet();
        Check(used.IsSubsetOf(pool.Keys) && pool.Values.Select(x => x.Param).Distinct().Count() == pool.Count, "Roster coverage");
        string[] areas = Content.Build.Areas;
        using var aliases = System.Text.Json.JsonDocument.Parse(File.ReadAllText(sb + "Aliases/ER/Characters.json"));
        var baseModels = aliases.RootElement.EnumerateArray()
            .Where(x => !x.GetProperty("Tags").EnumerateArray().Any(tag => tag.GetString() is "sote" or "shadow of the erdtree"))
            .Select(x => x.GetProperty("ID").GetString()).ToHashSet();
        foreach (var (key, u) in pool)
            Check(areas.Contains(u.Map[..3]) && u.Think > 1 && baseModels.Contains($"c{u.Param / 10000:D4}"), "Base game template " + key);
        var bosses = new HashSet<string>();
        Check(Battles().Select(p=>p.d.Map).Distinct().Count()==Battles().Count(), "Distinct playable maps");
        foreach(var (t,d) in Battles())
        {
            var waves = d.Waves;
            Check(waves.Length == 15 && waveHp[t].Length == 15 && chapters[t].Length == 8, "Chapter length");
            var regular = new HashSet<string>();
            for (int i = 0; i < 15; i++)
            {
                if (i % 5 == 4)
                {
                    if (d.Id=="limgrave_colosseum" && i==4)
                        Check(waves[i].SequenceEqual(new[]{"giant_rat","rat","rat"}) && BossCount(d,i+1)==1, "Rat escorts");
                    else
                        Check(waves[i].Length == 1 || (i<14 && waves[i].Length==2 && waves[i][0]==waves[i][1]), "Boss formation");
                    Check(bosses.Add(waves[i][0]), "Distinct boss encounters");
                }
                else
                {
                    Check(waves[i].Length is >= 1 and <= 3, "Wave capacity");
                    regular.UnionWith(waves[i]);
                }
            }
            Check(Escorts(d).Length == 4 && Escorts(d).Distinct().Count() == 4 && Escorts(d).Append(Elite(d)).All(regular.Contains), "Escort source");
        }
    }
}
