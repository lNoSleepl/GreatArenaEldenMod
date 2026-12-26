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
        if (args.Length==3 && args[0]=="reserve") {
            FlagRegistry.Validate();
            FlagRegistry.Reserve(args[1],int.Parse(args[2]));
            return;
        }
        Preflight();
        if(args.Contains("diagnose")) return;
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
        Economy();
        DoomedStyle();
        HideCompass();
        Opening();
        Lobby();
        Vendors();
        Localize(true);
        Localize(false);
        ExtraLocales();
        Sources();
        foreach (var (t,d) in Battles())
            BuildArena(t,d);
        HallStats();
        InquisitionStats();
        PriestOutfit();
        PriestGoods();
        PurifiedWeapon();
        SaveReg();
        Verify();
        CheckHub();
        VerifyBalance();
        BuildCoop();
        VerifyCoop();
        BuildHardcore();
        VerifyHardcore();
        WriteReport("Positions.csv", spawnDump);
        WriteReport("Waves.csv", waves);
        WriteLine($"Built {waves.Count - 1} waves, {stockList.Length} shop rows");
    }
}
