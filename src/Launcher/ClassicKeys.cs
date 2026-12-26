using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Diagnostics;

// ER 2.7.2.0, USER_DATA_10. Never import characters, gamepad bindings,
// sensitivity or settings from another save. Only migrate an untouched Type A.
internal static class ClassicKeys
{
    const int Meta=0x19003B0, Size=0x60000, Keys=Meta+0x310D+8;
    // SHA256 of the 26 PC records (keyboard, modifier, mouse, modifier)
    // in save order, from the original game's KeyAssignParam_TypeA / TypeB.
    const string Standard="2C2F1A3706FF0E00AF9F72CC77F8DE70DA8F84DB6E2BEC391F7312C47A242DB1";
    const string Classic="C302913ACB85194DDDD30AC6613C833DF947161A4781CA72E248B10543005947";
    static string Layout(byte[] data){
        byte[] pc=new byte[26*16];
        for(int i=0;i<26;i++)Buffer.BlockCopy(data,Keys+20*i+4,pc,16*i,16);
        using(var hash=SHA256.Create())return BitConverter.ToString(hash.ComputeHash(pc)).Replace("-","");
    }
    static byte[] Checksum(byte[] data){
        using(var md=MD5.Create())return md.ComputeHash(data,Meta,Size);
    }
    static void Put(byte[] data,int action,int offset,int value){
        BitConverter.GetBytes(value).CopyTo(data,Keys+20*action+offset);
    }
    internal static byte[] ConvertDefault(byte[] data,ulong account){
        if(account==0 || data.Length!=28967888 || BitConverter.ToUInt32(data,0)!=0x34444E42 ||
           BitConverter.ToInt32(data,Meta)!=262 || BitConverter.ToUInt64(data,Meta+4)!=account ||
           BitConverter.ToUInt64(data,Keys-8)!=0x000020000001001FUL || Layout(data)!=Standard)return null;
        if(!Checksum(data).SequenceEqual(data.Skip(Meta-16).Take(16)))return null;
        var result=(byte[])data.Clone();
        Put(result,0,4,125);  // walk
        Put(result,5,4,114);  // crouch
        Put(result,6,4,126);  // dodge / sprint: Space
        Put(result,7,4,102);  // jump: F
        Put(result,20,4,-1);  // free F, use the mouse combination for skill
        Put(result,25,4,103); // map
        foreach(int id in new[]{15,16,18,20})Put(result,id,16,3);
        if(Layout(result)!=Classic)throw new InvalidDataException("Classic key layout mismatch");
        Checksum(result).CopyTo(result,Meta-16);
        return result;
    }
    internal static void Upgrade(string path,ulong account){
        string name=Path.GetFileName(path);
        if((name!="ER0000.gba" && name!="ER0000.gbh") || !File.Exists(path))return;
        var dir=Path.GetDirectoryName(path);
        if(Path.GetFileName(dir)!=account.ToString() || Process.GetProcessesByName("eldenring").Length!=0)return;
        foreach(string p in new[]{path,dir,Path.GetDirectoryName(dir)})
            if((File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)return;
        string backup=path+".before-classic-keys";
        if(File.Exists(backup) || new FileInfo(path).Length!=28967888)return;
        byte[] before=File.ReadAllBytes(path),after=ConvertDefault(before,account);
        if(after==null)return;
        string temp=path+"."+Guid.NewGuid().ToString("N")+".classic-keys.tmp";
        try{
            using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                stream.Write(after,0,after.Length);stream.Flush(true);
            }
            if(!File.ReadAllBytes(temp).SequenceEqual(after) ||
                !File.ReadAllBytes(path).SequenceEqual(before) ||
                Process.GetProcessesByName("eldenring").Length!=0 || File.Exists(backup))
                throw new IOException("Профиль занят. Закройте игру перед сменой управления.");
            // Keep a dedicated rollback copy. Never overwrite the game's .bak file.
            File.Copy(path,backup,false);
            if(!File.ReadAllBytes(backup).SequenceEqual(before) ||
               !File.ReadAllBytes(path).SequenceEqual(before) ||
               Process.GetProcessesByName("eldenring").Length!=0)
                throw new IOException("Профиль изменился. Изменения управления отменены.");
            File.Replace(temp,path,null);
            BattleGuard.Log("classic-keys "+name);
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
}
