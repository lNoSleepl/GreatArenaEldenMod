using System.Text.Json;
using SoulsFormats;
using static System.Console;
using Event = SoulsFormats.EMEVD.Event;
partial class Program
{
    static void Check(bool ok, string text)
    {
        if (!ok)
            throw new Exception(text);
    }
    static int Int(byte[] a, int offset = 0) => BitConverter.ToInt32(a, offset);
    static EMEVD Built(string name) => EMEVD.Read(target + evPath(name));
    static void CheckBossBars(Event e, int[] group)
    {
        for (short bar = 0; bar < group.Length; bar++)
        foreach (byte visible in new byte[] { 0, 1 })
            Check(e.Instructions.Count(i => i.Bank == 2003 && i.ID == 11 && i.ArgData[0] == visible
                && Int(i.ArgData,4) == group[bar] && BitConverter.ToInt16(i.ArgData,8) == bar) == 1, "Boss bar slot");
    }
    static void CheckBellReceipt(Event repair)
    {
        var code=repair.Instructions;
        int give=code.FindIndex(i=>i.Bank==2003 && i.ID==4 && Int(i.ArgData)==lot+9001);
        bool HasBell(int j,int group)=>code[j].Bank==3 && code[j].ID==16 && code[j].ArgData[0]==group &&
            code[j].ArgData[1]==3 && Int(code[j].ArgData,4)==bellItem && code[j].ArgData[8]==1;
        Check(give>=2 && give+2<code.Count && HasBell(give-2,1) &&
            code[give-1].Bank==1000 && code[give-1].ID==1 && code[give-1].ArgData.Take(3).SequenceEqual(new byte[]{1,1,1}) &&
            HasBell(give+1,0) && code[give+2].Bank==2003 && code[give+2].ID==66 &&
            Int(code[give+2].ArgData,4)==bellReceived && code[give+2].ArgData[8]==1,"Missing bell ownership or receipt");
    }
    static void CheckLevelCost(BND4 archive)
    {
        var curve=Table("CalcCorrectGraph",archive).Rows.Single(r=>r.ID==200);
        float Value(string field)=>Convert.ToSingle(curve[field].Value);
        Check(Value("init_inclination_soul")==0.06f && Value("adjustment_value")==0.6f &&
            Value("boundry_inclination_soul")==0.012f && Value("boundry_value")==92f,"Level cost curve");
    }
    static void CheckDeathFade(BND4 archive,bool hard)
    {
        var menu=Table("MenuCommonParam",archive).Rows.Single(r=>r.ID==0);
        Check(Convert.ToSingle(menu["soloPlayDeath_ToFadeOutTime"].Value)==(hard?originalDeathFade:soloDeathFade) &&
            Convert.ToSingle(menu["partyGhostDeath_ToFadeOutTime"].Value)==3.3f,"Death fade timings");
    }
    static void Verify()
    {
        var layout = JsonDocument.Parse(File.ReadAllText(sb + "EMEVD/Layouts/ER.json"));
        var sizes = layout.RootElement.GetProperty("Classes").EnumerateArray().SelectMany(b => b.GetProperty("Instructions").EnumerateArray().Select(i => (b: b.GetProperty("Bank").GetInt32(), n: i.GetProperty("ID").GetInt32(), sizes: i.GetProperty("Lengths").EnumerateArray().Select(l => l.GetInt32()).ToArray()))).ToDictionary(x => (x.b, x.n), x => x.sizes);
        int count = 0;
        void Inspect(Event e, int? first = null)
        {
            var list = first.HasValue ? e.Instructions.Take(first.Value).ToList() : e.Instructions;
            foreach (var i in list)
            {
                Check(sizes.TryGetValue((i.Bank, i.ID), out var allowed) && allowed.Contains(i.ArgData.Length), $"Length {i.Bank}[{i.ID}] = {i.ArgData.Length}");
                if (i.Bank == 1003 && i.ID == 101)
                    Check(e.Instructions.Count(x => x.Bank == 1014 && x.ID == i.ArgData[0]) == 1, "Branch label");
                count++;
            }
        }
        var n = Built(hub);
        var lobby = n.Events.Single(e => e.ID == launchArena);
        Inspect(lobby);
        Inspect(n.Events.Single(e => e.ID == settleRun));
        Inspect(n.Events.Single(e => e.ID == balconyExit));
        Inspect(n.Events.Single(e => e.ID == returnFromLanding));
        Inspect(n.Events.Single(e => e.ID == returnFromHall));
        Inspect(n.Events.Single(e => e.ID == enterHub));
        Inspect(Built(chapel).Events.Single(e => e.ID == 10012609));
        var param = SFUtil.DecryptERRegulation(target + "regulation.bin");
        CheckControls(param);
        CheckDeathFade(param,false);
        CheckLevelCost(param);
        CheckFireGoods(param);
        CheckFireEvent(n);
        Check(Table("TutorialParam",param).Rows.All(r=>Convert.ToInt32(r["triggerType"].Value)==0 &&
            Convert.ToInt32(r["unlockEventFlagId"].Value)==FlagRegistry.Start("ui.tutorials")),"Base tutorial popups");
        var classes = Table("CharaInitParam", param).Rows.ToDictionary(x => x.ID);
        for (int id = 3000; id <= 3009; id++)
        {
            var origin = classes[id];
            Check(Convert.ToInt32(origin["soulLv"].Value) == 1, $"Starting level {id}");
            foreach (string stat in new[] { "baseVit", "baseWil", "baseEnd", "baseStr", "baseDex", "baseMag", "baseFai", "baseLuc" })
                Check(Convert.ToInt32(origin[stat].Value) == 10, $"Starting {stat} for {id}");
        }
        VerifyStory(target,param);
        var npc = Table("NpcParam", param).Rows.ToDictionary(x => x.ID);
        var items = Table("ItemLotParam_map", param).Rows.ToDictionary(x => x.ID);
        Check(!items.ContainsKey(pumpkinLot) && relics.All(r=>!items.ContainsKey(r.LotId)),"Hardcore trophy in normal loot");
        var repair=n.Events.Single(e=>e.ID==bellEvent);
        Inspect(repair);
        var vanillaBell=items[103900];
        Check(Convert.ToInt32(vanillaBell["lotItemId01"].Value)==bellItem &&
            Convert.ToInt32(vanillaBell["getItemFlagId"].Value)==bellReceived &&
            Convert.ToInt32(items[lot+9001]["lotItemId01"].Value)==bellItem,"Spirit bell lot");
        CheckBellReceipt(repair);
        var monuments=Table("BuddyStoneParam",param).Rows.ToDictionary(x=>x.ID);
        var mobs = 0;
        var bcount = 0;
        int scenarios = 0;
        foreach (var (t,d) in Battles())
        {
            var a = MSBE.Read(target + mapPath(d.Map));
            var s = Built(d.Map);
            var zero = s.Events.Single(e => e.ID == 0);
            CheckFireEvent(s,d);
            CheckColosseumMap(s,a,d);
            CheckAshSpawns(s,a,d);
            int stone=Stone(d), area=stone+2000;
            int Binding(string key)=>Convert.ToInt32(monuments[stone][key].Value);
            Check(Binding("talkChrEntityId")==stone && Binding("overwriteActivateRegionEntityId")==area &&
                Binding("summonedEventFlagId")==area && Binding("eliminateTargetEntityId")==SpiritTargets(d) &&
                a.Parts.Enemies.Single(x=>x.EntityID==stone).TalkID==2000 &&
                a.Regions.Others.Single(x=>x.EntityID==area).Position==d.Start &&
                !zero.Instructions.Any(i=>i.Bank==2004 && i.ID==5 && Int(i.ArgData)==stone && i.ArgData[4]==0) &&
                n.Events.Single(e=>e.ID==enterHub).Instructions.Any(i=>i.Bank==2003 && i.ID==66 &&
                    Int(i.ArgData,4)==area && i.ArgData[8]==0),"Spirit summon zone "+d.Id);
            Inspect(zero, zero.Instructions.FindIndex(i => i.Bank == 1014 && i.ID == 19) + 1);
            var e = s.Events.Single(x => x.ID == d.Base + ArenaOffset.Battle);
            Inspect(e);
            if(t==0){
                var heraldNpc=a.Parts.Enemies.Single(x=>x.EntityID==courtHerald);
                Check(heraldNpc.TalkID==fieldTalk && heraldNpc.CollisionPartName==a.Parts.Enemies.Single(x=>x.EntityID==d.Anchor).CollisionPartName,"Court actor");
                int show=e.Instructions.FindIndex(i=>i.Bank==2004 && i.ID==5 && Int(i.ArgData)==courtHerald && i.ArgData[4]==1);
                int talk=e.Instructions.FindIndex(i=>i.Bank==3 && i.ID==0 && Int(i.ArgData,4)==leaveCourt);
                Check(show>e.Instructions.FindIndex(i=>i.Bank==2003 && i.ID==66 && Int(i.ArgData,4)==cleared+14) && talk>show
                    && e.Instructions.FindIndex(i=>i.Bank==2003 && i.ID==14)>talk,"Court waits for player");
            }
            Inspect(s.Events.Single(x => x.ID == d.Base + ArenaOffset.Watch));
            var warp = lobby.Instructions.Single(i => i.Bank == 2003 && i.ID == 14 && Int(i.ArgData, 4) == d.Base + ArenaOffset.PlayerEntry);
            Check(a.Parts.Players.Count(p => p.EntityID == Int(warp.ArgData, 4)) == 1, "Warp target");
            Check(warp.ArgData.Take(4).SequenceEqual(d.Map[1..].Split('_').Select(byte.Parse)), "Map bytes");
            Check(!e.Instructions.Any(i => (i.Bank == 2003 && i.ID == 4) || (i.Bank == 2004 && i.ID == 47)), "Unwanted in-wave reward or heal");
            var seq = new List<int>();
            for (int w = 1; w <= 15; w++)
            {
                var move = s.Events.Single(x => x.ID == d.Base + ArenaOffset.Position + w);
                Inspect(move);
                Check(zero.Instructions.Count(i => i.Bank == 2000 && i.ID == 0 && Int(i.ArgData, 4) == move.ID) == 1, "Position event");
                Check(e.Instructions.Any(i => i.Bank == 2003 && i.ID == 66 && Int(i.ArgData, 4) == spawnSignal + w - 1), "Trigger");
                var group = move.Instructions.Where(i => i.Bank == 2004 && i.ID == 5 && i.ArgData[4] == 1).Select(i => Int(i.ArgData)).ToArray();
                Check(group.Length == d.Waves[w - 1].Length + (w % 5 == 0 ? 0 : 2), "Group size");
                if (w % 5 != 0)
                {
                    var swap = d.Variants[w-1].Choices;
                    int slot = Slot(d,w);
                    var codes = new[] { d.Waves[w-1][slot], swap[0], swap[1] };
                    Check(codes.Distinct().Count() == 3 && codes.All(c => d.Waves.Where((_,i) => i%5 != 4).Any(row => row.Contains(c))), "Theme and variety");
                    var alternatives = Enumerable.Range(0,3).Select(v => a.Parts.Enemies.Single(x => x.EntityID == Selected(d,w,v)[slot])).ToArray();
                    Check(alternatives.Select(x => Convert.ToInt32(npc[x.NPCParamID]["hp"].Value)).Distinct().Count() == 1, "Variant health");
                    for (int v = 0; v < 3; v++)
                        Check(alternatives[v].ModelName == $"c{pool[codes[v]].Param/10000:D4}" && alternatives[v].ThinkParamID >= thinkBase, "Variant identity");
                }
                if (w % 5 == 0)
                {
                    var leaders = group.Take(BossCount(d,w)).ToArray();
                    CheckBossBars(e, leaders);
                    Check(!e.Instructions.Any(i=>i.Bank==2003 && i.ID==11 && group.Skip(leaders.Length).Contains(Int(i.ArgData,4))), "Escort boss bar");
                    bcount += leaders.Length;
                }
                seq.AddRange(group);
                Check(group.All(id=>a.Parts.Enemies.Single(n=>n.EntityID==id).EntityGroupIDs.Contains((uint)SpiritTargets(d))),"Spirit targets "+d.Id);
                ValidateMoves(a, move, d, w, group);
            }
            var ids = seq.ToArray();
            Check(ids.Distinct().Count() == d.Waves.Sum(x => x.Length) + 24, "Duplicates");
            foreach (int id in ids)
            {
                var m = a.Parts.Enemies.Single(x => x.EntityID == id);
                Check(Convert.ToInt32(npc[m.NPCParamID]["getSoul"].Value) == 0 && Convert.ToInt32(npc[m.NPCParamID]["estusFlaskRecoveryParamId"].Value) == -1, "NPC payouts");
                Check(npc.ContainsKey(m.NPCParamID) && a.Models.Enemies.Any(x => x.Name == m.ModelName), "Unknown NPC");
                Check(e.Instructions.Count(i => i.Bank == 4 && i.ID == 0 && Int(i.ArgData, 4) == id) == 1, "Kill gate");
                mobs++;
            }
            for (int pick = 0; pick < 3; pick++)
            foreach (bool single in new[] { false, true })
            for (int from = 0; from <= 15; from++)
            {
                var flags = new HashSet<int> { active + t };
                if (single) flags.Add(singleArena);
                for (int w = 0; w < from; w++)
                    flags.Add(cleared + w);
                var got = new List<int>();
                int targetId = 0;
                var guards = new List<int>();
                var awake = new List<int>();
                int spawned = 0;
                for (int j = 0; j < e.Instructions.Count; j++)
                {
                    var i = e.Instructions[j];
                    var arg = i.ArgData;
                    switch ((i.Bank, i.ID))
                    {
                        case (1000, 4):
                            j = e.Instructions.Count;
                            break;
                        case (1000, 103):
                            j = e.Instructions.FindIndex(x => x.Bank == 1014 && x.ID == arg[0]);
                            break;
                        case (1003, 101):
                            if (flags.Contains(Int(arg, 4)) == (arg[1] == 1))
                                j = e.Instructions.FindIndex(x => x.Bank == 1014 && x.ID == arg[0]);
                            break;
                        case (1003, 1):
                            if (flags.Contains(Int(arg,4)) == (arg[1] == 1)) j += arg[0];
                            break;
                        case (2004, 1):
                            if (arg[4] == 1) awake.Add(Int(arg));
                            break;
                        case (2003, 66):
                            int flag = Int(arg, 4);
                            if (flag >= spawnSignal && flag < spawnSignal + 15 && arg[8] == 1)
                            {
                                int wave = flag - spawnSignal + 1;
                                if (wave % 5 != 0) flags.Add(Choice(wave) + pick);
                                spawned = d.Waves[wave - 1].Length;
                            }
                            if (flag >= lastWave && flag < lastWave + 15 && arg[8] == 1)
                            {
                                int key = PartialLot(t, flag - lastWave + 1);
                                Check(items.ContainsKey(key), "Reward lot");
                                int w = from + got.Count + 1;
                                var expected = Selected(d,w,w % 5 == 0 ? 0 : pick);
                                Check(spawned == guards.Count && guards.SequenceEqual(expected) && awake.SequenceEqual(expected), "Wave activation and kill gate");
                                got.Add(key);
                                spawned = 0; guards.Clear(); awake.Clear();
                            }
                            if (arg[8] == 1)
                                flags.Add(Int(arg, 4));
                            else
                                flags.Remove(Int(arg, 4));
                            break;
                        case (2003, 22):
                            flags.RemoveWhere(x => x >= Int(arg) && x <= Int(arg, 4));
                            break;
                        case (2004, 5):
                            if (arg[4] == 1)
                                spawned++;
                            break;
                        case (4, 0):
                            if (Int(arg, 4) != 10000)
                                guards.Add(Int(arg,4));
                            break;
                        case (2003, 4):
                            throw new Exception("Early payment");
                        case (2003, 14):
                            targetId = Int(arg, 4);
                            Check(flags.Contains(t == lastStage ? won : Top(t + 1)), $"Unlock before warp tier={t} from={from}");
                            break;
                    }
                }
                Check(got.SequenceEqual(Enumerable.Range(from + 1, 15 - from).Select(w => lot + t * 1000 + w * 10)), "Replay");
                Check(flags.Contains(finalClear) && (t == 0 || flags.Contains(Access(t+1,d.AshTier>0))), "Return receipt and path");
                Check(targetId == homePlayer, "Return to hub");
                if(t>0) Check(!flags.Contains(Access(t+1,d.AshTier==0)), "Cross-path unlock");
                scenarios++;
            }
        }
        CheckRuneTrials(target,param,false,false);
        TestSettlement(n, items);
        WriteLine($"VERIFIED {count} instruction layouts, {mobs} enemies, {bcount} boss bars, {scenarios} checkpoint paths (assuming victory).");
    }
}
