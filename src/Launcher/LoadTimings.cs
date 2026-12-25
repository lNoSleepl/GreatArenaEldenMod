using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

// Summarize the existing local trace after exit. No polling or disk writes
// during gameplay. Missing samples stay blank rather than estimating a time.
internal static class LoadTimings
{
    static string Delta(long from,long to)
    {
        return from<0 || to<from ? "" : (to-from).ToString();
    }

    internal static IEnumerable<string> Read(IEnumerable<string> lines)
    {
        long depart=-1,arrival=-1,ready=-1,combat=-1,finish=-1,home=-1;
        string run="",arena="",path="",outcome="",mode="";
        var fields=new Dictionary<string,string>();
        foreach(string line in lines)
        {
            fields.Clear();
            foreach(string token in line.Split(' '))
            {
                int pos=token.IndexOf('=');
                if(pos>0) fields[token.Substring(0,pos)]=token.Substring(pos+1);
            }
            string stage,key,time,active;
            long ms;
            if(!fields.TryGetValue("stage",out stage) || !fields.TryGetValue("run",out key) ||
                !fields.TryGetValue("ms",out time) || !long.TryParse(time,out ms) ||
                !fields.TryGetValue("active",out active)) continue;
            if(key!=run) {depart=-1;run=key;}
            if(stage=="hub" && active!="0" && depart<0 && key.Length==4 && key.All(c=>c>='0'&&c<='7'))
            {
                depart=ms;
                arrival=ready=combat=finish=home=-1;
                arena=path=outcome="";
                mode=fields["mode"]=="hardcore"?"hardcore":"normal";
            }
            if(depart<0) continue;
            if(stage!="hub" && stage!="loading" && fields["arena"]!="0")
            {
                if(arrival<0)
                {
                    arrival=ms;
                    int tier;
                    if(int.TryParse(fields["arena"],out tier)) arena=tier.ToString();
                    path=fields["path"]=="ash"?"ash":fields["path"]=="court"?"court":"memory";
                }
                if(ready<0 && fields["ready"]=="1") ready=ms;
                if(combat<0 && fields["wave"]=="1" && stage=="ai_sent") combat=ms;
            }
            if(arrival<0) continue;
            if(finish<0)
            {
                if(fields["finalClear"]=="1") outcome="victory";
                else if(fields["retreat"]=="1") outcome="retreat";
                else if(fields["death"]=="1") outcome="death";
                else if(fields["timeout"]=="1") outcome="timeout";
                if(outcome!="") finish=ms;
            }
            if(stage!="hub" || active!="0") continue;
            if(home<0) home=ms;
            if(fields["hubReady"]!="1") continue;
            yield return string.Join(";",new[]{mode,run,path,arena,Delta(depart,arrival),
                Delta(arrival,ready),Delta(ready,combat),outcome,Delta(finish,home),Delta(home,ms)});
            depart=-1;
        }
    }

    public static void AfterExit(DateTime start)
    {
        try
        {
            var dir=new DirectoryInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"GreatBattle","logs"));
            var log=dir.EnumerateFiles("coop-*.log").Where(f=>f.LastWriteTimeUtc>=start)
                .OrderByDescending(f=>f.Name,StringComparer.Ordinal).FirstOrDefault();
            if(log==null || log.Length>20000000) return;
            var rows=Read(File.ReadLines(log.FullName)).ToList();
            if(rows.Count==0) return;
            rows.Insert(0,"mode;run;path;arena;travel_ms;party_wait_ms;first_ai_ms;outcome;return_ms;hub_ready_ms");
            File.WriteAllLines(Path.ChangeExtension(log.FullName,"timings.csv"),rows,Encoding.UTF8);
        }
        catch(Exception) { BattleGuard.Log("timing-report-unavailable"); }
    }
}
