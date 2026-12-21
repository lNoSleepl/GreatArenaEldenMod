using SoulsFormats;
using static System.Console;
partial class Program
{
    static byte[] Number(int x) => [0x82, .. BitConverter.GetBytes(x), 0xA1];
    static void Vendors()
    {
        var archive = BND4.Read(Get(talkPath));
        var source = archive.Files.Single(x => x.Name.Contains("600001110"));
        for (int j = -1; j < vendorCount; j++)
        {
            int tid = 690001110 + j * 1000000;
            var e = ESD.Read(source.Bytes);
            e.Name = "t" + tid;
            var machine = e.StateGroups[2147483644];
            if (j == -1)
            {
                // Keep the native clear/show/close path, including Leave and Back.
                var leave = machine[15].EntryCommands.Last();
                machine[2].EntryCommands = [new ESD.CommandCall(1, 19, Number(1), Number(msg + 8), Number(-1))];
                machine[2].Conditions[0].TargetState = 3;
                var back = machine[4].Conditions.Last();
                var begin = machine[4].Conditions[0];
                begin.TargetState = 9;
                machine[4].Conditions = [begin];
                ESD.CommandCall SetFlag(int flag) => new ESD.CommandCall(1, 11, Number(flag), new byte[] { 0x41, 0xA1 });
                machine[9].EntryCommands = [SetFlag(yes)];
                machine[9].Conditions = [new ESD.Condition(24, new byte[] { 0x41, 0xA1 })];
                int[] targets = [5, 6, 10, 11, 12, 13, 14, 16];
                for (int t = 0; t < stages.Length; t++)
                {
                    // Conditional AddTalkListData: GetEventFlag(Top(t)) == 1.
                    byte[] available = [0x4F, 0x82, .. BitConverter.GetBytes(Top(t)), 0x85, 0x41, 0x95, 0xA1];
                    machine[2].EntryCommands.Add(new ESD.CommandCall(5, 19, available, Number(t + 2), Number(msg + 30 + t), Number(-1)));
                    // The first condition caches GetTalkListEntryResult in register 7.
                    byte[] chosen = [0xAF, B(0x42 + t), 0x95, 0xA1];
                    int state = targets[t];
                    machine[4].Conditions.Add(new ESD.Condition(state, chosen));
                    machine[state].EntryCommands = [SetFlag(pickArena + t), SetFlag(yes)];
                    machine[state].Conditions = [new ESD.Condition(24, new byte[] { 0x41, 0xA1 })];
                }
                // Offer the native level-up screen even if rest is unavailable.
                machine[2].EntryCommands.Add(new ESD.CommandCall(1, 19, Number(10), Number(15000540), Number(-1)));
                machine[4].Conditions.Add(new ESD.Condition(17, new byte[] { 0xAF, 0x4A, 0x95, 0xA1 }));
                machine[17].EntryCommands = [new ESD.CommandCall(1, 31)];
                machine[17].Conditions = [new ESD.Condition(24, Convert.FromHexString("7B4A4086A64195A67A4085A64095984095A1"))];
                machine[2].EntryCommands.Add(leave);
                machine[4].Conditions.Add(back);
            }
            else
            {
                machine[0].Conditions[0].TargetState = 9;
                machine[9].EntryCommands.Clear();
                machine[9].EntryCommands.Add(new ESD.CommandCall(1, 22, Number(merchant + j * shopRange), Number(merchant + j * shopRange + shopRange - 1)));
                machine[9].Conditions[0].TargetState = 24;
            }
            e.StateGroups[2147483647][2].EntryCommands[0].Arguments[0] = Number(button + 1 + j);
            var name = source.Name.Replace("600001110", tid.ToString());
            archive.Files.Add(new BinderFile(source.Flags, archive.Files.Max(x => x.ID) + 1, name, e.Write()));
        }
        Directory.CreateDirectory(Path.GetDirectoryName(target + talkPath));
        archive.Write(target + talkPath);
        var b = BND4.Read(target + talkPath);
        foreach (var f in b.Files.TakeLast(vendorCount))
        {
            var x = ESD.Read(f.Bytes).StateGroups[2147483644][9].EntryCommands.Single();
            if (x.CommandID != 22)
                throw new Exception("Shop command");
            WriteLine("OK " + Path.GetFileName(f.Name) + " " + BitConverter.ToInt32(x.Arguments[0], 1));
        }
    }
    static void Localize(bool ru, string suffix = "")
    {
        foreach (var file in new[] { "menu", "item" })
        {
            string path = $"msg/{(ru ? "rusru" : "engus")}/{file}{suffix}.msgbnd.dcx";
            var b = BND4.Read(Get(path));
            if (suffix != "")
                WriteLine(path + " " + string.Join(", ", b.Files.Where(x => x.ID == 18 || x.ID == 32 || x.ID == 33 || x.ID == 34).Select(x => x.ID + ":" + Path.GetFileName(x.Name))));
            foreach (int id in file == "menu" ? new[] { 32, 33, 34 } : new[] { 18 })
            {
                var f = b.Files.Single(x => x.ID == id);
                var fm = FMG.Read(f.Bytes);
                void Add(int key, string value)
                {
                    if (fm.Entries.Any(x => x.ID == key))
                        throw new Exception("Duplicate message " + key);
                    fm.Entries.Add(new FMG.Entry(fm, key, value));
                }
                if (id == 32)
                {
                    Add(msg, ru ? "Глашатай · Великая битва" : "Herald · The Great Battle");
                    Add(msg + 1, ru ? "Интендант · Снаряжение" : "Quartermaster · Equipment");
                    Add(msg + 2, ru ? "Хранитель праха · Пепел и духи" : "Ash Keeper · Arts and spirits");
                    Add(msg + 9, ru ? "Оружейник · Доспехи и камни" : "Armorer · Arms and upgrades");
                }
                if (id == 33)
                    Add(msg + 8, ru ? "Забег с последней открытой арены" : "Run from highest unlocked arena");
                if (id == 34)
                {
                    Add(msg + 23, ru ? "Арена пройдена. Возвращение в Круглый стол" : "Arena cleared. Returning to Roundtable Hold");
                    Add(msg + 7, ru ? "Переход через 3 секунды. Отойдите для отмены." : "Travel in 3 seconds. Step away to cancel.");
                    Add(msg + 20, ru ? "В Круглом столе появился Интендант" : "Quartermaster unlocked at Roundtable Hold");
                    Add(msg + 21, ru ? "В Круглом столе открыты кузница и лавка оружейника" : "Hewg and the Armorer are ready at Roundtable Hold");
                    Add(msg + 22, ru ? "В Круглом столе появился Хранитель праха" : "Ash Keeper unlocked at Roundtable Hold");
                    Add(msg + 3, ru ? "Благодать в центре стола  |  Выбор арены у Глашатая" : "Grace at the table  |  Speak to the Herald to fight");
                    Add(msg + 4, ru ? "Великая битва окончена. Все восемь арен покорены!" : "The Great Battle is won. All eight arenas conquered!");
                    Add(msg + 5, ru ? "Арена пройдена. Следующая арена открыта!" : "Arena cleared. Next arena unlocked!");
                    Add(msg + 6, ru ? "Ни одной волны не пройдено." : "No waves cleared.");
                }
                for (int t = 0; t < stageCount; t++)
                {
                    var a = stages[t];
                    if (id == 33)
                        Add(msg + 30 + t, ru ? $"{t + 1}. {a.Ru} · 15 волн" : $"{t + 1}. {a.En} · 15 waves");
                    if (id == 34)
                        Add(msg + 10 + t, ru ? $"Великая битва ждёт тебя, Погасший.\n{t + 1} / 8  ·  {a.Ru}\nВступить в бой с первой волны?" : $"The Great Battle awaits, Tarnished.\n{t + 1} / 8  ·  {a.En}\nBegin at wave one?");
                    for (int w = 1; w <= 15; w++)
                    {
                        int key = msg + 100 + t * 20 + w;
                        var u = pool[a.Waves[w - 1][0]];
                        if (id == 34)
                            Add(msg + 300 + t * 20 + w, ru ? $"Итоги забега  ·  {a.Ru}  ·  {w} / 15   |   Награды в инвентаре" : $"Run rewards received  ·  {a.En}  ·  {w} / 15");
                        if (id == 34)
                            Add(key, ru ? $"{Chapter(t, w, true)}   ·   Волна {w} / 15" : $"{Chapter(t, w, false)}   ·   Wave {w} / 15");
                        if (id == 18 && w % 5 == 0)
                            Add(key, ru ? u.Ru : u.En);
                    }
                }
                fm.Entries.Sort((x, y) => x.ID.CompareTo(y.ID));
                f.Bytes = fm.Write();
            }
            Directory.CreateDirectory(Path.GetDirectoryName(target + path));
            b.Write(target + path);
            var check = BND4.Read(target + path);
            int count = check.Files.Where(x => x.ID == 18 || x.ID == 32 || x.ID == 33 || x.ID == 34).Sum(x => FMG.Read(x.Bytes).Entries.Count(e => e.ID >= msg && e.ID < msg + 500));
            if (count != (file == "menu" ? 270 : 24))
                throw new Exception("Locale " + path + " " + count);
            WriteLine($"OK {path} {count}");
        }
    }
}
