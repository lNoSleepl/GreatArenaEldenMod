using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Security.Cryptography;
using Microsoft.Win32;
using System.Windows.Forms;

internal static partial class HardcoreLauncher
{
#if PARTY
    const string Mode = "Пати", FileName = "ER0000.gbh", Profile = "Hardcore-Party.me3", Package = "hardcore-coop";
#else
    const string Mode = "Соло", FileName = "GBHC01.sl2", Profile = "Hardcore-Solo.me3", Package = "hardcore";
#endif
    const string Title = "Great Battle 0.33  |  ХАРДКОР  ·  " + Mode;
    const int Size = 28967888, Slot = 0x280000, Meta = 0x19003B0, Active = Meta+0x1954, Summary = Active+10;
    static int At(int index) { return 0x310 + index * (Slot + 16); }
    static void Require(bool ok, string reason) { if (!ok) throw new InvalidDataException(reason); }
    static bool IsRunning() { return Process.GetProcessesByName("eldenring").Length!=0; }
    static ulong Steam()
    {
        object id = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam\ActiveProcess","ActiveUser",null);
        Require(id is int && (int)id != 0,"Войдите в Steam перед запуском.");
        return 76561197960265728UL + unchecked((uint)(int)id);
    }
    static void Checksum(byte[] data, int start, int length, bool update)
    {
        using(var md = MD5.Create())
        {
            byte[] digest=md.ComputeHash(data,start,length);
            if (update) Buffer.BlockCopy(digest,0,data,start-16,16);
            else Require(digest.SequenceEqual(data.Skip(start-16).Take(16)),"Не удалось проверить целостность сохранения.");
        }
    }
    static bool Lost(byte[] data,int start)
    {
        byte[] stamp=DeathCode.Stamp;
        for(int pos=start;pos<=start+Slot-stamp.Length;pos++)
        {
            if(data[pos]!=stamp[0]) continue;
            int n=1;
            while(n<stamp.Length && data[pos+n]==stamp[n]) n++;
            if(n!=stamp.Length)continue;
            int proof=pos-DeathCode.Fall.Length;
            if(proof>=start && DeathCode.Fall.SequenceEqual(data.Skip(proof).Take(DeathCode.Fall.Length)))return true;
#if !TEST
            BattleGuard.Log("loss-without-local-proof");
#endif
        }
        return false;
    }
    // Only a full, explicit defeat stamp in a valid active slot can retire it.
    // Never infer death from health, elapsed time, party disconnects or a crash.
    static int Retire(byte[] data,ulong owner)
    {
        Require(data.Length==Size && Encoding.ASCII.GetString(data,0,4)=="BND4"
            && BitConverter.ToUInt64(data,Meta+4)==owner && BitConverter.ToInt32(data,Meta)==262,
            "Неизвестная версия или владелец хардкорного сохранения.");
        Checksum(data,Meta,0x60000,false);
        int count=0;
        for(int n=0;n<10;n++)
        {
            Require(data[Active+n]<=1,"Неизвестный формат слотов.");
            if(data[Active+n]==0) continue;
            int at=At(n);
            Checksum(data,at,Slot,false);
            if(!Lost(data,at)) continue;
            Require(BitConverter.ToInt32(data,at)==262,"Неизвестная версия персонажа.");
            Array.Clear(data,at,Slot);
            Checksum(data,at,Slot,true);
            Array.Clear(data,Summary+n*0x24C,0x24C);
            data[Active+n]=0;
            count++;
        }
        if(count>0) Checksum(data,Meta,0x60000,true);
        return count;
    }
    static void Clean(ulong account,bool starting)
    {
        Require(!IsRunning(),"Закройте Elden Ring через меню игры.");
        string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"EldenRing",account.ToString());
        string path=Path.Combine(dir,FileName);
        if(!File.Exists(path)) return;
        foreach(string p in new[]{path,dir,Path.GetDirectoryName(dir)})
            Require((File.GetAttributes(p)&FileAttributes.ReparsePoint)==0,"Не поддерживается перенаправление файлов сохранения.");
        var before=File.ReadAllBytes(path);
        var data=(byte[])before.Clone();
        int removed=Retire(data,account);
        if(removed==0){
            if(starting) BattleGuard.Snapshot(account,FileName,before,"session");
            return;
        }
        BattleGuard.Snapshot(account,FileName,before,"loss");
        Require(Retire(data,account)==0,"Не удалось проверить результат.");
        string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
        {stream.Write(data,0,data.Length);stream.Flush(true);}
        Require(!IsRunning() && Steam()==account && File.ReadAllBytes(path).SequenceEqual(before)
            && File.ReadAllBytes(temp).SequenceEqual(data),"Сохранение изменилось. Закройте игру и запустите режим ещё раз.");
        string backup=path+".last-loss";
        if(File.Exists(backup))Require((File.GetAttributes(backup)&FileAttributes.ReparsePoint)==0,"Недоступна резервная копия.");
        File.Replace(temp,path,backup);
        BattleGuard.Log("loss-committed");
        MessageBox.Show("Удалено погибших персонажей: "+removed+". Остальные слоты сохранены.",Title);
    }
    static void SelectTitle(bool first)
    {
        string source="titles/"+Package+(first?"/first/":"/normal/");
        foreach(string lang in new[]{"rusru","engus"})
        foreach(string suffix in new[]{"","_dlc01","_dlc02"})
        {
            string rel=lang+"/menu"+suffix+".msgbnd.dcx";
            string dest=Package+"/msg/"+rel;
            if(!File.ReadAllBytes(source+rel).SequenceEqual(File.ReadAllBytes(dest)))
                File.Copy(source+rel,dest,true);
        }
    }
    static void Prepare()
    {
        string profile=File.ReadAllText(Profile);
        Require(profile.Contains("start_online = false") && profile.Contains("path = \""+Package+"\"") &&
            File.Exists(Package+"/regulation.bin") && File.Exists(Package+"/event/m11_10_00_00.emevd.dcx"),"Переустановите мод через Setup.cmd.");
#if PARTY
        const string cfg="HardcoreSeamless/ersc_settings.ini";
        string settings=File.ReadAllText(cfg);
        Require(profile.Contains("HardcoreSeamless/ersc.dll") && Regex.IsMatch(settings,@"(?m)^save_file_extension *= *gbh\r?$")
            && Regex.IsMatch(settings,@"(?m)^allow_invaders *= *0\r?$")
            && Regex.IsMatch(settings,@"(?m)^always_spectate_on_death *= *1\r?$"),"Проверьте настройки HardcoreSeamless.");
        var pass=Regex.Match(File.ReadAllText("SeamlessCoop/ersc_settings.ini"),@"(?m)^cooppassword *= *([a-zA-Z0-9]+)\r?$");
        Require(pass.Success,"Укажите пароль в SeamlessCoop/ersc_settings.ini.");
        settings=Regex.Replace(settings,@"(?m)^cooppassword *= *[^\r\n]*","cooppassword = HC"+pass.Groups[1].Value);
        Require(settings.Contains("cooppassword = HC"+pass.Groups[1].Value),"Не задан пароль хардкора.");
        File.WriteAllText(cfg,settings,Encoding.ASCII);
#else
        Require(profile.Contains("savefile = \"GBHC01.sl2\"") && profile.Contains("TitleBridge.dll"),"Неверный профиль соло.");
#endif
    }
