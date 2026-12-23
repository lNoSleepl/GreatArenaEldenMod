using System.Text;
using System.Numerics;
using System.Text.Json;
using SoulsFormats;
using Andre.IO.VFS;
using Andre.Core;
using static System.Console;
partial class Program
{
    static readonly string game = Environment.GetEnvironmentVariable("GREAT_BATTLE_GAME") ?? throw new InvalidOperationException("Set GREAT_BATTLE_GAME to the game directory.");
    const string sb = "Smithbox/Assets/";
    static string cache => $"cache/{Content.Build.Version}/{Content.Build.ExecutableSHA256[..16]}/";
    static readonly string target = Path.GetFullPath(Environment.GetEnvironmentVariable("GREAT_BATTLE_OUTPUT") ?? "../GreatBattle") + "/mod/";
    static void WriteReport(string name, IEnumerable<string> rows)
    {
        var folder = Environment.GetEnvironmentVariable("GREAT_BATTLE_REPORTS");
        if (!string.IsNullOrWhiteSpace(folder) && Directory.Exists(folder))
            File.WriteAllLines(Path.Combine(folder, name), rows, new UTF8Encoding(true));
    }
    static ArchiveBinderVirtualFileSystem vfs;
    static string Get(string path)
    {
        string dest = cache + path;
        if (!File.Exists(dest))
        {
            vfs ??= ArchiveBinderVirtualFileSystem.FromGameFolder(game, Game.ER, Path.GetFullPath(sb + "UXM Dictionaries"));
            if (!vfs.TryGetFile(path, out var file))
                throw new Exception("Missing " + path);
            Directory.CreateDirectory(Path.GetDirectoryName(dest));
            File.WriteAllBytes(dest, file.GetData().ToArray());
        }
        return dest;
    }
    static string mapPath(string m) => $"map/mapstudio/{m}.msb.dcx";
    static string evPath(string m) => $"event/{m}.emevd.dcx";
    static MSBE Map(string m) => MSBE.Read(Get(mapPath(m)));
    static EMEVD Script(string m) => EMEVD.Read(Get(evPath(m)));
    static void Main(string[] args)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        Environment.SetEnvironmentVariable("PATH", Path.GetFullPath("Smithbox/Libs") + ";" + game + ";" + Environment.GetEnvironmentVariable("PATH"));
        try { Run(args); }
        catch(Exception error)
        {
            for(var e=error;e!=null;e=e.InnerException) WriteLine("[ERROR] "+e.Message);
            WriteLine(error.StackTrace);
            Environment.ExitCode=1;
        }
    }
}
