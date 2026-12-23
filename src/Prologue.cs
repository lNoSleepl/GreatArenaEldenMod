using SoulsFormats;
partial class Program
{
    static readonly string[] baseAttributes={"Vit","Wil","End","Str","Dex","Mag","Fai","Luc"};
    static readonly string[] modifiers={"LifeForce","Willpower","Endure","Strength","Dexterity","Magic","Faith","Luck"};
    const int dullBlade=2290000, legacyBladeLot=8989400;
    const int duelRecovery=110;
    static int fellToMalenia=>FlagRegistry.Start("story.malenia.fall");
    static int armedKit=>FlagRegistry.Start("story.armed");
    static readonly List<(int type,int id,int count)[]> kits=new(), legacyKits=new();

    static void DullBlade()
    {
        var sword=CopyRow("EquipParamWeapon",2000000,dullBlade);
        Set(sword,"attackBasePhysics",70);
        Set(sword,"correctStrength",25);
        Set(sword,"correctAgility",15);
        Set(sword,"properStrength",8);
        Set(sword,"properAgility",8);
        Set(sword,"sellValue",10);
        sword["weight"].Value=2f;
        // This is a separate standard weapon. Never upgrade into a full longsword.
        for(int n=0;n<=25;n++) Set(sword,n==0?"originEquipWep":"originEquipWep"+n,dullBlade);
        Lot(legacyBladeLot,dullBlade,1,2);
    }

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
        DullBlade();
        kits.Clear();
        legacyKits.Clear();
        var weapons=Tab("EquipParamWeapon").Rows.ToDictionary(x=>x.ID);
        var upgrades=Table("ReinforceParamWeapon",reg).Rows.Select(x=>x.ID).ToHashSet();
        for(int i=0;i<10;i++)
        {
            var r=Tab("CharaInitParam").Rows.Single(x=>x.ID==3000+i);
            legacyKits.Add(Kit(r));
            foreach(var cell in r.Cells.Where(c=>c.Def.InternalName.StartsWith("equip_") &&
                c.Def.InternalName.Contains("wep",StringComparison.OrdinalIgnoreCase)))
            {
                int id=Convert.ToInt32(cell.Value);
                if(id<0) continue;
                var weapon=weapons[id];
                if(Convert.ToInt32(weapon["weaponCategory"].Value)==12) continue; // shields
                Check(id%100==0 && upgrades.Contains(Convert.ToInt32(weapon["reinforceTypeId"].Value)+10),
                    "Unsupported prologue weapon "+id);
                Set(r,cell.Def.InternalName,id+10);
            }
            kits.Add(Kit(r));
            // Triple the original class stats only in the duel. Keep level 1 and
            // the permanent 10-point baseline on creation and after either ending.
            var buff=CopyRow("SpEffectParam",310000,classBuff+i);
            buff["maxHpRate"].Value=1f;
            Set(buff,"iconId",-1);
            Set(buff,"eraseOnBonfireRecover",1);
            Set(r,"soulLv",1);
            for(int j=0;j<8;j++)
            {
                string key="base"+baseAttributes[j];
                Set(buff,"add"+modifiers[j]+"Status",3*Convert.ToInt32(r[key].Value)-10);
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
        // Recognise the temporary +10 loadout independently of the post-duel sword.
        for(int i=0;i<10;i++)
        {
            int weapon=Convert.ToInt32(Tab("CharaInitParam").Rows.Single(x=>x.ID==3000+i)["equip_Wep_Right"].Value);
            Check(kits.Count(k=>k.Any(x=>x.type==0 && x.id==weapon))==1,"Ambiguous class weapon");
            sbyte either=(sbyte)(-1-i);
            I(3,4,either,B(0),weapon,B(1));
            I(3,4,either,B(0),weapon-10,B(1));
            I(1000,101,B(i),B(1),either);
        }
        // No known kit (e.g. an old unarmed character still in the chapel).
        Flag(104);
        Stop();
        for(int i=0;i<10;i++)
        {
            Label(i);
            int primary=Convert.ToInt32(Tab("CharaInitParam").Rows.Single(x=>x.ID==3000+i)["equip_Wep_Right"].Value);
            I(3,4,(sbyte)11,B(0),primary,B(1));
            I(1000,1,B(1),B(0),(sbyte)11);
            Flag(armedKit);
            Flag(originFlag+i);
            Jump(10);
        }
        Label(10);
        Flag(duel);
        I(2003,23,tableSpawn);
        Save();
        Wait(0.3f);
        Warp(sea,seaSpawn);
        Stop();
        WriteEvents(chapel,s);
        SeaDuel();
    }
    static void FinishOpening(EMEVD s)
    {
        New(s,finishPrologue);
        LocalEvent();
        EndIf(duel,0);
        // Remove only the initial loadout, never gifts, keepsakes, co-op items
        // or equipment acquired on later visits. A second copy can be equipped.
        void RemoveKit(List<(int type,int id,int count)[]> loadouts)
        {
            for(int i=0;i<10;i++)
            {
                SkipOff(originFlag+i,loadouts[i].Length+1);
                I(2004,21,10000,classBuff+i);
                foreach(var x in loadouts[i]) I(2003,24,B(x.type),x.id,x.count);
            }
        }
        Goto(0,armedKit,0);
        RemoveKit(kits);
        Jump(1);
        Label(0);
        RemoveKit(legacyKits);
        Label(1);
        Goto(2,triumphed);
        Goto(2,fellToMalenia,0);
        // Earlier builds equipped the blade during character creation.
        I(3,16,(sbyte)11,B(0),dullBlade,B(1));
        I(1000,1,B(1),B(1),(sbyte)11);
        Give(legacyBladeLot);
        Label(2);
        Flag(fellToMalenia,0);
        Flag(armedKit,0);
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
        var anchor=map.Parts.Enemies.Single(x=>x.EntityID==world.DuelAnchor);
        var start=(MSBE.Part.Player)map.Parts.Players.Single(x=>x.EntityID==world.DuelPlayer).DeepCopy();
        start.EntityID=seaSpawn;
        start.InstanceID=9780;
        start.Name=start.ModelName+"_9780";
        Array.Clear(start.EntityGroupIDs);
        start.Position=map.Regions.GetEntries().Single(r=>r.EntityID==world.DuelRegion).Position;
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
            var e=(MSBE.Part.Enemy)src.Parts.Enemies.Single(x=>x.EntityID==world.DuelSource+i).DeepCopy();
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
                foreach(int id in new[]{world.DuelAnchor,19000810}) { Brain(id,0); Enable(id,0); }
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
        I(2003,23,tableSpawn);
        Goto(0,triumphed);
        Flag(fellToMalenia,0);
        // Lot 2000 includes both colours. Share the vanilla receipt with settlement.
        I(1003,1,B(2),B(1),B(0),60000);
        Give(2000);
        Flag(60000);
        Enable(blade,1);
        I(2004,39,blade,B(1));
        I(2004,12,blade,B(1));
        I(2004,21,blade,16141);
        for(int i=0;i<10;i++)
        {
            SkipOff(originFlag+i,1);
            I(2004,8,10000,classBuff+i);
        }
        // Let the class effect update both maxima before the instantaneous refill.
        Wait(1.2f);
        I(2004,8,10000,duelRecovery);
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
        EndIf(triumphed);
        Flag(fellToMalenia);
        // Normal respawn handles the transition. No arena death, retirement,
        // fall proof or wave settlement is emitted by this map.
        I(2003,23,tableSpawn);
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
        var phase=old.Events.Single(e=>e.ID==world.DuelPhase).Instructions;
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
            if(value>=world.DuelSource && value<=world.DuelSource+5)
                BitConverter.GetBytes(blade+value-world.DuelSource).CopyTo(i.ArgData,at);
        }
    }
    static void Summons(EMEVD script,EMEVD old)
    {
        // Reuse the game's timed phantom attacks and hit reactions with local IDs.
        foreach(int source in world.DuelHelpers)
        {
            var helper=old.Events.Single(e=>e.ID==source);
            helper.ID=source==world.DuelHelpers[0]?19002630:19002640;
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
