using SoulsFormats;
using static System.Console;
partial class Program
{
    static byte[] Number(int x) => [0x82, .. BitConverter.GetBytes(x), 0xA1];
    const string graceTalk = "script/talk/m00_00_00_00.talkesdbnd.dcx";
    static BinderFile GraceFile(BND4 archive) =>
        archive.Files.Single(f => f.Name.EndsWith("t000001000.esd"));

    static bool EmptyGraceChoice(ESD.CommandCall call) =>
        call.CommandBank == 1 && call.CommandID == 19 && call.Arguments.Count == 3
        && call.Arguments[1].SequenceEqual(Number(99990301));

    static void RemoveEmptyGraceChoice()
    {
        var archive = BND4.Read(Get(graceTalk));
        var file = GraceFile(archive);
        var dialog = ESD.Read(file.Bytes);
        // The fallback for an unavailable story conversation adds an untitled option.
        // Keep its return transition and all other grace actions intact.
        var fallback = dialog.StateGroups[2147483601][1];
        Check(fallback.EntryCommands.RemoveAll(EmptyGraceChoice) == 1, "Unexpected grace fallback");
        file.Bytes = dialog.Write();
        Directory.CreateDirectory(Path.GetDirectoryName(target + graceTalk));
        archive.Write(target + graceTalk);
    }
    const int heraldMet = 11100446, heraldText = msg + 70;
    const string dialogClosed = "7A4085A64095A1";
    static readonly (string Ru, string En)[] heraldLines = [
        ("Полубог павший в битве с Великой.", "Demigod, fallen in battle against the Great One."),
        ("Ты потерял все, но это еще не конец,\nпройди путь агнца.", "You have lost everything, yet this is not the end.\nWalk the path of the lamb."),
        ("Убей всех апостолов и верни себе\nсвое могущество.", "Slay all the apostles and reclaim your might."),
        ("Срази Великую как это завещали Легенды", "Strike down the Great One, as the Legends decreed.")
    ];

