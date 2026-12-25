using System;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

internal static class NormalLauncher
{
    const string Profile = "GreatBattle.me3";
    const string Settings = @"SeamlessCoop\ersc_settings.ini";
    const string Title = "Great Battle 0.36.1  |  Обычный режим";

    static void Require(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    static void Prepare()
    {
        BattleGuard.Verify();
        string profile = File.ReadAllText(Profile);
        Require(profile.Contains("start_online = false") && profile.Contains("path = \"coop\"")
            && profile.Contains("SeamlessCoop/ersc.dll") && File.Exists(@"coop\regulation.bin")
            && File.Exists(@"coop\event\m11_10_00_00.emevd.dcx"), "Проверьте установку обычного режима.");
        string config = File.ReadAllText(Settings);
        foreach (string setting in new[]{"save_file_extension = gba","enemy_health_scaling = 0",
            "boss_health_scaling = 0","allow_invaders = 0","cooppassword = [a-zA-Z0-9]+"})
            Require(Regex.IsMatch(config, @"(?m)^" + setting.Replace(" = ", @"[ \t]*=[ \t]*") + @"[ \t]*\r?$"),
                "Проверьте настройки в " + Settings + " (" + setting.Split(' ')[0] + ").");
    }

    static void Backup()
    {
        object user = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam\ActiveProcess","ActiveUser",null);
        Require(user is int && (int)user != 0, "Перед запуском войдите в Steam.");
        ulong id = 76561197960265728UL + unchecked((uint)(int)user);
        const string name = "ER0000.gba";
        string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "EldenRing", id.ToString(), name);
        if (!File.Exists(path)) return;
        Require(new FileInfo(path).Length == 28967888 && (File.GetAttributes(path)&FileAttributes.ReparsePoint)==0,
            "Неизвестный формат обычного сохранения.");
        byte[] data = File.ReadAllBytes(path);
        Require(System.Text.Encoding.ASCII.GetString(data,0,4)=="BND4", "Неизвестный формат обычного сохранения.");
        const int meta=0x19003B0;
        ulong owner=BitConverter.ToUInt64(data,meta+4);
        // A first launch closed at the title screen leaves a blank file without an owner.
        if (owner==0) {
            for (int i=0; i<10; i++)
                Require(data[meta+0x1954+i]==0, "Проверьте владельца обычного сохранения.");
            return;
        }
        Require(owner==id,"Проверьте владельца обычного сохранения.");
        BattleGuard.Snapshot(id,name,data,"session");
    }

    static Process WaitForGame(Process loader)
    {
        for (int i=0; i<360; i++)
        {
            var games = Process.GetProcessesByName("eldenring");
            if (games.Length>0) return games[0];
            if (loader.HasExited && loader.ExitCode!=0)
                throw new InvalidOperationException("Ошибка загрузчика me3. Код " + loader.ExitCode);
            Thread.Sleep(500);
        }
        throw new TimeoutException("Игра не запустилась за три минуты. Проверьте Steam.");
    }

    static void Launch()
    {
        var info = new ProcessStartInfo(@"loader\bin\me3.exe", "launch -p " + Profile);
        info.UseShellExecute = false;
        info.CreateNoWindow = true;
        BattleGuard.Log("normal-exe-start");
        var started=DateTime.UtcNow;
        using (var loader=Process.Start(info))
        using (var game=WaitForGame(loader))
        {
            game.EnableRaisingEvents=true;
            BattleGuard.Log("normal-game-start");
            var timer=Stopwatch.StartNew();
            if (!game.WaitForExit(20000))
            {
                try {
                    using (Process.Start(new ProcessStartInfo(Path.GetFullPath("WaveHud.exe")) { UseShellExecute=false })) {}
                    BattleGuard.Log("normal-hud-start");
                } catch (System.ComponentModel.Win32Exception) { BattleGuard.Log("wave-hud-unavailable"); }
                game.WaitForExit();
            }
            string status="0x"+game.ExitCode.ToString("X8");
            BattleGuard.Log("normal-game-exit "+status+" ms="+timer.ElapsedMilliseconds);
            LoadTimings.AfterExit(started);
            if (game.ExitCode!=0 && timer.ElapsedMilliseconds<30000)
                throw new InvalidOperationException("Игра закрылась при запуске. Код " + status);
        }
    }

    [STAThread]
    public static int Main(string[] args)
    {
        bool acquired;
        using (var mutex=new Mutex(true,@"Local\GreatBattleNormal",out acquired))
        try {
            Directory.SetCurrentDirectory(AppDomain.CurrentDomain.BaseDirectory);
            if (args.Length==1 && args[0]=="check") { Prepare(); return 0; }
            Require(acquired && Process.GetProcessesByName("eldenring").Length==0, "Сначала закройте игру и предыдущий запуск.");
            Prepare();
            Backup();
            Launch();
            return 0;
        } catch(Exception error) {
            BattleGuard.Log("normal-stop "+error.GetType().Name);
            if (args.Length==0) MessageBox.Show(error.Message,Title,MessageBoxButtons.OK,MessageBoxIcon.Error);
            return 1;
        } finally { if(acquired) mutex.ReleaseMutex(); }
    }
}
