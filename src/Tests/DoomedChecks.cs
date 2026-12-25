using SoulsFormats;
using System.Text;
using System.Xml.Linq;
partial class Program
{
    static void CheckDoomed(string root,BND4 archive,EMEVD lobby,PARAM classes,PARAM effects)
    {
        bool online=root==party || root==HardRoot(true);
        CheckDoomedFiles(root);
        CheckDarkGrace(root,lobby,online);
        int V(PARAM.Row r,string f)=>Convert.ToInt32(r[f].Value);
        var weapons=Table("EquipParamWeapon",archive);
        var blade=weapons.Rows.Single(x=>x.ID==doomedKatana);
        var bloodied=weapons.Rows.Single(x=>x.ID==bloodiedKatana);
        Check(new[]{"swordArtsParamId","materialSetId","equipModelId","iconId","attackBaseMagic","attackBasePhysics"}
            .All(k=>V(blade,k)==V(bloodied,k)),"Bloodied blade identity");
        var rates=Table("ReinforceParamWeapon",archive).Rows;
        var lots=Table("ItemLotParam_map",archive).Rows;
        var exchange=lobby.Events.Single(x=>x.ID==exchangeEvent).Instructions;
        for(int n=0;n<=10;n++)
        {
            int Grade(PARAM.Row weapon,string stat)
            {
                var row=rates.Single(x=>x.ID==V(weapon,"reinforceTypeId")+n);
                float value=V(weapon,stat)*Convert.ToSingle(row[stat+"Rate"].Value);
                return new[]{25,60,90,140,175}.Count(min=>value>=min);
            }
            foreach(var stat in new[]{"correctAgility","correctMagic"})
                Check(Grade(bloodied,stat)==Grade(blade,stat)+1,"Bloodied scaling "+stat+" +"+n);
            int at=exchange.FindIndex(i=>i.Bank==1014 && i.ID==n);
            Check(at>0 && Int(exchange[at+3].ArgData)==BloodiedLot(n) &&
                V(lots.Single(r=>r.ID==BloodiedLot(n)),"lotItemId01")==bloodiedKatana+n &&
                Int(exchange[at+4].ArgData,4)==bloodiedKatana+n && Int(exchange[at+5].ArgData,4)==doomedKatana+n,
                "Matching blade exchange +"+n);
        }
        var passive=effects.Rows.Single(x=>x.ID==doomedHit);
        Check(V(blade,"attackBasePhysics")==100 && V(blade,"attackBaseMagic")==65 &&
            V(blade,"properStrength")==10 && V(blade,"properAgility")==10 && V(blade,"properMagic")==10 &&
            V(blade,"swordArtsParamId")==112 && V(weapons.Rows.Single(x=>x.ID==9000000),"swordArtsParamId")==114 &&
            V(blade,"reinforceTypeId")==2200 && V(blade,"materialSetId")==2200 &&
            V(blade,"equipModelId")==doomedModel && V(blade,"iconId")==doomedIcon &&
            V(blade,"spEffectBehaviorId0")==6400 && V(effects.Rows.Single(x=>x.ID==6400),"bloodAttackPower")==45 &&
            Enumerable.Range(0,11).All(n=>V(blade,n==0?"originEquipWep":"originEquipWep"+n)==doomedKatana),"Katana stats and upgrades");
        Check(weapons.Rows.Single(x=>V(x,"spEffectBehaviorId2")==doomedHit).ID==doomedKatana &&
            V(passive,"effectTargetAttacker")==1 && V(passive,"changeHpRate")==0 && V(passive,"effectEndurance")==3 &&
            Table("ReinforceParamWeapon",archive).Rows.Count(x=>x.ID>=2200 && x.ID<=2210 && V(x,"spEffectId3")==0)==11,
            "Hit marker must survive all upgrades");
        var lot=Table("ItemLotParam_map",archive).Rows.Single(x=>V(x,"getItemFlagId")==bladeTaken);
        Check(lot.ID==doomedLot && V(lot,"lotItemId01")==doomedKatana && V(lot,"lotItemCategory01")==2 &&
            V(lot,"lotItemNum01")==1 && V(lot,"lotItemBasePoint01")==1000,"One blade per hero");
        var warn=lobby.Events.Single(x=>x.ID==warningEvent).Instructions;
        foreach(bool clearedCourt in new[]{false,true})
        foreach(bool owned in new[]{false,true})
        foreach(bool opened in new[]{false,true})
        {
            var state=new HashSet<int>();
            if(opened) state.Add(bladeSealOpen);
            if(clearedCourt) state.Add(Top(1));
            if(owned) state.Add(bladeTaken);
            bool enabled=false;
            for(int k=0;k<warn.Count;k++)
            {
                var op=warn[k]; var args=op.ArgData;
                if(op.Bank==1003 && op.ID==2 && state.Contains(Int(args,4))==(args[1]==1)) break;
                if(op.Bank==1003 && op.ID==1 && state.Contains(Int(args,4))==(args[1]==1)) k+=args[0];
                if(op.Bank==2005 && op.ID==4 && Int(args)==bladePickup) enabled=args[4]==1;
                if(op.Bank==3 && op.ID==0 && !state.Contains(Int(args,4))) break;
            }
            Check(enabled==(opened && !clearedCourt && !owned),"Katana pickup availability");
        }
        int index=warn.FindIndex(i=>i.Bank==2007 && i.ID==10 && Int(i.ArgData)==bladeWarning);
        Check(index>0 && warn.Take(index).Any(i=>i.Bank==3 && i.ID==0 && Int(i.ArgData,4)==bladeTaken) &&
            warn.Take(index).Any(i=>i.Bank==1003 && i.ID==2 && Int(i.ArgData,4)==warned) &&
            Int(warn[index].ArgData,4)==65537 && Int(warn[index].ArgData,16)==warned &&
            warn.Skip(index).Any(i=>i.Bank==3 && i.ID==0 && Int(i.ArgData,4)==warned) &&
            !lobby.Events.SelectMany(e=>e.Instructions).Any(i=>i.Bank==2003 && i.ID is 66 or 69 && Int(i.ArgData,4)==darkPath),
            "Warning at pickup, no curse in hub");
        var court=stages[0];
        var map=MSBE.Read(root+mapPath(court.Map));
        var boss=map.Parts.Enemies.Single(e=>e.EntityID==heraldEnemy);
        var npc=map.Parts.Enemies.Single(e=>e.EntityID==courtHerald);
        var kit=classes.Rows.Single(r=>r.ID==boss.CharaInitID);
        var speaker=classes.Rows.Single(r=>r.ID==npc.CharaInitID);
        var rows=Table("NpcParam",archive).Rows;
        var stats=rows.Single(r=>r.ID==boss.NPCParamID);
        var spirit=map.Parts.Enemies.Single(e=>e.EntityID==spiritActor);
        Check(spirit.Position==boss.Position && spirit.TalkID==0 &&
            V(classes.Rows.Single(r=>r.ID==spirit.CharaInitID),"equip_Wep_Right")==riversOfBlood &&
            V(rows.Single(r=>r.ID==spirit.NPCParamID),"hp")==2*V(stats,"hp"),"Spirit appearance and balance");
        var last=map.Parts.Enemies.Single(e=>e.EntityID==court.Base+ArenaOffset.Actors+court.Waves.Sum(w=>w.Length)-1);
        Check(npc.Position==boss.Position && npc.CollisionPartName==boss.CollisionPartName && boss.TalkID==0 &&
            boss.ThinkParamID>=thinkBase && boss.CharaInitID==heraldKit && V(kit,"HpEstMax")==0 && V(kit,"equip_Wep_Right")==9000000 &&
            new[]{"npcPlayerFaceGenId","equip_Helm","equip_Armer","equip_Gaunt","equip_Leg"}.All(f=>V(kit,f)==V(speaker,f)) &&
            V(stats,"spEffectID3")==court.Scale && V(stats,"teamType")==6 && V(stats,"getSoul")==0 &&
            V(stats,"hp")==Math.Round(V(rows.Single(r=>r.ID==last.NPCParamID),"hp")*0.85m,MidpointRounding.AwayFromZero),"Hostile Herald identity and balance");
        foreach(var (t,d) in Battles())
        {
            var s=EMEVD.Read(root+evPath(d.Map));
            var watcher=s.Events.Single(e=>e.ID==d.Base+ArenaOffset.BladeWatcher);
            var watch=watcher.Instructions;
            Check(s.Events.Single(e=>e.ID==0).Instructions.Count(i=>i.Bank==2000 && i.ID==0 && Int(i.ArgData,4)==watcher.ID)==1 &&
                watch[0].Bank==2000 && watch[0].ID==2 &&
                watch.Any(i=>i.Bank==3 && i.ID==0 && Int(i.ArgData,4)==partyReady)==online,"Blade observer "+d.Id);
            int hit=watch.FindIndex(i=>i.Bank==4 && i.ID==5 && Int(i.ArgData,4)==10000 && Int(i.ArgData,8)==doomedHit);
            int message=watch.FindIndex(i=>i.Bank==2007 && i.ID==4 && Int(i.ArgData)==foolText);
            Check(message>hit && message<watch.FindIndex(i=>i.Bank==1014 && i.ID==0) &&
                Int(watch[message-1].ArgData,4)==darkPath,"First dark hit only");
            Check(hit>0 && watch.FindIndex(i=>i.Bank==2003 && i.ID==66 && Int(i.ArgData,4)==darkPath)>hit &&
                watch.Any(i=>i.Bank==2003 && i.ID==(online?69:66) && Int(i.ArgData,4)==trial)==(t==0),
                "Hit before curse, encounter only at court");
            if(t!=0) continue;
            var fight=s.Events.Single(e=>e.ID==d.Base+ArenaOffset.Battle);
            CheckBossBars(fight,new[]{heraldEnemy});
            CheckBossBars(s.Events.Single(e=>e.ID==SpiritEvent(d)),new[]{spiritActor});
            if(online)
            {
                var gate=s.Events.Single(e=>e.ID==d.Base+ArenaOffset.HeraldDeath).Instructions;
                Check(gate[0].Bank==1003 && gate[0].ID==6 && gate[1].Bank==4 && gate[1].ID==0 &&
                    Int(gate[1].ArgData,4)==heraldEnemy && gate[2].Bank==2003 && gate[2].ID==69 && Int(gate[2].ArgData,4)==trialWon,
                    "Host owns Herald death");
            }
            foreach(var i in fight.Instructions.Concat(watch).Concat(warn))
                Check(coopLengths.Value.TryGetValue((i.Bank,i.ID),out var sizes) && sizes.Contains(i.ArgData.Length),"Court event layout "+i.Bank+"/"+i.ID);
            CheckCourtEnding(fight,online);
        }
        Console.WriteLine($"VERIFIED Doomed Katana +0 to +10, warning, 15 hit observers, normal and dark court endings, online={online}");
    }

