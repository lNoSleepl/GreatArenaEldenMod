using SoulsFormats;
using static System.Console;
partial class Program
{
    static byte[] Number(int x) => [0x82, .. BitConverter.GetBytes(x), 0xA1];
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
    const string dialogClosed = "7A4085A64095A1";

    static void AddGreeting(ESD talk,int met,int textId,int pages)
    {
        var m = talk.StateGroups[2147483644];
        const int first = 30;
        // Branch after the native talk setup, before the menu clears its list.
        byte[] alreadyMet = [0x4F, 0x82, .. BitConverter.GetBytes(met), 0x85, 0x41, 0x95, 0xA1];
        m[8].Conditions = [new ESD.Condition(1, alreadyMet), new ESD.Condition(first, [0x41, 0xA1])];
        for (int i = 0; i < pages; i++)
        {
            m.Add(first + i, new ESD.State {
                EntryCommands = [new ESD.CommandCall(1, 17, Number(7), Number(textId + i), Number(1), Number(0), Number(1))],
                Conditions = [new ESD.Condition(first + i + 1, Convert.FromHexString(dialogClosed))]
            });
        }
        // An interrupted conversation can be retried. Never set an arena request here.
        m.Add(first + pages, new ESD.State {
            EntryCommands = [new ESD.CommandCall(1, 11, Number(met), [0x41, 0xA1])],
            Conditions = [new ESD.Condition(1, [0x41, 0xA1])]
        });
    }
    static ESD.CommandCall TalkFlag(int id,int value=1)=>new(1,11,Number(id),Number(value));
    static void VictoryDialogue(BinderFile source)
    {
        var field=BND4.Read(Get(fieldArchive));
        var e=ESD.Read(source.Bytes);
        e.Name="t"+fieldTalk;
        var m=e.StateGroups[2147483644];
        byte[] cursed=[0x4F,0x82,..BitConverter.GetBytes(trial),0x85,0x41,0x95,0xA1];
        m[8].Conditions=[new ESD.Condition(34,cursed),new ESD.Condition(30,[0x41,0xA1])];
        m.Add(34,new ESD.State {
            EntryCommands=[new ESD.CommandCall(1,17,Number(7),Number(darkLine),Number(1),Number(0),Number(1))],
            Conditions=[new ESD.Condition(33,Convert.FromHexString(dialogClosed))]
        });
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
        bool ash=role==1;
        // Native first choice caches the selection, later conditions read register seven.
        m[2].EntryCommands=[];
        m[2].Conditions[0].TargetState=3;
        m[4].Conditions=[];
        void Select(int state,int tier)
        {
            m[state].EntryCommands=[TalkFlag(ashRequest,ash && tier>0?1:0),TalkFlag(pickArena+tier),TalkFlag(yes)];
            m[state].Conditions=[new ESD.Condition(24,[0x41,0xA1])];
        }
        if(role<0)
        {
            first.TargetState=9;
            m[2].EntryCommands.Add(new ESD.CommandCall(1,19,Number(1),Number(msg+30),Number(-1)));
            m[4].Conditions.Add(first);
            Select(9,0);
        }
        else
        {
            int[] targets=[5,6,10,11,12,13,14];
            for(int t=1;t<stageCount;t++)
            {
                int target=targets[t-1];
                byte[] visible=[0x4F,0x82,..BitConverter.GetBytes(Access(t,ash)),0x85,0x41,0x95,0xA1];
                m[2].EntryCommands.Add(new ESD.CommandCall(5,19,visible,Number(t),Number(msg+(ash?80:30)+t),Number(-1)));
                if(t==1) { first.TargetState=target; m[4].Conditions.Add(first); }
                else m[4].Conditions.Add(new ESD.Condition(target,[0xAF,B(0x40+t),0x95,0xA1]));
                Select(target,t);
            }
        }
        m[2].EntryCommands.Add(leave);
        m[4].Conditions.Add(back);
        if(role>=0) GuideGreeting(e,ash);
        if(role==-1) AddGreeting(e,heraldMet,heraldText,heraldLines.Length);
        if(role==-2) AddGreeting(e,strangerMet,strangerGreeting,1);
    }
    const int retryText=msg+95;
    static void StrangerRetry(ESD e)
    {
        var m=e.StateGroups[2147483644];
        m[8].Conditions.Insert(0,new ESD.Condition(32,[0x4F,0x82,..BitConverter.GetBytes(retryLinePending),0x85,0x41,0x95,0xA1]));
        m.Add(32,new ESD.State{
            EntryCommands=[new ESD.CommandCall(1,17,Number(7),Number(retryText),Number(1),Number(0),Number(1))],
            Conditions=[new ESD.Condition(33,Convert.FromHexString(dialogClosed))]});
        m.Add(33,new ESD.State{
            EntryCommands=[TalkFlag(retryLinePending,0),TalkFlag(strangerMet)],
            Conditions=[new ESD.Condition(1,[0x41,0xA1])]});
    }
    static void StrangerDialogue(BND4 archive,BinderFile source)
    {
        var e=ESD.Read(source.Bytes);
        e.Name="t"+strangerTalk;
        GuideMenu(e,-2);
        StrangerRetry(e);
        StrangerVictory(e);
        e.StateGroups[2147483647][2].EntryCommands[0].Arguments[0]=Number(strangerButton);
        var name=source.Name.Replace("600001110",strangerTalk.ToString());
        Check(!archive.Files.Any(f=>f.Name==name),"Stranger dialogue collision");
        archive.Files.Add(new BinderFile(source.Flags,archive.Files.Max(f=>f.ID)+1,name,e.Write()));
    }
    static void GuardDialogue(ESD talk)
    {
        var m=talk.StateGroups[2147483644];
        static ESD.Condition Won(int flag,int next) =>
            new(next,[0x4F,0x82,..BitConverter.GetBytes(flag),0x85,0x41,0x95,0xA1]);
        static ESD.Condition GoTo(int next) => new(next,[0x41,0xA1]);
        // The Court plus two distinct clears on either path, or one on each.
        m[8].Conditions=[Won(Top(1),31),GoTo(30)];
        m[31]=new ESD.State { Conditions=[Won(Access(3,false),35),Won(Access(3,true),35),
            Won(Access(2,false),32),GoTo(30)] };
        m[32]=new ESD.State { Conditions=[Won(Access(2,true),35),GoTo(30)] };
        m[35]=new ESD.State { Conditions=[Won(darkPath,36),GoTo(33)] };
        m[36]=new ESD.State {
            EntryCommands=[new ESD.CommandCall(1,17,Number(7),Number(inquisitionText),Number(1),Number(0),Number(1))],
            Conditions=[new ESD.Condition(34,Convert.FromHexString(dialogClosed))]
        };
        m[33]=new ESD.State {
            EntryCommands=[new ESD.CommandCall(1,17,Number(7),Number(msg+79),Number(1),Number(0),Number(1))],
            Conditions=[new ESD.Condition(34,Convert.FromHexString(dialogClosed))]
        };
        m[34]=new ESD.State { EntryCommands=[TalkFlag(balconyOpen)],Conditions=[GoTo(24)] };
    }
    static void Vendors()
    {
        RemoveEmptyGraceChoice();
        var archive = BND4.Read(Get(talkPath));
        var source = archive.Files.Single(x => x.Name.Contains("600001110"));
        Directory.CreateDirectory(Path.GetDirectoryName(target + talkPath));
        VictoryDialogue(source);
        StrangerDialogue(archive,source);
        RuneDialogue(archive);
        PriestDialogue(archive);
        for (int j = -1; j < guardSlot; j++)
        {
            int tid = 690001110 + j * 1000000;
            var e = ESD.Read(source.Bytes);
            e.Name = "t" + tid;
            var machine = e.StateGroups[2147483644];
            if (j + 1 == guardSlot)
            {
                GuardDialogue(e);
                machine.Add(30, new ESD.State {
                    EntryCommands = [new ESD.CommandCall(1, 17, Number(7), Number(msg + 78), Number(1), Number(0), Number(1))],
                    Conditions = [new ESD.Condition(24, Convert.FromHexString(dialogClosed))]
                });
            }
            else if (j == -1 || j>=vendorCount)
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
        foreach (var f in b.Files.TakeLast(guardSlot).Take(vendorCount))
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
    const string titleVersion = "Great Battle 0.38.1";
    static IEnumerable<(int key,string name)> BossNames(bool ru)
    {
        // Use the same wave keys as the solo and party health bars on both paths.
        foreach(var (_,arena) in Battles())
        for(int wave=5;wave<=arena.Waves.Length;wave+=5)
        {
            var boss=pool[arena.Waves[wave-1][0]];
            yield return (WaveKey(arena,wave),ru ? boss.Ru : boss.En);
        }
    }
    static string ArenaChoice(Arena arena,int tier,bool ru)
    {
        var name=ru?arena.Ru:arena.En;
        if(arena.Id=="limgrave_colosseum") name=ru?"Колизей":"Colosseum";
        return $"{Math.Max(1,tier)}. {name}";
    }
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
            foreach (int id in file == "menu" ? new[] { 32, 33, 34 } : new[] { 10, 20, 24, 11, 18, 21, 25 })
            {
                var f = b.Files.Single(x => x.ID == id);
                var fm = FMG.Read(f.Bytes);
                void Add(int key, string value)
                {
                    if (fm.Entries.Any(x => x.ID == key))
                        throw new Exception("Duplicate message " + key);
                    fm.Entries.Add(new FMG.Entry(fm, key, value));
                }
                if(id is 10 or 20 or 24)
                {
                    Add(shadowShard,ShadowText(id,ru));
                    for(int t=1;t<=lastStage;t++) Add(FireItem(t),FireText(id,t,ru));
                }
                HallText(id,ru,Add);
                InquisitionText(id,ru,Add);
                PriestText(id,ru,Add);
                if(id==11) Add(dullBlade,Text("dullBlade",ru));
                if(id==21) Add(dullBlade,Text("dullInfo",ru));
                if(id==25) Add(dullBlade,Text("dullLore",ru));
                if(id==11) Add(doomedKatana,Text("doomedKatana",ru));
                if(id==21) Add(doomedKatana,Text("doomedInfo",ru));
                if(id==25) Add(doomedKatana,Text("doomedLore",ru));
                if(id==11) Add(bloodiedKatana,Text("bloodiedKatana",ru));
                if(id==21) Add(bloodiedKatana,Text("bloodiedInfo",ru));
                if(id==25) Add(bloodiedKatana,Text("bloodiedLore",ru));
                if(id==34) Add(foolText,Text("fool",ru));
                if(id==34) Add(absorbedText,Text("bladeAbsorbed",ru));
                if(id==18)
                {
                    Add(heraldBossName,Text("heraldBoss",ru));
                    Add(spiritName,Text("heraldSpirit",ru));
                    foreach(var (key,name) in BossNames(ru)) Add(key,name);
                }
                RuneText(fm,id,ru);
                if(id==32) Add(strangerName,Text("stranger",ru));
                if(id==33) GuideText(ru,Add);
                if(id==33) Add(strangerGreeting,Text("strangerGreeting",ru));
                if(id==33) Add(retryText,Text("strangerRetry",ru));
                if(id==33) Add(victoryText,Text("strangerVictory",ru));
                if(id==33) Add(spiritName,Text("heraldSpirit",ru));
                if(id==33) Add(darkLine,Text("darkPath",ru));
                if(id==34) Add(bladeWarning,Text("bladeWarning",ru));
                if (id == 32)
                {
                    Add(msg, Text("herald",ru));
                    Add(msg + 41, Text("armorer",ru));
                    Add(msg + 42, Text("keeper",ru));
                    Add(msg + 43, Text("collector",ru));
                    Add(msg + 44, Text("tutor",ru));
                    Add(msg + 45, Text("jeweler",ru));
                    Add(msg + 47, Text("memory",ru));
                    Add(msg + 48, Text("ash",ru));
                    Add(msg + 46, Text("merchant",ru));
                    Add(msg + 49, Text("guard",ru));
                }
                if (id == 33)
                {
                    for (int i = 0; i < heraldLines.Length; i++)
                        Add(heraldText + i, ru ? heraldLines[i].Ru : heraldLines[i].En);
                    for(int i=0;i<victoryLines.Length;i++)
                        Add(msg+74+i,ru? victoryLines[i].Ru : victoryLines[i].En);
                    for(int t=1;t<stageCount;t++)
                        Add(msg+80+t,ArenaChoice(ashPath[t],t,ru));
                    Add(msg + 78, Text("guardWarning",ru));
                    Add(msg + 79, Text("guardFarewell",ru));
                    Add(msg + 40, Text("buy",ru));
                    Add(msg + 8, Text("highest",ru));
                }
                if (id == 34)
                {
                    Add(msg+77, Text("returnToHerald",ru));
                    foreach(var d in ashPath.Skip(1))
                    for(int w=1;w<=15;w++)
                        Add(WaveKey(d,w),ru?$"{d.Ru}   ·   Волна {w} / 15":$"{d.En}   ·   Wave {w} / 15");
                    Add(msg + 66, Text("partyWait",ru));
                    Add(msg + 67, Text("partyMissing",ru));
                    Add(msg + 60, Text("challenge",ru));
                    Add(msg + 61, Text("triumph",ru));
                    Add(msg + 62, Text("title",ru));
                    Add(msg + 63, Text("author",ru));
                    Add(msg + 64, Text("credits",ru));
                    Add(msg + 65, Text("end",ru));
                    Add(msg + 23, Text("clear",ru));
                    Add(msg + 20, Text("unlockBasic",ru));
                    Add(msg + 21, Text("unlockSmith",ru));
                    Add(msg + 22, Text("unlockAshes",ru));
                    Add(msg + 3, Text("welcome",ru));
                    Add(msg + 4, Text("pathComplete",ru));
                    Add(msg + 5, Text("nextArena",ru));
                    Add(msg + 6, Text("noWaves",ru));
                }
                for (int t = 0; t < stageCount; t++)
                {
                    var a = stages[t];
                    if (id == 33)
                        Add(msg + 30 + t,ArenaChoice(a,t,ru));
                    if (id == 34)
                        Add(msg + 10 + t, ru ? $"Великая битва ждёт тебя, Погасший.\n{t + 1} / {stageCount}  ·  {a.Ru}\nВступить в бой с первой волны?" : $"The Great Battle awaits, Tarnished.\n{t + 1} / {stageCount}  ·  {a.En}\nBegin at wave one?");
                    for (int w = 1; w <= 15; w++)
                    {
                        int key = WaveKey(a,w);
                        if (id == 34)
                            Add(msg + 300 + t * 20 + w, ru ? $"Итоги забега  ·  Ступень {t + 1}  ·  {w} / 15   |   Награды в инвентаре" : $"Run rewards received  ·  Tier {t + 1}  ·  {w} / 15");
                        if (id == 34)
                            Add(key, ru ? $"{Chapter(t, w, true)}   ·   Волна {w} / 15" : $"{Chapter(t, w, false)}   ·   Wave {w} / 15");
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
                string ReadText(int fileId,int key) => FMG.Read(check.Files.Single(x=>x.ID==fileId).Bytes).Entries.Single(x=>x.ID==key).Text;
                Check(ReadText(32,msg+49)==Text("guard",ru) && ReadText(33,msg+78)==Text("guardWarning",ru) && ReadText(33,msg+79)==Text("guardFarewell",ru),"Guard localization "+path);
                Check(ReadText(32,strangerName)==Text("stranger",ru) && ReadText(33,strangerGreeting)==Text("strangerGreeting",ru),"Stranger localization "+path);
                var lines = FMG.Read(check.Files.Single(x => x.ID == 200).Bytes).Entries;
                Check(lines.Count(x => (x.ID is 401001 or 401002) && x.Text.StartsWith(titleVersion)) == 2, "Title version " + path);
            }
            else
            {
                foreach(int id in new[]{10,20,24})
                    Check(FMG.Read(check.Files.Single(f=>f.ID==id).Bytes).Entries.Single(e=>e.ID==shadowShard).Text==
                        ShadowText(id,ru),"Shadow text "+path);
                var names=FMG.Read(check.Files.Single(f=>f.ID==18).Bytes).Entries;
                foreach(var (key,name) in BossNames(ru))
                    Check(!string.IsNullOrWhiteSpace(name) && names.Single(e=>e.ID==key).Text==name,
                        $"Boss name {key} in {path}");
            }
            int count = check.Files.Where(x => x.ID == 18 || x.ID == 32 || x.ID == 33 || x.ID == 34).Sum(x => FMG.Read(x.Bytes).Entries.Count(e => e.ID >= msg && e.ID < msg + 660));
            if (count != (file == "menu" ? 284 + heraldLines.Length + 12 + victoryLines.Length + lastStage * 16 : 2 + Battles().Count() * 3))
                throw new Exception("Locale " + path + " " + count);
            WriteLine($"OK {path} {count}");
        }
    }
}