#if TEST
    public static int Main()
    {
        // No filesystem, Steam, process launching or real saves in this build.
        byte[] data=new byte[Size];
        Encoding.ASCII.GetBytes("BND4").CopyTo(data,0);
        BitConverter.GetBytes(262).CopyTo(data,Meta);
        BitConverter.GetBytes(77UL).CopyTo(data,Meta+4);
        foreach(int n in new[]{0,1,9})
        {
            data[Active+n]=1;
            data[Summary+n*0x24C]=55;
            BitConverter.GetBytes(262).CopyTo(data,At(n));
            DeathCode.Stamp.CopyTo(data,At(n)+0x55003);
            if(n!=1)DeathCode.Fall.CopyTo(data,At(n)+0x55003-DeathCode.Fall.Length);
            // Slot 1 has the complete settlement stamp but no local death.
            Checksum(data,At(n),Slot,true);
        }
        Checksum(data,Meta,0x60000,true);
        byte[] valid=(byte[])data.Clone();
        var title=new Frame{slot=3,data=1,menu=1};
        Require(title.Unloaded(3) && !title.Unloaded(2),"slot mismatch");
        title.world=1;
        Require(!title.Unloaded(3),"map transfer");
        title.world=0; title.saving=1;
        Require(!title.Unloaded(3),"save pending");
        byte[] candidate;
        Require(!OnlyLoss(valid,77,0,out candidate),"multiple losses during play");
        Require(!OnlyLoss(valid,77,1,out candidate),"missing proof during play");
        var single=(byte[])valid.Clone();
        single[At(9)+0x55003]^=1;
        Checksum(single,At(9),Slot,true);
        Require(!OnlyLoss(single,77,9,out candidate) && OnlyLoss(single,77,0,out candidate),"active slot");
        Require(candidate[Active]==0 && candidate[Active+1]==1 && candidate[Active+9]==1,"one title loss");
        data[At(9)+5]^=1;
        try { Retire(data,77); return 2; } catch(InvalidDataException) {}
        data=(byte[])valid.Clone();
        try { Retire(data,78); return 3; } catch(InvalidDataException) {}
        Require(Retire(data,77)==2 && Retire(data,77)==0,"repeat");
        Require(data[Active]==0 && data[Active+1]==1 && data[Active+9]==0 && data[Summary+0x24C]==55,"active");
        Require(valid.Skip(At(1)-16).Take(Slot+16).SequenceEqual(data.Skip(At(1)-16).Take(Slot+16)),"other slot");
        Console.WriteLine("PASS: isolated synthetic slots, wrong owner, partial marker, repeat, menu state and one-slot retirement");
        return 0;
    }
