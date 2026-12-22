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
        var d = PARAMDEF.XmlDeserialize(sb + "PARAM/ER/Defs/" + (name == "SpEffectParam" ? "SpEffect" : name == "Magic" ? "MagicParam" : name.Split('_')[0]) + ".xml", true);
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
    static void Economy()
    {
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
        for (int j = 0; j <= vendorCount; j++)
        {
            var b = CopyRow("ActionButtonParam", 6000, button + j);
            Set(b, "textId", msg + (j == 0 ? 0 : 40 + j));
            Set(b, "allowAngle", 120);
        }
        for (int i = 3000; i <= 3009; i++)
        {
            var r = Tab("CharaInitParam").Rows.Single(x => x.ID == i);
            foreach (var c in r.Cells.Where(c => c?.Def?.InternalName?.StartsWith("equip_") == true))
                Set(r, c.Def.InternalName, -1);
            Set(r, "soulLv", 1);
            foreach (string stat in new[] { "baseVit", "baseWil", "baseEnd", "baseStr", "baseDex", "baseMag", "baseFai", "baseLuc" })
                Set(r, stat, 10);
        }
    }
    static int EnemyStats(int t, int w, string unit, int seq, string budget)
    {
        var id = 88000000 + t * 100 + seq;
        var r = CopyRow("NpcParam", pool[unit].Param, id);
        Set(r, "teamType", 6);
        Set(r, "disableRespawn", 0);
        Set(r, "disableInitializeDead", 0);
        Set(r, "itemLotId_enemy", -1);
        Set(r, "itemLotId_map", -1);
        Set(r, "spEffectID3", stages[t].Scale);
        Set(r, "getSoul", 0);
        Set(r, "estusFlaskRecoveryParamId", -1);
        foreach (string field in new[] { "estusFlaskLotPoint", "hpEstusFlaskLotPoint", "mpEstusFlaskLotPoint", "estusFlaskRecovery_failedLotPointAdd", "hpEstusFlaskRecovery_failedLotPointAdd", "mpEstusFlaskRecovery_failedLotPointAdd" })
            Set(r, field, 0);
        double mult = new[] { 0.70, 0.88, 1, 1.15, 1.33, 1.52, 1.67, 1.82 }[t] * (1.0 + (w - 1) * 0.015) * (w == 15 ? 1.75 : w % 5 == 0 ? 1.38 : 1);
        var stock = Tab("NpcParam");
        double share = WaveShare(t, w, budget, id => Convert.ToInt32(stock.Rows.Single(row => row.ID == id)["hp"].Value));
        int before = Math.Max(45, (int)Math.Round(share * mult));
        int v04 = (int)Math.Round(before * (w % 5 == 0 ? 1.12 : 1.15));
        int hp = (int)Math.Round(v04 * 1.15, MidpointRounding.AwayFromZero);
        // Round one third of the previous integer HP for every opening lineup.
        if (t == 0 && w is >= 1 and <= 4) hp = (hp + 1) / 3;
        Set(r, "hp", hp);
        return id;
    }
    static void Lot(int id, int good, int count = 1, int type = 1, int odds = 1000)
    {
        var r = CopyRow("ItemLotParam_map", -1, id);
        Set(r, "lotItemId01", good);
        Set(r, "lotItemCategory01", type);
        Set(r, "lotItemNum01", count);
        Set(r, "lotItemBasePoint01", odds);
        if (odds < 1000)
            Set(r, "lotItemBasePoint02", 1000 - odds);
    }
    static void SaveReg(string root = null)
    {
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