    static void CheckDoomedFiles(string root)
    {
        void Profile(string relative)
        {
            Check(File.Exists(root+relative),"Missing katana resource "+relative);
            if(root!=target) Check(CompatibilityReport.Hash(root+relative)==CompatibilityReport.Hash(target+relative),
                "Katana resource differs "+relative);
        }
        foreach(string suffix in new[]{"","_l"})
        {
            string path=$"parts/wp_a_{doomedModel}{suffix}.partsbnd.dcx";
            Profile(path);
            if(root!=target) continue;
            var parts=BND4.Read(root+path);
            var tex=TPF.Read(parts.Files.Single(f=>f.ID==100).Bytes).Textures;
            string id=$"WP_A_{doomedModel}_a";
            var changed=tex.Single(t=>t.Name==id+suffix);
            var original=BND4.Read(Get($"parts/wp_a_0550{suffix}.partsbnd.dcx"));
            var before=TPF.Read(original.Files.Single(f=>f.ID==100).Bytes).Textures.Single(t=>t.Name=="WP_A_0550_a"+suffix);
            Check(changed.Bytes.Length==before.Bytes.Length && !changed.Bytes.ToArray().SequenceEqual(before.Bytes.ToArray()),
                "Doomed blade palette");
            foreach(int index in new[]{200,201})
                Check(FLVER2.Read(parts.Files.Single(f=>f.ID==index).Bytes).Materials.All(m=>m.Textures.Any(t=>t.Path.EndsWith(id+".tif"))),
                    "Doomed blade texture binding");
        }
        foreach(string quality in new[]{"hi","low"})
        {
            string layout=$"menu/{quality}/01_common.sblytbnd.dcx", atlas=$"menu/{quality}/01_common.tpf.dcx";
            Profile(layout);
            Profile(atlas);
            if(root!=target) continue;
            var file=BND4.Read(root+layout).Files.Single(f=>f.Name.EndsWith("SB_Icon_03.layout"));
            var sheet=XElement.Parse(Encoding.UTF8.GetString(file.Bytes.ToArray()).TrimEnd('\0'));
            XElement Rect(int id)=>sheet.Elements().Single(e=>(string)e.Attribute("name")==$"MENU_ItemIcon_{id}.png");
            var pixels=TPF.Read(root+atlas).Textures.Single(t=>t.Name=="SB_Icon_03").Bytes.ToArray();
            var source=TPF.Read(Get(atlas)).Textures.Single(t=>t.Name=="SB_Icon_03").Bytes.ToArray();
            byte[] Tile(int id,byte[] data)
            {
                var rect=Rect(id);
                int start=148+((int)rect.Attribute("y")/4*1024+(int)rect.Attribute("x")/4)*16;
                return Enumerable.Range(0,40).SelectMany(n=>data.AsSpan(start+n*16384,640).ToArray()).ToArray();
            }
            Check(Tile(10320,pixels).SequenceEqual(Tile(10320,source)) &&
                !Tile(10320,pixels).SequenceEqual(Tile(doomedIcon,pixels)) && Tile(doomedIcon,pixels).Any(x=>x!=0),"Independent blade icon");
        }
        if(root!=target) return;
        foreach(var lang in new[]{"rusru","engus"})
        foreach(var suffix in new[]{"","_dlc01","_dlc02"})
        {
            void Read(string kind,params (int f,int id,string key)[] fields)
            {
                var archive=BND4.Read(root+"msg/"+lang+"/"+kind+suffix+".msgbnd.dcx");
                foreach(var (f,id,key) in fields)
                    Check(FMG.Read(archive.Files.Single(x=>x.ID==f).Bytes).Entries.Single(x=>x.ID==id).Text==Text(key,lang=="rusru"),
                        "Doomed localization "+key);
            }
            Read("menu",(33,darkLine,"darkPath"),(34,bladeWarning,"bladeWarning"));
            Read("item",(11,dullBlade,"dullBlade"),(21,dullBlade,"dullInfo"),(25,dullBlade,"dullLore"));
            Read("item",(11,doomedKatana,"doomedKatana"),(21,doomedKatana,"doomedInfo"),(25,doomedKatana,"doomedLore"),(18,heraldBossName,"heraldBoss"));
        }
    }