#else
    [STAThread]
    public static void Main()
    {
        Directory.SetCurrentDirectory(AppDomain.CurrentDomain.BaseDirectory);
        bool acquired;
        using(var mutex=new Mutex(true,@"Local\GreatBattleHardcore",out acquired))
        try
        {
            Require(acquired && !IsRunning(),"Сначала закройте игру и предыдущий запуск.");
            BattleGuard.Verify();
            ulong account=Steam();
            Prepare();
            Clean(account,true);
            string appData=Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string seen=Path.Combine(appData,"GreatBattle",account.ToString(),Package+".title-seen");
            string save=Path.Combine(appData,"EldenRing",account.ToString(),FileName);
            bool first=!File.Exists(seen);
            DateTime beforeLaunch=File.GetLastWriteTimeUtc(save);
            SelectTitle(first);
            var info=new ProcessStartInfo(@"loader\bin\me3.exe","launch -p "+Profile);
            info.UseShellExecute=false;
            info.CreateNoWindow=true;
            using(var loader=Process.Start(info))
            {
                for(int n=0;n<360 && !IsRunning();n++)
                {
                    if(loader.HasExited && loader.ExitCode!=0)throw new Exception("Ошибка запуска me3.");
                    Thread.Sleep(500);
                }
                Require(IsRunning(),"Elden Ring не запустился. Проверьте Steam.");
                try { Process.Start(new ProcessStartInfo(Path.GetFullPath("WaveHud.exe")) { UseShellExecute=false }); }
                catch(System.ComponentModel.Win32Exception) { BattleGuard.Log("wave-hud-unavailable"); }
                try { WatchTitle(account,save); }
                catch(Exception ex) {
                    BattleGuard.Log("title-fallback");
                    Debug.WriteLine(ex.GetType().Name);
                }
                while(IsRunning())Thread.Sleep(1500);
                Thread.Sleep(2000);
                if(Steam()==account)
                {
                    // Retry on failed launches that never reached a profile save.
                    if(first && File.Exists(save) && File.GetLastWriteTimeUtc(save)!=beforeLaunch)
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(seen));
                        File.WriteAllText(seen,"1");
                    }
                    BattleGuard.Verify();
                    Clean(account,false);
                    BattleGuard.Log("session-closed");
                }
            }
        }
        catch(Exception ex){BattleGuard.Log("hardcore-stop");MessageBox.Show(ex.Message,Title,MessageBoxButtons.OK,MessageBoxIcon.Error);}
    }
#endif
}
