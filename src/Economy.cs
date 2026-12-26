using SoulsFormats;
using static System.Console;
partial class Program
{
    static BND4 reg;
    static Dictionary<string, PARAM> tables = new();
    static PARAM Table(string name, BND4 archive)
    {
        var f = archive.Files.Single(x => Path.GetFileNameWithoutExtension(x.Name) == name);
        var p = PARAM.Read(f.Bytes);
        var d = PARAMDEF.XmlDeserialize(sb + "PARAM/ER/Defs/" + (name == "SpEffectParam" ? "SpEffect" : name == "SpEffectVfxParam" ? "SpEffectVfx" : name == "Magic" ? "MagicParam" : name.Split('_')[0]) + ".xml", true);
        p.ApplyParamdef(d.GetFilteredParamdefForRegulationVersion(ulong.Parse(archive.Version)));
        return p;
    }
    static PARAM Tab(string name) => tables.TryGetValue(name, out var p) ? p : tables[name] = Table(name, reg);
    static void Set(PARAM.Row r, string key, int val)
    {
        var cell = r.Cells.FirstOrDefault(x => x?.Def?.InternalName == key) ?? throw new Exception("Field " + key);
        cell.Value = Convert.ChangeType(val, cell.Value.GetType());
    }
    static PARAM.Row CopyRow(string table, int from, int id)
    {
        var p = Tab(table);
        if (p.Rows.Any(x => x.ID == id))
            throw new Exception($"Duplicate {table} {id}");
        var r = from < 0 ? new PARAM.Row(id, "", p.AppliedParamdef) : new PARAM.Row(p.Rows.Single(x => x.ID == from)) { ID = id };
        p.Rows.Add(r);
        return r;
    }
    static Dictionary<int, Dictionary<int, string>> titles = new();
    static int[] counters = new int[vendorCount];
    static void DisableBaseTutorials()
    {
        // This reserved flag is never enabled. Keep vanilla IDs and text intact.
        int gate=FlagRegistry.Start("ui.tutorials");
        foreach(var row in Tab("TutorialParam").Rows)
        {
            Set(row,"triggerType",0);
            Set(row,"unlockEventFlagId",gate);
        }
    }
    const float soloDeathFade=1f, originalDeathFade=3.8f;
    static void SetDeathFade(float seconds)
    {
        Tab("MenuCommonParam").Rows.Single(r=>r.ID==0)["soloPlayDeath_ToFadeOutTime"].Value=seconds;
    }
    static void SetLevelCost()
    {
        // Scale both slopes and the constant by 60%, preserving the level breakpoint.
        var curve=Tab("CalcCorrectGraph").Rows.Single(r=>r.ID==200);
        curve["init_inclination_soul"].Value=0.06f;
        curve["adjustment_value"].Value=0.6f;
        curve["boundry_inclination_soul"].Value=0.012f;
    }
    static void Economy()
    {
        ClassicControls();
        SetDeathFade(soloDeathFade);
        SetLevelCost();
        DisableBaseTutorials();
        var it = BND4.Read(Get("msg/rusru/item.msgbnd.dcx"));
        foreach (var (typ, num) in new[] { (0, 11), (1, 12), (2, 13), (3, 10), (4, 35) })
        {
            var f = it.Files.FirstOrDefault(x => x.ID == num);
            if (typ == 4)
                f = it.Files.FirstOrDefault(x => x.Name.Contains("GemName"));
            if (f == null)
            {
                WriteLine(string.Join(' ', it.Files.Select(x => x.ID + ":" + Path.GetFileName(x.Name))));
                throw new Exception("FMG " + num);
            }
            titles[typ] = FMG.Read(f.Bytes).Entries.GroupBy(x => x.ID).ToDictionary(g => g.Key, g => g.First().Text);
        }
        BuildMarket();
        // The table has its own pair of prompts. Leave field graces (6100/6101) untouched.
        foreach (int id in new[] { 6102, 6103 })
        {
            var prompt = Tab("ActionButtonParam").Rows.Single(x => x.ID == id);
            prompt["radius"].Value = 5.75f;
            prompt["height"].Value = 2f;
            prompt["baseHeightOffset"].Value = -0.5f;
            Set(prompt, "allowAngle", 135);
        }
        for (int j = 0; j <= guardSlot; j++)
        {
            var b = CopyRow("ActionButtonParam", 6000, button + j);
            Set(b, "textId", msg + (j == 0 ? 0 : 40 + j));
            Set(b, "allowAngle", 120);
        }
        StoryClasses();
        DoomedWeapon();
        ShadowGoods();
        FireGoods();
    }
    static int EnemyStats(Arena d, int t, int w, string unit, int seq, string budget)
    {
        var id = 88000000 + (d.AshTier>0?10000:0) + t * 100 + seq;
        var r = CopyRow("NpcParam", pool[unit].Param, id);
        Set(r, "teamType", 6);
        Set(r, "disableRespawn", 0);
        Set(r, "disableInitializeDead", 0);
        Set(r, "itemLotId_enemy", -1);
        Set(r, "itemLotId_map", -1);
        Set(r, "spEffectID3", d.Scale);
        Set(r, "getSoul", 0);
        Set(r, "estusFlaskRecoveryParamId", -1);
        foreach (string field in new[] { "estusFlaskLotPoint", "hpEstusFlaskLotPoint", "mpEstusFlaskLotPoint", "estusFlaskRecovery_failedLotPointAdd", "hpEstusFlaskRecovery_failedLotPointAdd", "mpEstusFlaskRecovery_failedLotPointAdd" })
            Set(r, field, 0);
        double mult = catalog.Tiers[t].Multiplier * (1.0 + (w - 1) * Content.Health.WaveGrowth) * (w == 15 ? Content.Health.BossMultiplier : w % 5 == 0 ? Content.Health.MinibossMultiplier : 1);
        var stock = Tab("NpcParam");
        double share = WaveShare(d, t, w, budget, id => Convert.ToInt32(stock.Rows.Single(row => row.ID == id)["hp"].Value));
        int before = Math.Max(Content.Health.Minimum, (int)Math.Round(share * mult));
        int v04 = (int)Math.Round(before * (w % 5 == 0 ? Content.Health.BossHealth : Content.Health.RegularHealth));
        int hp = (int)Math.Round(v04 * Content.Health.Health, MidpointRounding.AwayFromZero);
        // Round one third of the previous integer HP for every opening lineup.
        if (t == 0 && w is >= 1 and <= 4) hp = (int)Math.Round((double)hp / Content.Health.OpeningDivisor);
        Set(r, "hp", hp);
        return id;
    }
    static void Lot(int id, int good, int count = 1, int type = 1, int odds = 1000, int total = 1000)
    {
        var r = CopyRow("ItemLotParam_map", -1, id);
        Set(r, "lotItemId01", good);
        Set(r, "lotItemCategory01", type);
        Set(r, "lotItemNum01", count);
        Set(r, "lotItemBasePoint01", odds);
        if (odds < total)
            Set(r, "lotItemBasePoint02", total - odds);
    }
    // Seamless crashed before the title screen with the 6176-row normal table.
    // Reserve the unused wave-zero ID. No event awards this empty lot.
    const int normalEmptyLot = 8980000;
    static void SaveReg(string root = null)
    {
        if (root == null && Tab("ItemLotParam_map").Rows.Count == 6176)
            CopyRow("ItemLotParam_map", -1, normalEmptyLot);
        foreach (var (name, p) in tables)
        {
            p.Rows.Sort((a, b) => a.ID.CompareTo(b.ID));
            var file = reg.Files.Single(x => Path.GetFileNameWithoutExtension(x.Name) == name);
            file.Bytes = p.Write();
        }
        SFUtil.EncryptERRegulation((root ?? target) + "regulation.bin", reg, reg.Compression);
        var check = SFUtil.DecryptERRegulation((root ?? target) + "regulation.bin");
        foreach (var (n, p) in tables)
        {
            var got = Table(n, check);
            if (got.Rows.Count != p.Rows.Count || !got.Write().SequenceEqual(p.Write()))
                throw new Exception("Roundtrip " + n);
            WriteLine($"OK {n} {p.Rows.Count}");
        }
    }
}
