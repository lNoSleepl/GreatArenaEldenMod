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
        var report = new List<string> { "Арена;Волна;Противник;ID;HP 0.4;HP 0.5;Профиль ИИ" };
        for (int t = 0; t < 6; t++)
        {
            var d = stages[t];
            var a = MSBE.Read(target + mapPath(d.Map));
            int seq = 0;
            for (int w = 1; w <= 15; w++)
            foreach (char c in d.Waves[w - 1])
            {
                var eid = d.Base + 4600 + seq++;
                var m = a.Parts.Enemies.Single(x => x.EntityID == eid);
                var brain = brains[m.ThinkParamID];
                var u = pool[c];
                Check(m.ThinkParamID >= thinkBase && val(brain, "nose_dist") == 600 && val(brain, "BattleStartDist") == 600 && val(brain, "eye_angY") == 180 && val(brain, "backhomeDist") == 900, "Aggro " + m.EntityID);
                double scale = new[] { 0.70, 0.88, 1, 1.15, 1.33, 1.52 }[t] * (1.0 + (w - 1) * 0.015) * (w == 15 ? 1.75 : w % 5 == 0 ? 1.38 : 1);
                int hp04 = (int)Math.Round(Math.Max(45, Math.Round(val(npc[u.Param], "hp") * scale)) * (w % 5 == 0 ? 1.12 : 1.15));
                int hp05 = val(npc[m.NPCParamID], "hp");
                Check(Math.Abs(hp05 - hp04 * 1.15) < 0.501, "HP " + m.EntityID);
                report.Add($"{t + 1};{w};{u.Ru};{m.EntityID};{hp04};{hp05};{m.ThinkParamID}");
            }
        }
        var changed = Table("NpcThinkParam", archive);
        changed.Rows.RemoveAll(x => x.ID >= thinkBase && x.ID < thinkBase + 100);
        Check(changed.Write().SequenceEqual(originalBrains.Write()), "Vanilla AI changed");
        Check(report.Count == 181, "Roster");
        File.WriteAllLines(target + "../Enemies.csv", report, new System.Text.UTF8Encoding(true));
        WriteLine($"Verified HP and aggro for {report.Count - 1} enemies. Vanilla AI intact.");
    }
}