    static void CheckCourtEnding(EMEVD.Event fight,bool online)
    {
        var code=fight.Instructions;
        int start=code.FindIndex(i=>i.Bank==1003 && i.ID==101 && Int(i.ArgData,4)==trialWon);
        Check(start>code.FindIndex(i=>i.Bank==1014 && i.ID==15),"Duel before wave 15");
        int direct=code.FindIndex(i=>i.Bank==1003 && i.ID==101 && Int(i.ArgData,4)==retryRun);
        Check(direct>=0 && direct<code.FindIndex(i=>i.Bank==1003 && i.ID==101 && Int(i.ArgData,4)==cleared),"Missing direct duel");
        foreach(bool retry in new[]{false,true})
        foreach(bool cursed in new[]{false,true})
        foreach(bool other in new[]{false,true})
        foreach(bool gone in new[]{false,true})
        foreach(bool wonFight in new[]{false,true})
        {
            if(retry && (!cursed || gone)) continue;
            bool duelPending=!gone && (cursed || online && other);
            bool spoke=false, hostile=false, bar=false, waited=false, home=false, visible=false;
            var flags=new HashSet<int>{active,cleared+14};
            if(cursed || online && other) flags.Add(trial);
            if(cursed) flags.Add(darkPath);
            if(gone) flags.Add(emptyCourt);
            if(retry){flags.Remove(cleared+14);flags.Add(retryRun);flags.Add(heraldRetry);}
            for(int j=retry?direct:start;j<code.Count;j++)
            {
                var i=code[j]; var a=i.ArgData;
                if(retry) Check(i.Bank!=1014 || i.ID>15,"Wave during rematch");
                if(i.Bank==1003 && i.ID==101 && flags.Contains(Int(a,4))==(a[1]==1)) j=code.FindIndex(x=>x.Bank==1014 && x.ID==a[0]);
                if(i.Bank==1003 && i.ID==1 && flags.Contains(Int(a,4))==(a[1]==1)) j+=a[0];
                if(i.Bank==2004 && i.ID==5 && Int(a)==courtHerald) visible=a[4]==1;
                if(i.Bank==3 && i.ID==0 && Int(a,4)==(online?courtReturn:leaveCourt)) spoke=visible;
                if(i.Bank==2004 && i.ID==5 && Int(a)==heraldEnemy && a[4]==1)
                {
                    Check(spoke!=retry && !visible,"Herald swap before conversation");
                    hostile=true;
                }
                if(i.Bank==2003 && i.ID==11 && Int(a,4)==heraldEnemy)
                {
                    Check(hostile && Int(a,12)==heraldBossName,"Herald bar identity");
                    bar=a[0]==1;
                }
                if(online ? i.Bank==3 && i.ID==0 && Int(a,4)==trialWon : i.Bank==4 && i.ID==0 && Int(a,4)==heraldEnemy)
                {
                    Check(hostile && bar && !flags.Contains(finalClear) && !flags.Contains(Top(1)),"Premature victory");
                    waited=true;
                    if(!wonFight) break;
                }
                if(i.Bank==2003 && i.ID is 66 or 69 && a[8]==1) flags.Add(Int(a,4));
                if(i.Bank==2003 && i.ID is 66 or 69 && a[8]==0) flags.Remove(Int(a,4));
                if(i.Bank==2003 && i.ID==14) home=true;
            }
            bool finished=!duelPending || wonFight;
            Check(flags.Contains(heraldRetry)==(cursed && !gone && !wonFight) &&
                flags.Contains(retryLinePending)==flags.Contains(heraldRetry),"Retry state");
            Check(spoke==(!retry && !gone) && hostile==duelPending && waited==duelPending &&
                bar==!finished && home==finished && flags.Contains(finalClear)==finished &&
                flags.Contains(Top(1))==finished && flags.Contains(heraldSlain)==(!gone && cursed && wonFight),"Court resolution");
        }
    }
}
