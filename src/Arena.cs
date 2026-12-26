using System.Numerics;
using SoulsFormats;
using static System.Console;
using Inst = SoulsFormats.EMEVD.Instruction;
using Event = SoulsFormats.EMEVD.Event;
partial class Program
{
    static List<string> waves = new() { "Арена;Название;Зачищено на арене;Тип;Противники;Руна;Всего рун за эту арену;Всего обычных камней;Камни мрака;Шанс за эту волну;Редкое оружие за эту волну;ID врагов;Тема;Этап;Коды;Вдвоём;Втроём;Вчетвером;Дополнительный шанс;Дополнительное оружие;Вариант 2;Вариант 3" };
    static Dictionary<string, (MSBE map, MSBE.Part.Enemy enemy)> sources;
    static void Sources()
    {
        sources = new();
        foreach (var group in pool.GroupBy(p => p.Value.Map))
        {
            var map = Map(group.Key);
            foreach (var (key, unit) in group)
            {
                var enemy = map.Parts.Enemies.FirstOrDefault(e => e.NPCParamID == unit.Param && e.ThinkParamID == unit.Think);
                Check(enemy != null && enemy.ModelName == $"c{unit.Param / 10000:D4}", $"Template {key} on {group.Key}");
                sources.Add(key, (map, enemy));
            }
        }
    }
    static Vector3 Turn(Vector3 direction) => new(0, -MathF.Atan2(direction.X, direction.Z) * 180 / MathF.PI, 0);
    static void Prefix(Event e, Action code)
    {
        var old = e.Instructions.ToList();
        e.Instructions.Clear();
        ev = e;
        code();
        foreach (var p in e.Parameters)
            p.InstructionIndex += e.Instructions.Count;
        e.Instructions.AddRange(old);
    }
    static void UseHoldRespawn(MSBE map)
    {
        // The host and guests bind to tableSpawn before travel. A native
        // Stake of Marika can override that destination after a defeat.
        map.Events.RetryPoints.Clear();
    }
    static void BuildArena(int t,Arena d)
    {
        var a = Map(d.Map);
        UseHoldRespawn(a);
        var s = Script(d.Map);
        int seq = 0;
        var anchor = a.Parts.Enemies.Single(x => x.EntityID == d.Anchor);
        // The only native enemy in Limgrave Colosseum is a summon monument at the gate.
        // Its trigger collision does not represent the fighting floor.
        var floor = d.Id is "limgrave_colosseum" or "caelid_colosseum"
            ? a.Parts.Collisions.Single(c => c.Name == "h001000" && c.HitFilterID == 8).Name
            : anchor.CollisionPartName;
        var start = (MSBE.Part.Player)a.Parts.Players.FirstOrDefault(x => x.EntityID != 0)?.DeepCopy() ?? (MSBE.Part.Player)a.Parts.Players.First().DeepCopy();
        start.InstanceID = 9780;
        start.Name = start.ModelName + "_9780";
        start.EntityID = (uint)(d.Base + ArenaOffset.PlayerEntry);
        start.Position = d.Start;
        start.Rotation = Turn(d.Center - d.Start);
        Array.Clear(start.EntityGroupIDs);
        if (d.Id=="limgrave_colosseum") ClearColosseum(a,s);
        a.Parts.Players.Add(start);
        var points = Ring(d, t);
        AddZones(a, d, t, points);
        Check(!a.Parts.GetEntries().Any(p=>p.EntityID==SpiritTargets(d) || p.EntityGroupIDs.Contains((uint)SpiritTargets(d))) &&
            !a.Regions.GetEntries().Any(r=>r.EntityID==SpiritTargets(d)), "Spirit group collision "+d.Id);
        var allActors = new List<int>();
        List<int[]> groups = new();
        var oldEnemies = a.Parts.Enemies.Where(x => x.EntityID != 0 && (x.EntityID % 1000 >= 800 && x.EntityID % 1000 < 900 || Vector3.Distance(x.Position, d.Center) < 40)).Select(x => (int)x.EntityID).ToList();
        oldEnemies.AddRange(d.Suppress);
        for (int w = 1; w <= 15; w++)
        {
            var group = d.Waves[w - 1];
            List<int> ids = new();
            void AddActor(int i, string unit, int id, int index)
            {

                var (src, template) = sources[unit];
                if (!a.Models.Enemies.Any(x => x.Name == template.ModelName))
                    a.Models.Enemies.Add((MSBE.Model.Enemy)src.Models.Enemies.First(x => x.Name == template.ModelName).DeepCopy());
                var e = (MSBE.Part.Enemy)template.DeepCopy();
                e.EntityID = (uint)id;
                e.InstanceID = 9600 + index;
                e.Name = e.ModelName + "_" + e.InstanceID;
                e.Position = points[(w * 5 + i * 3) % 8];
                e.Rotation = Turn(d.Start - e.Position);
                if (d.Id=="limgrave_colosseum") e.DisplayDataStruct.DisplayGroups[0] |= 1;
                e.CollisionPartName = floor;
                e.WalkRouteName = null;
                e.PlatoonID = 0;
                e.TalkID = 0;
                e.BackupEventAnimID = -1;
                e.ChrActivateCondParamID = 0;
                e.ActivateTimeStartHour = 0;
                e.ActivateTimeStartMinute = 0;
                e.ActivateTimeEndHour = 0;
                e.ActivateTimeEndMinute = 0;
                e.MapStudioLayer = anchor.MapStudioLayer;
                e.GameEditionDisable = 0;
                Array.Clear(e.EntityGroupIDs);
                e.EntityGroupIDs[0] = (uint)SpiritTargets(d);
                Array.Clear(e.SpEffectSetParamID);
                e.ThinkParamID = WaveBrain(template.ThinkParamID);
                e.NPCParamID = EnemyStats(d,t, w, unit, index, group[i]);
                a.Parts.Enemies.Add(e);
                allActors.Add(id);
            }
            for (int i = 0; i < group.Length; i++)
            {
                ids.Add(d.SpawnBase + ArenaOffset.Actors + seq);
                AddActor(i, group[i], ids.Last(), seq++);
            }
            string AlternativeNames(int v)
            {
                if (w % 5 == 0) return "";
                int slot = Slot(d,w);
                string substitute = d.Variants[w-1].Choices[v-1];
                AddActor(slot, substitute, Alternative(d,w,v), 50 + 2 * (w-1) + v);
                return string.Join(" + ", group.Select((c,j) => pool[j == slot ? substitute : c].Ru));
            }
            groups.Add(ids.ToArray());
            if (d.AshTier==0) MakeLot(t, w, PartialLot(t, w));
            if (d.AshTier==0 && w == 15)
                MakeLot(t, w, PriorLot(t));
            waves.Add(string.Join(';', t + 1, d.Ru, w, w == 15 ? "Босс" : w % 5 == 0 ? "Мини-босс" : "Волна", string.Join(" + ", group.Select(c => pool[c].Ru)), titles[3][runes[t]], Amount(w), w / 5, w == 15 ? 1 : 0, OddsText(w), RareName(t, w), string.Join(" ", ids), d.AshTier>0?"Путь пепла":chapters[t][0], d.AshTier>0?d.Ru:Chapter(t, w, true), string.Join("+", group),
                CountAtStart(d, w, 2), CountAtStart(d, w, 3), CountAtStart(d, w, 4), w % 5 == 0 ? $"{bonusOdds/10.0}%" : "", w % 5 == 0 ? titles[0][Bonus(t,w)] : "", AlternativeNames(1), AlternativeNames(2)));
        }
        if(t==0) PlaceCourtHerald(a,anchor,d);
        var zero = s.Events.Single(x => x.ID == 0);
        int combat = d.Base + ArenaOffset.Battle, watch = d.Base + ArenaOffset.Watch;
        var pre = s.Events.FirstOrDefault(x => x.ID == 50);
        if (pre != null)
            Prefix(pre, () => EndIf(active + t));
        if (d.AshTier>0)
        {
            // Hide future waves before map initialization, without moving
            // them off the floor or suppressing streaming on the solo path.
            if (pre==null)
            {
                New(s,50,false);
                Stop();
                pre=ev;
            }
            Prefix(pre,()=>{ foreach(int id in allActors) { Enable(id,0); Brain(id,0); } });
        }
        if (zero.Instructions.Any(x => x.Bank == 1014 && x.ID == 19))
            throw new Exception("Constructor label conflict");
        Prefix(zero, () =>
        {
            foreach (int id in allActors)
            {
                Enable(id, 0);
                Brain(id, 0);
            }
            if(t==0)
            {
                Enable(courtHerald,0); I(2004,29,courtHerald,B(1));
                Enable(heraldEnemy,0); Brain(heraldEnemy,0); I(2004,29,heraldEnemy,B(1));
            }
            Goto(19, active + t, 0);
            foreach (int id in oldEnemies.Distinct())
            {
                Enable(id, 0);
                Brain(id, 0);
            }
            Reset(spawnSignal, spawnSignal + 14);
            for (int w = 1; w <= 15; w++)
                Init(d.Base + ArenaOffset.Position + w);
            Init(d.Base+ArenaOffset.BladeWatcher);
            Init(combat);
            Init(watch);
            Stop();
            Label(19);
            if (d.Id=="limgrave_colosseum") Stop();
        });
        for (int w = 1; w <= 15; w++)
            PositionWave(s, d, w, groups[w - 1]);
        New(s,d.Base+ArenaOffset.BladeWatcher,false);
        BladeWatcher(t,false);
        New(s, watch, false);
        Goto(0, death);
        I(4, 0, (sbyte)0, 10000, B(1), (sbyte)0, 1f);
        Flag(death);
        Save();
        Stop();
        Label(0);
        Wait(1f);
        Home();
        Stop();
        New(s, combat, false);
        EndIf(death);
        Wait(2.5f);
        if(t==0) Goto(16,retryRun);
        for (int w = 1; w <= 15; w++)
        {
            int key = WaveKey(d,w);
            var ids = groups[w - 1];
            Goto(w, cleared + w - 1);
            EndIf(death);
            Msg(key);
            Wait(1.3f);
            EndIf(death);
            Flag(spawnSignal + w - 1);
            IfFlag(spawnSignal + w - 1, 0);
            EndIf(death);
            ForRoster(d, w, ids, (id, _) =>
            {
                I(2004, 2, id, B(6));
                I(2004, 63, id, 600f);
                Brain(id, 1);
                I(2004, 11, id, 10000);
                I(2004, 20, id);
            });
            if (w % 5 == 0)
                for (short bar = 0; bar < BossCount(d,w); bar++)
                    I(2003, 11, (sbyte)1, ids[bar], bar, key);
            Wait(0.6f);
            ForRoster(d, w, ids, (id, _) => I(4, 0, (sbyte)1, id, B(1), (sbyte)0, 1f));
            I(0, 0, (sbyte)0, B(1), (sbyte)1);
            EndIf(death);
            Alive();
            if (w % 5 == 0)
                for (short bar = 0; bar < BossCount(d,w); bar++)
                    I(2003, 11, (sbyte)0, ids[bar], bar, key);
            Flag(cleared + w - 1);
            Reset(lastTier, lastWave + 14);
            Flag(lastTier + t);
            Flag(lastWave + w - 1);
            if (t > 0 && w is 5 or 10)
                Flag(StockFlag(t, w / 5));
            if (t == 0 && w is 1 or 5 or 10)
            {
                int unlock = w == 1 ? gear : w == 5 ? smith : spiritsOpen;
                I(1003, 1, B(1), B(1), B(0), unlock);
                Msg(msg + (w == 1 ? 20 : w == 5 ? 21 : 22));
                Flag(unlock);
            }
            if (w == 15 && t>0)
            {
                Flag(t < lastStage ? Top(t + 1) : won);
                Flag(Access(t+1,d.AshTier>0));
            }
            Save();
            Wait(2.2f);
            EndIf(death);
            if (w % 5 == 0)
                Wait(1f);
            Label(w);
        }
        if(t==0) CourtEnding();
        else
        {
            Flag(Access(t+1,d.AshTier>0));
            Msg(t==lastStage ? msg+4 : msg+23);
            Wait(3f);
        }
        Flag(t < lastStage ? Top(t + 1) : won);
        EndIf(death);
        Reset(cleared, cleared + 14);
        Flag(active + t, 0);
        Flag(finalClear);
        Save();
        Home();
        Stop();
        var all = a.Parts.GetEntries().Select(x => x.EntityID).Concat(a.Regions.GetEntries().Select(x => x.EntityID)).ToList();
        foreach (var id in allActors.Append(d.Base + ArenaOffset.PlayerEntry))
        if (all.Count(x => x == id) != 1)
            throw new Exception("Entity collision " + id);
        // Add after vanilla suppression is calculated. Party maps inherit the same monument.
        SpiritStone(a,d,Map(haligtree));
        SpiritRow(d);
        if(d==Lake)
        {
            PlaceChampions(a);
            AttachDuels(s);
            DuelFights(s,false,false);
        }
        WriteMap(d.Map, a);
        AttachCounter(s,d,false);
        if(t==0) AttachSpirit(s,d);
        FireHeart(s,d);
        WriteEvents(d.Map, s);
    }
}
