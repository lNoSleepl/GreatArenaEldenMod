using SoulsFormats;
partial class Program
{
    const string sea="m19_00_00_00", haligtree="m15_00_00_00";
    const int duel=11100580, triumphed=11100581, originFlag=11100582;
    const int classBuff=898100, blade=19000680, seaSpawn=19000997, duelEvent=19002610;
    static readonly string[] baseAttributes={"Vit","Wil","End","Str","Dex","Mag","Fai","Luc"};
    static readonly string[] modifiers={"LifeForce","Willpower","Endure","Strength","Dexterity","Magic","Faith","Luck"};
    static readonly List<(int type,int id,int count)[]> kits=new();
    static (int type,int id,int count)[] Kit(PARAM.Row r)
    {
        var items=new List<(int type,int id,int count)>();
        foreach(var c in r.Cells.Where(c=>c?.Def?.InternalName?.StartsWith("equip_")==true))
        {
            int id=Convert.ToInt32(c.Value);
            if(id<0) continue;
            string key=c.Def.InternalName;
            int type=key switch {
                "equip_Helm" or "equip_Armer" or "equip_Gaunt" or "equip_Leg"=>1,
                _ when key.StartsWith("equip_Spell_")=>3,
                _ when key.Contains("Wep") || key.Contains("wep") || key.Contains("Arrow")=>0,
                _=>throw new Exception("Unknown starter slot "+key)
            };
            int count=key switch {
                "equip_Arrow"=>Convert.ToInt32(r["arrowNum"].Value),
                "equip_SubArrow"=>Convert.ToInt32(r["subArrowNum"].Value),
                _=>1
            };
            items.Add((type,id,count));
        }
        return items.GroupBy(x=>(x.type,x.id)).Select(g=>(g.Key.type,g.Key.id,g.Sum(x=>x.count))).ToArray();
    }
    static void StoryClasses()
    {
        kits.Clear();
        for(int i=0;i<10;i++)
        {
            var r=Tab("CharaInitParam").Rows.Single(x=>x.ID==3000+i);
            kits.Add(Kit(r));
            // Permanent level/attributes stay at the arena baseline. The class
            // offsets only exist during the duel, including negative offsets.
            var buff=CopyRow("SpEffectParam",310000,classBuff+i);
            buff["maxHpRate"].Value=1f;
            Set(buff,"iconId",-1);
            Set(buff,"eraseOnBonfireRecover",1);
            Set(r,"soulLv",1);
            for(int j=0;j<8;j++)
            {
                string key="base"+baseAttributes[j];
                Set(buff,"add"+modifiers[j]+"Status",Convert.ToInt32(r[key].Value)-10);
                Set(r,key,10);
            }
        }
    }
    static void Opening()
    {
        var s=Script(chapel);
        New(s,10012609);
        LocalEvent();
        EndIf(joined);
        IfFlag(100);
        Wait(0.3f);
        Flag(101);
        Flag(102);
        Flag(4680);
        Flag(4681);
        Flag(4699);
        // The vanilla 104 handshake goes directly to the Roundtable. Instead,
        // bind the new hero to a kit before warping, even if it is later dropped.
        Goto(10,duel);
        for(int i=0;i<10;i++)
        {
            int weapon=Convert.ToInt32(Tab("CharaInitParam").Rows.Single(x=>x.ID==3000+i)["equip_Wep_Right"].Value);
            Check(kits.Count(k=>k.Any(x=>x.type==0 && x.id==weapon))==1,"Ambiguous class weapon");
            I(3,4,(sbyte)(i+1),B(0),weapon,B(1));
            I(1000,101,B(i),B(1),(sbyte)(i+1));
        }
        // No known kit (e.g. an old unarmed character still in the chapel).
        Flag(104);
        Stop();
        for(int i=0;i<10;i++)
        {
            Label(i);
            Flag(originFlag+i);
            Jump(10);
        }
        Label(10);
        Flag(duel);
        I(2003,23,11102020);
        Save();
        Wait(0.3f);
        Warp(sea,seaSpawn);
        Stop();
        WriteEvents(chapel,s);
        SeaDuel();
    }
    static void FinishOpening(EMEVD s)
    {
        New(s,11102610);
        LocalEvent();
        EndIf(duel,0);
        // Remove only the initial loadout, never gifts, keepsakes, co-op items
        // or equipment acquired on later visits. A second copy can be equipped.
        for(int i=0;i<10;i++)
        {
            SkipOff(originFlag+i,kits[i].Length+1);
            I(2004,21,10000,classBuff+i);
            foreach(var x in kits[i]) I(2003,24,B(x.type),x.id,x.count);
        }
        Reset(originFlag,originFlag+9);
        Flag(duel,0);
        Save();
    }
    static void SeaDuel()
    {
        var map=Map(sea);
        var src=Map(haligtree);
        var script=Script(sea);
        var old=Script(haligtree);
        var anchor=map.Parts.Enemies.Single(x=>x.EntityID==19000800);
        var start=(MSBE.Part.Player)map.Parts.Players.Single(x=>x.EntityID==19000980).DeepCopy();
        start.EntityID=seaSpawn;
        start.InstanceID=9780;
        start.Name=start.ModelName+"_9780";
        Array.Clear(start.EntityGroupIDs);
        start.Position=map.Regions.GetEntries().Single(r=>r.EntityID==19002812).Position;
        start.Rotation=Turn(anchor.Position-start.Position);
        map.Parts.Players.Add(start);
        var boss=CopyRow("NpcParam",21200056,88009000);
        Set(boss,"getSoul",0);
        Set(boss,"itemLotId_map",-1);
        Set(boss,"itemLotId_enemy",-1);
        Set(boss,"disableRespawn",0);
        Set(boss,"disableInitializeDead",0);
        for(int i=0;i<6;i++)
        {
            var e=(MSBE.Part.Enemy)src.Parts.Enemies.Single(x=>x.EntityID==15000800+i).DeepCopy();
            if(!map.Models.Enemies.Any(x=>x.Name==e.ModelName))
                map.Models.Enemies.Add((MSBE.Model.Enemy)src.Models.Enemies.Single(x=>x.Name==e.ModelName).DeepCopy());
            e.EntityID=(uint)(blade+i);
            e.InstanceID=9700+i;
            e.Name=e.ModelName+"_"+e.InstanceID;
            e.Position=anchor.Position;
            e.Rotation=Turn(start.Position-e.Position);
            e.CollisionPartName=anchor.CollisionPartName;
            e.MapStudioLayer=anchor.MapStudioLayer;
            e.WalkRouteName=null;
            e.PlatoonID=0;
            e.TalkID=0;
            e.ChrActivateCondParamID=0;
            e.GameEditionDisable=0;
            e.BackupEventAnimID=-1;
            Array.Clear(e.EntityGroupIDs);
            if(i==0) e.NPCParamID=boss.ID;
            map.Parts.Enemies.Add(e);
        }
        WriteMap(sea,map);
        // Intercept both entry points only for this hero's prologue.
        foreach(int eventId in new[]{50,0})
            Prefix(script.Events.Single(x=>x.ID==eventId),()=>{
                Goto(19,duel,0);
                foreach(int id in new[]{19000800,19000810}) { Brain(id,0); Enable(id,0); }
                Brain(blade,0);
                for(int n=1;n<=5;n++)
                {
                    Enable(blade+n,0);
                    I(2004,39,blade+n,B(0));
                }
                if(eventId==0)
                {
                    Init(duelEvent);
                    Init(duelEvent+1);
                    Init(duelEvent+2);
                    Summons(script,old);
                }
                Stop();
                Label(19);
                for(int n=0;n<=5;n++) Enable(blade+n,0);
            });
        New(script,duelEvent,false);
        LocalEvent();
        I(2003,23,11102020);
        Goto(0,triumphed);
        Enable(blade,1);
        I(2004,39,blade,B(1));
        I(2004,12,blade,B(1));
        I(2004,21,blade,16141);
        for(int i=0;i<10;i++)
        {
            SkipOff(originFlag+i,1);
            I(2004,8,10000,classBuff+i);
        }
        Wait(1.2f);
        Msg(msg+60);
        Wait(4.5f);
        Alive();
        I(2003,11,B(1),blade,(short)0,902120000);
        Brain(blade,1);
        I(2004,34,blade,B(1),(sbyte)0);
        I(2004,11,blade,10000);
        I(2004,20,blade);
        I(4,0,(sbyte)0,blade,B(1),(sbyte)0,1f);
        Alive();
        Flag(triumphed);
        I(2003,11,B(0),blade,(short)0,902120001);
        Save();
        Label(0);
        I(2004,15,10000,B(1));
        for(int n=0;n<=5;n++) Enable(blade+n,0);
        // Mod credits only. No achievement, NG+ prompt or vanilla ending flags.
        for(int n=61;n<=65;n++) { Msg(msg+n); Wait(n==61?5f:3.8f); }
        I(2004,15,10000,B(0));
        Home();
        Stop();

        New(script,duelEvent+1,false);
        LocalEvent();
        EndIf(triumphed);
        I(4,0,(sbyte)0,10000,B(1),(sbyte)0,1f);
        // Normal respawn handles the transition. No arena death, retirement,
        // fall proof or wave settlement is emitted by this map.
        I(2003,23,11102020);
        Save();
        Stop();

        New(script,duelEvent+2,false);
        EndIf(triumphed);
        I(4,14,(sbyte)1,blade,(sbyte)5,1,(sbyte)0,1f);
        I(4,5,(sbyte)1,blade,18480,B(0),(sbyte)0,1f);
        I(0,0,(sbyte)0,B(1),(sbyte)1);
        Alive();
        // Keep Malenia's native second health bar, transformation and attacks.
        // Omit the Haligtree cutscene, arena teleport and camera overrides.
        var phase=old.Events.Single(e=>e.ID==15002811).Instructions;
        int first=phase.FindIndex(i=>i.Bank==2003 && i.ID==11);
        int last=phase.FindIndex(i=>i.Bank==2004 && i.ID==12);
        Check(first>0 && last>first,"Malenia phase transition");
        foreach(var i in phase.GetRange(first,last-first+1))
        {
            RemapBlade(i);
            ev.Instructions.Add(i);
        }
        Stop();
        WriteEvents(sea,script);
    }
    static void RemapBlade(EMEVD.Instruction i)
    {
        for(int at=0;at+4<=i.ArgData.Length;at+=4)
        {
            int value=Int(i.ArgData,at);
            if(value>=15000800 && value<=15000805)
                BitConverter.GetBytes(blade+value-15000800).CopyTo(i.ArgData,at);
        }
    }
    static void Summons(EMEVD script,EMEVD old)
    {
        // Reuse the game's timed phantom attacks and hit reactions with local IDs.
        foreach(int source in new[]{15002820,15002830})
        {
            var helper=old.Events.Single(e=>e.ID==source);
            helper.ID=source==15002820?19002630:19002640;
            foreach(var i in helper.Instructions)
            {
                if(i.Bank==1003 && i.ID==2) BitConverter.GetBytes(triumphed).CopyTo(i.ArgData,4);
                else RemapBlade(i);
                if((i.Bank==3 || i.Bank==1003) && i.ArgData.Length>=8 && Int(i.ArgData,4)==15002803)
                    BitConverter.GetBytes(19002659).CopyTo(i.ArgData,4);
            }
            script.Events.Add(helper);
            foreach(var i in old.Events.Single(e=>e.ID==0).Instructions.Where(i=>i.Bank==2000 && i.ID==0 && Int(i.ArgData,4)==source))
            {
                RemapBlade(i);
                BitConverter.GetBytes((int)helper.ID).CopyTo(i.ArgData,4);
                ev.Instructions.Add(i);
            }
        }
    }
}