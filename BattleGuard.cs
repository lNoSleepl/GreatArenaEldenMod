using System;
using System.IO;
using System.Diagnostics;
using System.Text;
using System.Linq;
using System.Security.Cryptography;
using Microsoft.Win32;

internal static class BattleGuard
{
    static string Data { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"GreatBattle"); } }

    public static void Log(string code)
    {
        try {
            Directory.CreateDirectory(Data);
            string log=Path.Combine(Data,"security.log");
            if(File.Exists(log) && new FileInfo(log).Length>262144) File.Delete(log);
            File.AppendAllText(log,DateTime.UtcNow.ToString("s")+"Z "+code+Environment.NewLine);
        } catch(IOException) {} catch(UnauthorizedAccessException) {}
    }

    static string Digest(Stream file)
    {
        using(var hash=SHA256.Create()) return BitConverter.ToString(hash.ComputeHash(file)).Replace("-","");
    }
    static string HashFile(string path)
    {
        using(var file=File.OpenRead(path)) return Digest(file);
    }

    public static void Verify()
    {
        using(var input=typeof(BattleGuard).Assembly.GetManifestResourceStream("battle.files"))
        using(var reader=new StreamReader(input))
        {
            int count=0;
            string line;
            while((line=reader.ReadLine())!=null)
            {
                if(line.Length<66 || HashFile(line.Substring(65))!=line.Substring(0,64))
                    throw new InvalidDataException("Great Battle: проверка файлов не пройдена. Повторите установку из чистой копии.");
                count++;
            }
            if(count<11)throw new InvalidDataException("Incomplete integrity list");
        }
        Log("integrity-ok");
    }

    public static void Snapshot(ulong id,string name,byte[] data,string kind)
    {
        string folder=Path.Combine(Data,"backups",id.ToString(),name,kind);
        Directory.CreateDirectory(folder);
        var previous=Directory.GetFiles(folder,"*.bak").OrderByDescending(x=>x,StringComparer.Ordinal).ToArray();
        string hash;
        using(var memory=new MemoryStream(data))hash=Digest(memory);
        if(previous.Length>0 && HashFile(previous[0])==hash)return;
        string output=Path.Combine(folder,DateTime.UtcNow.ToString("yyyyMMddHHmmssfffffff")+"-"+Guid.NewGuid().ToString("N")+".bak");
        string temp=output+".tmp";
        try {
            using(var file=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {file.Write(data,0,data.Length);file.Flush(true);}
            if(HashFile(temp)!=hash) throw new IOException("Backup verification failed");
            File.Move(temp,output);
        } finally {if(File.Exists(temp))File.Delete(temp);}
        foreach(string old in previous.Skip(2))
            if(System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(old),@"^\d{21}-[a-f0-9]{32}\.bak$"))File.Delete(old);
        Log("backup-"+kind);
    }
#if GUARD
    public static int Main(string[] args)
    {
        try {
            Directory.SetCurrentDirectory(AppDomain.CurrentDomain.BaseDirectory);
            Verify();
            if(args.Length==1 && args[0]=="check")return 0;
            if(args.Length!=1 || (args[0]!="coop" && args[0]!="solo") || Process.GetProcessesByName("eldenring").Length!=0)
                throw new InvalidOperationException("Close Elden Ring first.");
            object user=Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam\ActiveProcess","ActiveUser",null);
            if(!(user is int) || (int)user==0)throw new InvalidOperationException("Sign in to Steam first.");
            ulong id=76561197960265728UL+unchecked((uint)(int)user);
            string name=args[0]=="solo"?"GB0001.sl2":"ER0000.gba";
            string path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"EldenRing",id.ToString(),name);
            if(File.Exists(path)){
                if(new FileInfo(path).Length!=28967888 || (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)
                    throw new InvalidDataException("Unexpected save format.");
                byte[] data=File.ReadAllBytes(path);
                if(Encoding.ASCII.GetString(data,0,4)!="BND4" || BitConverter.ToUInt64(data,0x19003B0+4)!=id)
                    throw new InvalidDataException("Unexpected save owner.");
                Snapshot(id,name,data,"session");
            }
            return 0;
        } catch(Exception) {
            Log("preflight-stop");
            Console.Error.WriteLine("Launch stopped. Check Steam, save format, free space and installation files.");
            return 1;
        }
    }
#endif
}