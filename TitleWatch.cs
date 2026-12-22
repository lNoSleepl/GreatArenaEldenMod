using System;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Diagnostics;
using System.Threading;
using System.Linq;
using System.Security.Cryptography;

internal static partial class HardcoreLauncher
{
    const string SupportedGame="F9118FEA2CFD8FA3901E8060BFADB1552CB2471771DED8A5B662C4E298FFB328";
    sealed class Frame
    {
        public int tick,active,slot,world,saving,ack,menu,data,pending;
        public static Frame Sample(MemoryMappedViewAccessor bus)
        {
            int start=bus.ReadInt32(4);
            if(start==0 || (start&1)!=0)return null;
            var f=new Frame{tick=start,active=bus.ReadInt32(8),slot=bus.ReadInt32(12),world=bus.ReadInt32(16),
                saving=bus.ReadInt32(20),ack=bus.ReadInt32(24),menu=bus.ReadInt32(28),data=bus.ReadInt32(32),pending=bus.ReadInt32(36)};
            return start==bus.ReadInt32(4)?f:null;
        }
        public bool Playing(int index){return active==1 && world==1 && slot==index && menu==1 && pending==0;}
        // A map-to-map warp can temporarily remove the player while keeping
        // the world alive. Only accept teardown with the same slot and idle UI.
        public bool Unloaded(int index){
            return active==0 && world==0 && menu==1 && data==1 && slot==index && saving==0 && pending==0;
        }
    }
    static bool OnlyLoss(byte[] before,ulong account,int slot,out byte[] after)
    {
        after=null;
        if(slot<0 || slot>=10 || before.Length!=Size || before[Active+slot]!=1 || !Lost(before,At(slot)))return false;
        var next=(byte[])before.Clone();
        if(Retire(next,account)!=1 || next[Active+slot]!=0)return false;
        after=next;
        return true;
    }
    static bool FreshTitle(MemoryMappedViewAccessor bus,int ack,int tick,int slot)
    {
        var f=Frame.Sample(bus);
        return f!=null && f.ack==ack && f.tick>tick && f.Unloaded(slot);
    }
    static bool FinishAtTitle(Process game,MemoryMappedViewAccessor bus,Frame state,string path,ulong account,int slot)
    {
        byte[] after;
        if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0 || new FileInfo(path).Length!=Size)return false;
        var before=File.ReadAllBytes(path);
        if(!OnlyLoss(before,account,slot,out after))return false;
        BattleGuard.Snapshot(account,FileName,before,"loss");
        var temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try {
            using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {stream.Write(after,0,after.Length);stream.Flush(true);}
            if(!File.ReadAllBytes(temp).SequenceEqual(after))return false;
            using(var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete))
            using(var reader=new BinaryReader(file))
            {
                if(file.Length!=Size || !reader.ReadBytes(Size).SequenceEqual(before))return false;
                string backup=path+".last-loss";
                if(File.Exists(backup) && (File.GetAttributes(backup)&FileAttributes.ReparsePoint)!=0)return false;
                if(game.HasExited || Steam()!=account || !FreshTitle(bus,state.ack,state.tick,slot))return false;
                File.Replace(temp,path,backup);
            }
            BattleGuard.Log("title-loss-committed");
            return true;
        } finally {if(File.Exists(temp))File.Delete(temp);}
    }
    static void WatchTitle(ulong account,string path)
    {
        using(var game=Process.GetProcessesByName("eldenring").Single())
        {
            string exe=game.MainModule.FileName;
            using(var sha=SHA256.Create())
            using(var file=File.OpenRead(exe))
                if(BitConverter.ToString(sha.ComputeHash(file)).Replace("-","")!=SupportedGame)
                {BattleGuard.Log("title-unsupported-build");return;}
            using(var map=MemoryMappedFile.CreateNew(@"Local\GreatBattle.Title.24."+game.Id,40))
            using(var bus=map.CreateViewAccessor())
            {
                DateTime seen=DateTime.MinValue;
                int loss=-1,ack=0,previousTick=0;
                long sent=-1,detected=0,unloaded=-1;
                var clock=Stopwatch.StartNew();
                while(!game.WaitForExit(150))
                {
                    var state=Frame.Sample(bus);
                    if(state==null || state.tick==previousTick){unloaded=-1;continue;}
                    previousTick=state.tick;
                    long now=clock.ElapsedMilliseconds;
                    try {
                        if(sent>=0 && state.ack==ack && state.Unloaded(loss)){
                            if(unloaded<0)unloaded=now;
                            if(now-unloaded>=750 && now-unloaded<2500 && now-sent<45000 &&
                                FinishAtTitle(game,bus,state,path,account,loss)){
                                loss=-1;sent=-1;unloaded=-1;seen=File.GetLastWriteTimeUtc(path);
                            }
                            continue;
                        }
                        unloaded=-1;
                        if(sent>=0 && now-sent<15000)continue;
                        if(state.active!=1 || !state.Playing(state.slot) || state.saving!=0)continue;
                        if(loss>=0 && loss!=state.slot){loss=-1;sent=-1;seen=DateTime.MinValue;}
                        var stamp=File.GetLastWriteTimeUtc(path);
                        if(stamp!=seen && File.Exists(path)){
                            if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0 || new FileInfo(path).Length!=Size)continue;
                            byte[] ignored;
                            bool dead=OnlyLoss(File.ReadAllBytes(path),account,state.slot,out ignored);
                            if(dead && loss<0){loss=state.slot;detected=now;BattleGuard.Log("title-loss-confirmed");}
                            if(!dead){loss=-1;sent=-1;}
                            seen=stamp;
                        }
#if PARTY
                        const int delay=6000;
#else
                        const int delay=1400;
#endif
                        if(loss<0 || now-detected<delay || Steam()!=account)continue;
                        byte[] check;
                        if(!OnlyLoss(File.ReadAllBytes(path),account,loss,out check))continue;
                        var latest=Frame.Sample(bus);
                        if(latest==null || !latest.Playing(loss) || latest.saving!=0)continue;
                        sent=now;ack=latest.ack+1;
                        bus.Write(0,loss+1);
                        BattleGuard.Log("title-request");
                    } catch(IOException){} catch(UnauthorizedAccessException){}
                }
            }
        }
    }
}