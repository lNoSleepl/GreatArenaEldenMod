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
        var d = PARAMDEF.XmlDeserialize(sb + "PARAM/ER/Defs/" + name.Split('_')[0] + ".xml", true);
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
    static List<string> market = new() { "NPC;Арена;Тип;Предмет;ID;Руны" };
    static Dictionary<int, Dictionary<int, string>> titles = new();
    static int[] counters = { 0, 0 };
    static void Sell(int who, int tier, int type, int id, int cost)
    {
        int row = merchant + who * 100 + counters[who]++;
        var r = CopyRow("ShopLineupParam", 100000, row);
        Set(r, "equipId", id);
        Set(r, "value", cost);
        Set(r, "equipType", type);
        Set(r, "sellQuantity", -1);
        Set(r, "eventFlag_forStock", 0);
        Set(r, "eventFlag_forRelease", tier == 0 ? 0 : unlocked + tier);
        string item = titles[type][id];
        market.Add($"{(who == 0 ? "Интендант" : "Хранитель праха")};{tier + 1};{new[] { "Оружие", "Доспехи", "Талисман", "Предмет / прах", "Пепел Войны" }[type]};{item};{id};{cost}");
    }
    static void Economy()
    {
        var it = BND4.Read(Get("msg/rusru/item.msgbnd.dcx"));
        foreach (var (typ, num) in new[] { (0, 11), (1, 12), (3, 10), (4, 35) })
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
        for (int t = 0; t < 6; t++)
        {
            foreach (int item in shop[t])
                Sell(0, t, 0, item, prices[t]);
            if (t % 2 == 0)
            for (int i = 0; i < 4; i++)
                Sell(0, t, 1, armor[t / 2] + i * 100, prices[t] / 2);
            Sell(1, t, 4, ashes[t], prices[t]);
            Sell(1, t, 3, spirits[t], prices[t] * 2);
            Sell(0, t, 3, 10100 + t, prices[t] / 2);
        }
        for (int j = 0; j < 3; j++)
        {
            var b = CopyRow("ActionButtonParam", 6000, button + j);
            Set(b, "textId", msg + j);
            Set(b, "allowAngle", 120);
        }
        for (int i = 3000; i <= 3009; i++)
        {
            var r = Tab("CharaInitParam").Rows.Single(x => x.ID == i);
            foreach (var c in r.Cells.Where(c => c?.Def?.InternalName?.StartsWith("equip_") == true))
                Set(r, c.Def.InternalName, -1);
            Set(r, "equip_Wep_Right", 11010000);
        }
        File.WriteAllLines(target + "../Shop.csv", market, new System.Text.UTF8Encoding(true));
    }
    static int EnemyStats(int t, int w, string unit, int seq)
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
        double mult = new[] { 0.70, 0.88, 1, 1.15, 1.33, 1.52 }[t] * (1.0 + (w - 1) * 0.015) * (w == 15 ? 1.75 : w % 5 == 0 ? 1.38 : 1);
        var stock = Tab("NpcParam");
        double share = WaveShare(t, w, unit, id => Convert.ToInt32(stock.Rows.Single(row => row.ID == id)["hp"].Value));
        int before = Math.Max(45, (int)Math.Round(share * mult));
        int v04 = (int)Math.Round(before * (w % 5 == 0 ? 1.12 : 1.15));
        Set(r, "hp", (int)Math.Round(v04 * 1.15, MidpointRounding.AwayFromZero));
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
    static void SaveReg()
    {
        foreach (var (name, p) in tables)
        {
            p.Rows.Sort((a, b) => a.ID.CompareTo(b.ID));
            var file = reg.Files.Single(x => Path.GetFileNameWithoutExtension(x.Name) == name);
            file.Bytes = p.Write();
        }
        SFUtil.EncryptERRegulation(target + "regulation.bin", reg, reg.Compression);
        var check = SFUtil.DecryptERRegulation(target + "regulation.bin");
        foreach (var (n, p) in tables)
        {
            var got = Table(n, check);
            if (got.Rows.Count != p.Rows.Count || !got.Write().SequenceEqual(p.Write()))
                throw new Exception("Roundtrip " + n);
            WriteLine($"OK {n} {p.Rows.Count}");
        }
    }
}
