using SoulsFormats;
using static System.Console;
partial class Program
{
    static void ExtraLocales()
    {
        foreach (var suffix in new[] { "_dlc02", "_dlc01" })
        foreach (var ru in new[] { true, false })
            Localize(ru, suffix);
    }
    static void Run(string[] args)
    {
        CheckRoster();
        if (args.Contains("hardcore"))
        {
            BuildHardcore();
            VerifyHardcore();
            return;
        }
        if (args.Contains("coop"))
        {
            VerifyBalance();
            BuildCoop();
            VerifyCoop();
            BuildHardcore();
            VerifyHardcore();
            return;
        }
        if (args.Contains("verify"))
        {
            Verify();
            CheckHub();
            VerifyBalance();
            VerifyCoop();
            VerifyHardcore();
            return;
        }
        Directory.CreateDirectory(target);
        reg = SFUtil.DecryptERRegulation(game + "/regulation.bin");
        if (reg.Version != "11730034")
            throw new Exception("Unsupported regulation " + reg.Version);
        Economy();
        Opening();
        Lobby();
        Vendors();
        Localize(true);
        Localize(false);
        ExtraLocales();
        Sources();
        for (int t = 0; t < stageCount; t++)
            BuildArena(t);
        SaveReg();
        Verify();
        CheckHub();
        VerifyBalance();
        BuildCoop();
        VerifyCoop();
        BuildHardcore();
        VerifyHardcore();
        File.WriteAllLines(target + "../Positions.csv", spawnDump, new System.Text.UTF8Encoding(true));
        File.WriteAllLines(target + "../Waves.csv", waves, new System.Text.UTF8Encoding(true));
        WriteLine($"Built {waves.Count - 1} waves, {stockList.Length} shop rows");
    }
}
