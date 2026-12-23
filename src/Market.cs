using SoulsFormats;
using System.Globalization;
using System.Text;
using static System.Console;
partial class Program
{
    static string RareName(int tier, int w) => w % 5 == 0 ? titles[0][Rare(tier,w)] : "";

    static string Kind(int type,int id) => type switch
    {
        0 when id >= 50000000 => "Боеприпасы",
        0 when id >= 40000000 => "Стрелковое",
        0 when id >= 33000000 => "Посохи и печати",
        0 when id >= 30000000 => "Щиты",
        0 => "Оружие", 1 => "Доспехи", 2 => "Талисманы",
        3 when id >= 200000 => "Прах духов",
        3 when id >= 10100 => "Улучшения",
        3 when id < 4000 => "Расходники",
        3 when id < 6000 => "Чары",
        3 => "Молитвы", 4 => "Пепел Войны", _ => throw new ArgumentException()
    };
    static string Requirements(PARAM.Row row, params string[] keys)
    {
        string[] names = ["Сил", "Лов", "Мдр", "Вер", "Кол"];
        var parts = new List<string>();
        for (int i = 0; i < keys.Length; i++)
        {
            if (keys[i] == "") continue;
            int v = Convert.ToInt32(row[keys[i]].Value);
            if (v > 0) parts.Add(names[i] + " " + v);
        }
        return string.Join(" · ",parts);
    }
    static void BuildMarket()
    {
        var stats = equipTables.Select(n => Table(n,reg).Rows.ToDictionary(r => r.ID)).ToArray();
        var spells = Table("Magic",reg).Rows.ToDictionary(r => r.ID);
        var records = new List<(Offer Item, string Line)>();
        string header = "Ранг силы;Арена;Локация;После волны;Источник;Категория;Предмет;Цена в рунах;Шанс;Требования;Параметры базы;ID;Тип игры;Флаг открытия";
        string Format(int type,int id,int tier,int wave,int rank,string source,string price,string odds,string flag)
        {
            var row = stats[type][id];
            var name = titles[type][id].Replace('\u00a0',' ').Replace(';',',').Trim();
            Check(name.Length>0 && !name.Contains("[ERROR]"),"Unknown item " + id);
            string attrs="",info="";
            int V(string key) => Convert.ToInt32(row[key].Value);
            if (type == 0)
            {
                attrs=Requirements(row,"properStrength","properAgility","properMagic","properFaith","properLuck");
                if (id is >=30000000 and <33000000) info = $"Блок физ. {V("physGuardCutRate")}%";
                else if (id < 33000000 || id >= 40000000)
                {
                    string[] element=["физ.","магия","огонь","молния","святость"];
                    int[] attack=[V("attackBasePhysics"),V("attackBaseMagic"),V("attackBaseFire"),V("attackBaseThunder"),V("attackBaseDark")];
                    info=string.Join(" + ",attack.Select((a,i)=>a>0?$"{a} {element[i]}":"").Where(x=>x!=""));
                }
            }
            else if (type == 1)
            {
                double defense=100*(1-Convert.ToDouble(row["neutralDamageCutRate"].Value));
                info=FormattableString.Invariant($"Физ. защита {defense:0.0}% · вес {row["weight"].Value:0.0}");
            }
            else if (type == 3 && id >= 4000 && id < 10000)
            {
                var spell=spells[id];
                attrs=Requirements(spell,"","","requirementIntellect","requirementFaith","requirementLuck");
                info=$"{spell["mp"].Value} ОК · ячеек {spell["slotLength"].Value}";
            }
            else if (type == 3 && id >= 200000)
                info=V("consumeMP")>0 ? $"{V("consumeMP")} ОК" : V("consumeHP")>0 ? $"{V("consumeHP")} ОЗ" : "";
            return string.Join(';',rank,tier+1,stages[tier].Ru,wave,source,Kind(type,id),name,price,odds,attrs,info,id,type,flag);
        }
        for (int t = 0; t < stageCount; t++)
            Check(Convert.ToInt32(stats[3][runes[t]]["sellValue"].Value) == income[t], "Rune income");
        foreach (var item in stockList)
        {
            Check(item.Price > Convert.ToInt32(stats[item.Type][item.Id]["sellValue"].Value), "Resale exploit " + item.Id);
            Sell(item);
            string odds = !item.BossWeapon ? "" : item.Id == Bonus(item.Tier, item.Wave)
                ? $"{bonusOdds / 10.0}%" : OddsText(item.Wave);
            records.Add((item, Format(item.Type, item.Id, item.Tier, item.Wave, item.Rank,
                vendors[item.Vendor], item.Price.ToString(), odds, item.Release.ToString())));
        }
        var ordered = records.OrderBy(r => r.Item.Rank).ThenBy(r => r.Item.Price).ToArray();
        void Export(string file, Func<Offer, bool> include) =>
            WriteReport(file + ".csv",
                ordered.Where(r => include(r.Item)).Select(r => r.Line).Prepend(header));
        Export("Market", _ => true);
        Export("Shop", _ => true);
        Export("RareWeapons", item => item.BossWeapon);
    }
    static void Sell(Offer item)
    {
        int slot = counters[item.Vendor]++;
        Check(slot < shopRange, "Shop capacity");
        var r = CopyRow("ShopLineupParam", 100000, merchant + item.Vendor * shopRange + slot);
        Set(r,"equipId",item.Id);
        Set(r,"value",item.Price);
        Set(r,"equipType",item.Type);
        Set(r,"sellQuantity",-1);
        Set(r,"eventFlag_forStock",0);
        Set(r,"eventFlag_forRelease",item.Release);
        Set(r,"setNum",1);
        Set(r,"costType",0);
    }
}
