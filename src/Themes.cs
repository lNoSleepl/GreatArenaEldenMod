using SoulsFormats;
partial class Program
{
    // Theme, then the three five-wave chapters, in Russian and English.
    static readonly string[][] chapters = [
        ["Осада поместья", "Внешние ворота", "Засада у стен", "Гарнизон поместья", "Manor Siege", "Outer Gate", "Ambush at the Walls", "Manor Garrison"],
        ["Охота предков", "Волчья тропа", "Подземная колония", "Охота шаманов", "Ancestral Hunt", "Wolf Trail", "Underground Colony", "Shaman Hunt"],
        ["Золотой караул", "Столичный дозор", "Придворные маги", "Стражи трона", "Golden Guard", "Capital Patrol", "Court Sorcerers", "Throne Guardians"],
        ["Кровавый обряд", "Кровавые топи", "Чёрное пламя", "Жертвенный круг", "Blood Rite", "Blood Marsh", "Black Flame", "Sacrificial Circle"],
        ["Алая гниль", "Заражённые сады", "Дозор Святого Древа", "Чудовища у корней", "Scarlet Rot", "Blighted Gardens", "Haligtree Watch", "Beasts at the Roots"],
        ["Последний фестиваль", "Рыжая Грива", "Повелители стихий", "Падение звезды", "Last Festival", "Redmane Vanguard", "Elemental Lords", "Starfall"],
        ["Дозор мёртвых", "Застава мавзолея", "Проклятые корни", "Ночной караул", "Vigil of the Dead", "Mausoleum Outpost", "Cursed Roots", "Night Watch"],
        ["Тайны Нокса", "Хрустальные шахты", "Павшие ястребы", "Звёздная бездна", "Secrets of the Nox", "Crystal Mines", "Fallen Hawks", "Starless Abyss"],
    ];
    static string Chapter(int t, int w, bool ru) => chapters[t][(ru ? 1 : 5) + (w - 1) / 5];
    static int CountAtStart(int size, int w, int players) => w == 15 ? 1 : size * players;

    // Total base HP per wave before the arena, wave, boss and +15% modifiers.
    // Split it in proportion to the original NPCs. High-HP imports cannot cause an accidental spike.
    static readonly int[][] waveHp = [
        [85, 147, 162, 192, 220, 210, 265, 295, 345, 445, 360, 400, 465, 540, 582],
        [205, 248, 290, 340, 800, 370, 418, 501, 560, 664, 570, 625, 702, 780, 973],
        [325, 368, 415, 460, 555, 500, 566, 635, 720, 840, 730, 795, 870, 940, 1210],
        [454, 505, 575, 640, 670, 630, 715, 795, 875, 960, 885, 950, 1040, 1130, 1507],
        [530, 590, 660, 730, 820, 750, 840, 934, 1030, 1230, 1030, 1150, 1280, 1400, 1950],
        [640, 730, 830, 940, 1010, 980, 1090, 1210, 1350, 1480, 1280, 1430, 1590, 1780, 2350],
        [760, 865, 985, 1110, 1240, 1150, 1280, 1420, 1600, 1780, 1510, 1700, 1890, 2090, 2770],
        [900, 1030, 1160, 1300, 1480, 1360, 1510, 1680, 1890, 2110, 1810, 2020, 2250, 2500, 3320],
    ];
    static double WaveShare(Arena d, int t, int w, string key, Func<int,int> hp)
    {
        int total = d.Waves[w - 1].Sum(code => hp(pool[code].Param));
        return (double)hp(pool[key].Param) * waveHp[t][w - 1] / total;
    }
    static void CheckRoster()
    {
        Check(stages.Length == stageCount && chapters.Length == stageCount && waveHp.Length == stageCount && runes.Length == stageCount, "Arena definitions");
        var used = Battles().Select(p=>p.d).SelectMany(a => a.Waves).SelectMany(x => x).ToHashSet();
        Check(pool.Count == 157 && used.SetEquals(pool.Keys) && pool.Values.Select(x => x.Param).Distinct().Count() == pool.Count, "Roster coverage");
        string[] areas = ["m10", "m11", "m12", "m13", "m14", "m15", "m16", "m18", "m30", "m31", "m32", "m34", "m35", "m60"];
        using var aliases = System.Text.Json.JsonDocument.Parse(File.ReadAllText(sb + "Aliases/ER/Characters.json"));
        var baseModels = aliases.RootElement.EnumerateArray()
            .Where(x => !x.GetProperty("Tags").EnumerateArray().Any(tag => tag.GetString() is "sote" or "shadow of the erdtree"))
            .Select(x => x.GetProperty("ID").GetString()).ToHashSet();
        foreach (var (key, u) in pool)
            Check(areas.Contains(u.Map[..3]) && u.Think > 1 && baseModels.Contains($"c{u.Param / 10000:D4}"), "Base game template " + key);
        var bosses = new HashSet<string>();
        Check(Battles().Select(p=>p.d.Map).Distinct().Count()==15, "Distinct playable maps");
        foreach(var (t,d) in Battles())
        {
            var waves = d.Waves;
            Check(waves.Length == 15 && waveHp[t].Length == 15 && chapters[t].Length == 8, "Chapter length");
            var regular = new HashSet<string>();
            for (int i = 0; i < 15; i++)
            {
                if (i % 5 == 4)
                {
                    if (d.AshTier == 0 && t == 1 && i == 4)
                        Check(waves[i].SequenceEqual(new[] { "W", "W" }), "White wolf pair");
                    else
                        Check(waves[i].Length == 1, "Single boss");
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
