using SoulsFormats;
using static System.Console;
partial class Program
{
    // Keep vanilla AI goals and attack choices. Never edit a shared ThinkParam row.
    const int thinkBase = 88100000;
    static readonly Dictionary<int, int> thinkIds = new();
    static int WaveBrain(int source)
    {
        if (thinkIds.TryGetValue(source, out int id))
            return id;
        id = thinkBase + thinkIds.Count;
        var r = CopyRow("NpcThinkParam", source, id);
        foreach (string field in new[] { "eye_dist", "searchEye_dist", "battleEye_updateDist", "nose_dist", "ear_dist", "BattleStartDist" })
            Set(r, field, 600);
        foreach (string field in new[] { "eye_angY", "searchEye_angY", "battleEye_updateAngY", "eye_angX", "searchEye_angX", "battleEye_updateAngX" })
            Set(r, field, 180);
        Set(r, "ear_soundcut_dist", 0);
        Set(r, "disableDark", 1);
        Set(r, "searchThreshold_Lv0toLv1", 1);
        Set(r, "searchThreshold_Lv1toLv2", 2);
        Set(r, "backhomeBattleDist", 800);
        Set(r, "backhomeDist", 900);
        Set(r, "maxBackhomeDist", 1000);
        foreach (var field in new[] { "SightTargetForgetTime", "MemoryTargetForgetTime", "SoundTargetForgetTime", "searchTargetLv1ForgetTime", "searchTargetLv2ForgetTime" })
            Set(r, field, 900);
        thinkIds.Add(source, id);
        return id;
    }
    static void VerifyBalance()
    {
        var archive = SFUtil.DecryptERRegulation(target + "regulation.bin");
        var brains = Table("NpcThinkParam", archive).Rows.ToDictionary(x => x.ID);
        var npc = Table("NpcParam", archive).Rows.ToDictionary(x => x.ID);
        var orig = SFUtil.DecryptERRegulation(game + "/regulation.bin");
        var originalBrains = Table("NpcThinkParam", orig);
        int val(PARAM.Row r, string key) => Convert.ToInt32(r[key].Value);
        var totals = new int[stageCount,15];
        var ashTotals = new int[stageCount,15];
        var report = new List<string> { "Арена;Волна;Противник;ID;HP до +15%;Итоговое HP;Профиль ИИ;Код;NpcParam;Модель;Карта источника;Исходный ИИ;Этап" };
        foreach (var (t,d) in Battles())
        {
            var a = MSBE.Read(target + mapPath(d.Map));
            int seq = 0;
            for (int w = 1; w <= 15; w++)
            foreach (string c in d.Waves[w - 1])
            {
                var eid = d.Base + 4600 + seq++;
                var m = a.Parts.Enemies.Single(x => x.EntityID == eid);
                var brain = brains[m.ThinkParamID];
                var u = pool[c];
                Check(m.ThinkParamID >= thinkBase && val(brain, "nose_dist") == 600 && val(brain, "BattleStartDist") == 600 && val(brain, "eye_angY") == 180 && val(brain, "backhomeDist") == 900, "Aggro " + m.EntityID);
                double scale = new[] { 0.70, 0.88, 1, 1.15, 1.33, 1.52, 1.67, 1.82 }[t] * (1.0 + (w - 1) * 0.015) * (w == 15 ? 1.75 : w % 5 == 0 ? 1.38 : 1);
                double share = WaveShare(d,t, w, c, id => val(npc[id], "hp"));
                int beforeBonus = (int)Math.Round(Math.Max(45, Math.Round(share * scale)) * (w % 5 == 0 ? 1.12 : 1.15));
                int finalHp = val(npc[m.NPCParamID], "hp");
                int previous = (int)Math.Round(beforeBonus * 1.15, MidpointRounding.AwayFromZero);
                int expected = t == 0 && w <= 4 ? (int)Math.Round(previous / 3.0) : previous;
                Check(finalHp == expected, "HP " + m.EntityID);
                if (t == 0 && w <= 5)
                    Check(finalHp == new[] { 26, 46, 52, 62, 290 }[w-1], "Opening balance " + w);
                if (d.AshTier==0 && t == 1 && w == 5) Check(c == "W" && finalHp == 664, "White wolf HP");
                if (d.AshTier==0) totals[t,w - 1] += finalHp; else ashTotals[t,w-1]+=finalHp;
                Check(m.ModelName == $"c{u.Param / 10000:D4}" && originalBrains.Rows.Any(row => row.ID == u.Think), $"Actor {c}");
                report.Add($"{t + 1};{w};{u.Ru};{m.EntityID};{beforeBonus};{finalHp};{m.ThinkParamID};{c};{u.Param};{m.ModelName};{u.Map};{u.Think};{(d.AshTier>0?d.Ru:Chapter(t,w,true))}");
            }
        }
        // Compare boss HP per individual when checking progression across arenas.
        Check(totals[1,4] == 1328, "White wolf pair total");
        for(int t=1;t<stageCount;t++)
        for(int i=0;i<15;i++)
            Check(Math.Abs(ashTotals[t,i]-totals[t,i])<=Math.Max(8,totals[t,i]/10),$"Path HP {t} wave {i+1}: {ashTotals[t,i]} / {totals[t,i]}");
        totals[1,4] /= 2;
        var changed = Table("NpcThinkParam", archive);
        changed.Rows.RemoveAll(x => x.ID >= thinkBase && x.ID < thinkBase + pool.Count);
        Check(changed.Write().SequenceEqual(originalBrains.Write()), "Vanilla AI changed");
        Check(report.Count == 1 + Battles().Sum(a => a.d.Waves.Sum(w => w.Length)), "Roster");
        for (int t = 0; t < stageCount; t++)
        for (int i = 0; i < 15; i++)
        {
            if (t > 0) Check(totals[t,i] > totals[t-1,i], $"Arena HP {t+1}/{i+1}");
            if (i % 5 > 0) Check(totals[t,i] > totals[t,i-1], $"Chapter HP {t+1}/{i+1}");
            if (i >= 5) Check(totals[t,i] > totals[t,i-5], $"Tier HP {t+1}/{i+1}");
            if (i is 5 or 10) Check(totals[t,i] < totals[t,i-1], $"Breather {t+1}/{i+1}");
        }
        WriteLine($"Verified {pool.Count} unique base-game templates, 15 arenas with paired HP checks.");
        WriteReport("Enemies.csv", report);
        WriteLine($"Verified HP and aggro for {report.Count - 1} enemies. Vanilla AI intact.");
    }
}