    static void AddHeraldGreeting(ESD talk)
    {
        var m = talk.StateGroups[2147483644];
        const int first = 30;
        // Branch after the native talk setup, before the menu clears its list.
        byte[] alreadyMet = [0x4F, 0x82, .. BitConverter.GetBytes(heraldMet), 0x85, 0x41, 0x95, 0xA1];
        m[8].Conditions = [new ESD.Condition(1, alreadyMet), new ESD.Condition(first, [0x41, 0xA1])];
        for (int i = 0; i < heraldLines.Length; i++)
        {
            m.Add(first + i, new ESD.State {
                EntryCommands = [new ESD.CommandCall(1, 17, Number(7), Number(heraldText + i), Number(1), Number(0), Number(1))],
                Conditions = [new ESD.Condition(first + i + 1, Convert.FromHexString(dialogClosed))]
            });
        }
        // An interrupted conversation can be retried. Never set an arena request here.
        m.Add(first + heraldLines.Length, new ESD.State {
            EntryCommands = [new ESD.CommandCall(1, 11, Number(heraldMet), [0x41, 0xA1])],
            Conditions = [new ESD.Condition(1, [0x41, 0xA1])]
        });
    }
    static readonly (string Ru,string En)[] victoryLines=[
        ("Поздравляю, ты вступил на путь Избраного,", "Congratulations. You have taken the path of the Chosen."),
        ("ты сделал этот первый шаг,", "You have taken your first step."),
        ("надеюсь это не вызвало у тебя трудности\nведь впереди еще длинный путь", "I hope it gave you little trouble.\nYou still have a long road ahead.")
    ];
    static ESD.CommandCall TalkFlag(int id,int value=1)=>new(1,11,Number(id),Number(value));
    static void VictoryDialogue(BinderFile source)
    {
        var field=BND4.Read(Get(fieldArchive));
        var e=ESD.Read(source.Bytes);
        e.Name="t"+fieldTalk;
        var m=e.StateGroups[2147483644];
        m[8].Conditions=[new ESD.Condition(30,[0x41,0xA1])];
        for(int i=0;i<victoryLines.Length;i++)
            m.Add(30+i,new ESD.State {
                EntryCommands=[new ESD.CommandCall(1,17,Number(7),Number(msg+74+i),Number(1),Number(0),Number(1))],
                Conditions=[new ESD.Condition(31+i,Convert.FromHexString(dialogClosed))]
            });
        m.Add(33,new ESD.State {
            EntryCommands=[TalkFlag(leaveCourt)],
            Conditions=[new ESD.Condition(24,[0x41,0xA1])]
        });
        e.StateGroups[2147483647][2].EntryCommands[0].Arguments[0]=Number(button);
        var template=field.Files.First(x=>x.Name.EndsWith(".esd"));
        var name=template.Name[..^14]+"t"+fieldTalk+".esd";
        Check(!field.Files.Any(x=>x.Name==name),"Field dialogue collision");
        field.Files.Add(new BinderFile(template.Flags,field.Files.Max(x=>x.ID)+1,name,e.Write()));
        field.Write(target+fieldArchive);
    }
    static void GuideMenu(ESD e,int role)
    {
        var m=e.StateGroups[2147483644];
        var leave=m[15].EntryCommands.Last();
        var back=m[4].Conditions.Last();
        var first=m[4].Conditions[0];
        first.TargetState=9;
        bool ash=role==1;
        // Native first choice caches the selection, later conditions read register seven.
        m[2].EntryCommands=[new ESD.CommandCall(1,19,Number(1),Number(msg+30),Number(-1))];
        m[2].Conditions[0].TargetState=3;
        m[4].Conditions=[first];
        void Select(int state,int tier)
        {
            m[state].EntryCommands=[TalkFlag(ashRequest,ash && tier>0?1:0),TalkFlag(pickArena+tier),TalkFlag(yes)];
            m[state].Conditions=[new ESD.Condition(24,[0x41,0xA1])];
        }
        Select(9,0);
        int[] targets=[5,6,10,11,12,13,14];
        if(role>=0) for(int t=1;t<stageCount;t++)
        {
            byte[] visible=[0x4F,0x82,..BitConverter.GetBytes(Access(t,ash)),0x85,0x41,0x95,0xA1];
            m[2].EntryCommands.Add(new ESD.CommandCall(5,19,visible,Number(t+1),Number(msg+(ash?80:30)+t),Number(-1)));
            m[4].Conditions.Add(new ESD.Condition(targets[t-1],[0xAF,B(0x41+t),0x95,0xA1]));
            Select(targets[t-1],t);
        }
        // Keep selection ID 1 for the native result cache, but put the optional
        // courtyard replay below the guide's own destinations.
        if(role>=0)
        {
            var replay=m[2].EntryCommands[0];
            m[2].EntryCommands.RemoveAt(0);
            m[2].EntryCommands.Add(replay);
        }
        m[2].EntryCommands.Add(leave);
        m[4].Conditions.Add(back);
        if(role<0) AddHeraldGreeting(e);
    }
    static void Vendors()
    {
        RemoveEmptyGraceChoice();
        var archive = BND4.Read(Get(talkPath));
        var source = archive.Files.Single(x => x.Name.Contains("600001110"));
        Directory.CreateDirectory(Path.GetDirectoryName(target + talkPath));
        VictoryDialogue(source);
        for (int j = -1; j < vendorCount+2; j++)
        {
            int tid = 690001110 + j * 1000000;
            var e = ESD.Read(source.Bytes);
            e.Name = "t" + tid;
            var machine = e.StateGroups[2147483644];
            if (j == -1 || j>=vendorCount)
                GuideMenu(e,j==-1?-1:j-vendorCount);
            else
            {
                machine[0].Conditions[0].TargetState = 9;
                machine[9].EntryCommands.Clear();
                machine[9].EntryCommands.Add(new ESD.CommandCall(1, 22, Number(merchant + j * shopRange), Number(merchant + j * shopRange + shopRange - 1)));
                machine[9].Conditions[0].TargetState = 24;
                if (j == 1) AddRebirth(e);
            }
            e.StateGroups[2147483647][2].EntryCommands[0].Arguments[0] = Number(button + 1 + j);
            var name = source.Name.Replace("600001110", tid.ToString());
            archive.Files.Add(new BinderFile(source.Flags, archive.Files.Max(x => x.ID) + 1, name, e.Write()));
        }
        Directory.CreateDirectory(Path.GetDirectoryName(target + talkPath));
        archive.Write(target + talkPath);
        var b = BND4.Read(target + talkPath);
        foreach (var f in b.Files.TakeLast(vendorCount+2).Take(vendorCount))
        {
            var x = ESD.Read(f.Bytes).StateGroups[2147483644][9].EntryCommands.Single();
            if (x.CommandID != 22)
                throw new Exception("Shop command");
            WriteLine("OK " + Path.GetFileName(f.Name) + " " + BitConverter.ToInt32(x.Arguments[0], 1));
        }
    }
    static void AddRebirth(ESD talk)
    {
        var m = talk.StateGroups[2147483644];
        ESD.Condition Go(int target, string expr = "41A1") => new ESD.Condition(target, Convert.FromHexString(expr));
        byte[] available = [0x4F, 0x82, .. BitConverter.GetBytes(Top(2)), 0x85, 0x41, 0x95, 0xA1];
        m[0].Conditions = [new ESD.Condition(8, available), Go(9)];
        m[2].EntryCommands = [
            new ESD.CommandCall(1, 19, Number(1), Number(msg + 40), Number(-1)),
            new ESD.CommandCall(1, 19, Number(2), Number(22000000), Number(-1)),
            m[15].EntryCommands.Last()];
        m[2].Conditions = [Go(3)];
        var shop = m[4].Conditions[0];
        shop.TargetState = 9;
        m[4].Conditions = [shop, Go(5, "AF4295A1"), m[4].Conditions.Last()];

        // Check inventory, ask for confirmation, then wait for the native rebirth screen.
        m[5].Conditions = [Go(10, "6F4382F91F000044414089A64195A1"), Go(11)];
        m[10].EntryCommands = [new ESD.CommandCall(1, 17, Number(8), Number(22001000), Number(3), Number(4), Number(2))];
        m[10].Conditions = [Go(12, dialogClosed)];
        m[11].EntryCommands = [new ESD.CommandCall(1, 17, Number(7), Number(22001002), Number(1), Number(0), Number(1))];
        m[11].Conditions = [Go(24, dialogClosed)];
        m[12].Conditions = [Go(13, "5684A64195A1"), Go(24)];
        m[13].EntryCommands = [
            new ESD.CommandCall(1, 103, Number(-1), Number(10000), Number(-1), Number(-1)),
            new ESD.CommandCall(1, 113), new ESD.CommandCall(1, 35)];
        m[13].Conditions = [Go(14, "826600000084A64194B7826B000000821027000085A6419598A1")];
        m[14].EntryCommands.Clear();
        m[14].Conditions = [Go(15, "7B534086A64195A67A4085A64095984095A1")];
        // Only a committed rebirth consumes the tear.
        m[15].EntryCommands.Clear();
        m[15].Conditions = [Go(16, "5C4285A64195A1"), Go(24)];
        m[16].EntryCommands = [new ESD.CommandCall(1, 52, Number(3), Number(8185), Number(-1))];
        m[16].Conditions = [Go(24)];
    }
    const string titleVersion = "Great Battle 0.28";
    static void Localize(bool ru, string suffix = "")
    {
        foreach (var file in new[] { "menu", "item" })
        {
            string path = $"msg/{(ru ? "rusru" : "engus")}/{file}{suffix}.msgbnd.dcx";
            var b = BND4.Read(Get(path));
            if (file == "menu")
            {
                var title = b.Files.Single(x => x.ID == 200);
                var strings = FMG.Read(title.Bytes);
                foreach (int key in new[] { 401001, 401002 })
                {
                    var line = strings.Entries.Single(x => x.ID == key);
                    line.Text = titleVersion + "   ·   " + line.Text;
                }
                title.Bytes = strings.Write();
            }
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
                    Add(msg + 41, ru ? "Оружейник · Оружие и броня" : "Armorer · Arms and armor");
                    Add(msg + 42, ru ? "Хранитель праха · Пепел и духи" : "Ash Keeper · Arts and spirits");
                    Add(msg + 43, ru ? "Коллекционер · Оружие боссов" : "Collector · Boss weapons");
                    Add(msg + 44, ru ? "Наставник · Заклинания" : "Tutor · Spells and catalysts");
                    Add(msg + 45, ru ? "Ювелир · Талисманы" : "Jeweler · Talismans");
                    Add(msg + 47, ru ? "Хранитель памяти · Путь памяти" : "Keeper of Memory · Path of Memory");
                    Add(msg + 48, ru ? "Вестник пепла · Путь пепла" : "Ash Envoy · Path of Ash");
                    Add(msg + 46, ru ? "Торговец · Расходники и камни" : "Merchant · Supplies and stones");
                }
                if (id == 33)
                {
                    for (int i = 0; i < heraldLines.Length; i++)
                        Add(heraldText + i, ru ? heraldLines[i].Ru : heraldLines[i].En);
                    for(int i=0;i<victoryLines.Length;i++)
                        Add(msg+74+i,ru? victoryLines[i].Ru : victoryLines[i].En);
                    for(int t=1;t<stageCount;t++)
                        Add(msg+80+t,ru?$"{t}. {ashPath[t].Ru} · 15 волн":$"{t}. {ashPath[t].En} · 15 waves");
                    Add(msg + 40, ru ? "Купить предметы" : "Purchase items");
                    Add(msg + 8, ru ? "Забег с последней открытой арены" : "Run from highest unlocked arena");
                }
                if (id == 34)
                {
                    Add(msg+77,ru?"Глашатай ждёт у места прибытия. Поговори с ним.":"Speak to the Herald where you arrived.");
                    foreach(var d in ashPath.Skip(1))
                    for(int w=1;w<=15;w++)
                        Add(WaveKey(d,w),ru?$"{d.Ru}   ·   Волна {w} / 15":$"{d.En}   ·   Wave {w} / 15");
                    Add(msg + 66, ru ? "Ожидание группы на арене · до 90 секунд" : "Waiting for the party to arrive · up to 90 seconds");
                    Add(msg + 67, ru ? "Группа не собралась. Возвращение за Круглый стол без поражения" : "Party incomplete. Returning to Roundtable Hold without a defeat");
                    Add(msg + 60, ru ? "Ты возомнил себя богом, Так покажи на что способен" : "You fancy yourself a god. Show me what you can do.");
                    Add(msg + 61, ru ? "Ты реально достиг сил превосходящие силы богов" : "You truly have attained power beyond that of the gods.");
                    Add(msg + 62, ru ? "GREAT BATTLE\nЗа пределами божественного" : "GREAT BATTLE\nBeyond Divinity");
                    Add(msg + 63, ru ? "Автор модификации\nlNoSleepl" : "Mod by\nlNoSleepl");
                    Add(msg + 64, ru ? "Мир и персонажи ELDEN RING\nFromSoftware" : "World and characters of ELDEN RING\nFromSoftware");
                    Add(msg + 65, ru ? "Конец\nСпасибо за игру" : "The End\nThank you for playing");
                    Add(msg + 23, ru ? "Арена пройдена. Возвращение в Круглый стол" : "Arena cleared. Returning to Roundtable Hold");
                    Add(msg + 7, ru ? "Переход через 3 секунды. Отойдите для отмены." : "Travel in 3 seconds. Step away to cancel.");
                    Add(msg + 20, ru ? "Открыты Оружейник, Наставник и Торговец" : "Armorer, Tutor and Merchant unlocked");
                    Add(msg + 21, ru ? "Открыты Коллекционер и кузнец Хью" : "Collector and Hewg unlocked");
                    Add(msg + 22, ru ? "Открыты Хранитель праха и Ювелир" : "Ash Keeper and Jeweler unlocked");
                    Add(msg + 3, ru ? "Благодать в центре стола  |  Выбор арены у Глашатая" : "Grace at the table  |  Speak to the Herald to fight");
                    Add(msg + 4, ru ? "Последняя арена пути пройдена. Возвращение за Круглый стол." : "Path complete. Returning to Roundtable Hold.");
                    Add(msg + 5, ru ? "Арена пройдена. Следующая арена открыта!" : "Arena cleared. Next arena unlocked!");
                    Add(msg + 6, ru ? "Ни одной волны не пройдено." : "No waves cleared.");
                }
                for (int t = 0; t < stageCount; t++)
                {
                    var a = stages[t];
                    if (id == 33)
                        Add(msg + 30 + t, ru ? (t==0?"Двор Лоретты · 15 волн":$"{t}. {a.Ru} · 15 волн") : (t==0?"Royal Moongazing Grounds · 15 waves":$"{t}. {a.En} · 15 waves"));
                    if (id == 34)
                        Add(msg + 10 + t, ru ? $"Великая битва ждёт тебя, Погасший.\n{t + 1} / 8  ·  {a.Ru}\nВступить в бой с первой волны?" : $"The Great Battle awaits, Tarnished.\n{t + 1} / 8  ·  {a.En}\nBegin at wave one?");
                    for (int w = 1; w <= 15; w++)
                    {
                        int key = msg + 100 + t * 20 + w;
                        var u = pool[a.Waves[w - 1][0]];
                        if (id == 34)
                            Add(msg + 300 + t * 20 + w, ru ? $"Итоги забега  ·  Ступень {t + 1}  ·  {w} / 15   |   Награды в инвентаре" : $"Run rewards received  ·  Tier {t + 1}  ·  {w} / 15");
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
            if (file == "menu")
            {
                var lines = FMG.Read(check.Files.Single(x => x.ID == 200).Bytes).Entries;
                Check(lines.Count(x => (x.ID is 401001 or 401002) && x.Text.StartsWith(titleVersion)) == 2, "Title version " + path);
            }
            int count = check.Files.Where(x => x.ID == 18 || x.ID == 32 || x.ID == 33 || x.ID == 34).Sum(x => FMG.Read(x.Bytes).Entries.Count(e => e.ID >= msg && e.ID < msg + 660));
            if (count != (file == "menu" ? 282 + heraldLines.Length + 3 + victoryLines.Length + lastStage * 16 : 24))
                throw new Exception("Locale " + path + " " + count);
            WriteLine($"OK {path} {count}");
        }
    }
}
