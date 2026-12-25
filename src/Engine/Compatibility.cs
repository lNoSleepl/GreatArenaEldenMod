using SoulsFormats;
using System.Security.Cryptography;
using System.Diagnostics;

internal sealed class CompatibilityReport
{
    readonly List<string> lines = new();
    int errors;
    public bool Healthy => errors==0;
    public void Inspect(string label,Action action)
    {
        try { action(); lines.Add("[OK] "+label); }
        catch(Exception e) { errors++; lines.Add($"[ERROR] {label}: {e.GetBaseException().Message}"); }
    }
    public void Finish()
    {
        lines.Add($"Compatibility: {errors} error(s).");
        File.WriteAllLines("GreatBattle-Compatibility.log",lines);
        foreach(var line in lines.Where(s=>!s.StartsWith("[OK] "))) Console.WriteLine(line);
        if(errors!=0) throw new InvalidDataException("See work/GreatBattle-Compatibility.log");
    }
    public static string Hash(string file)
    {
        using var stream=File.OpenRead(file);
        return Convert.ToHexString(SHA256.HashData(stream));
    }
}

partial class Program
{
    static void Preflight()
    {
        var report=new CompatibilityReport();
        var expected=Content.Build;
        var exe=Path.Combine(game,"eldenring.exe");
        var regulation=Path.Combine(game,"regulation.bin");
        report.Inspect($"Native modules: TitleBridge and CoopLog, executable {expected.ExecutableVersion}",()=>{
            var v=FileVersionInfo.GetVersionInfo(exe);
            string version=$"{v.FileMajorPart}.{v.FileMinorPart}.{v.FileBuildPart}.{v.FilePrivatePart}";
            if(version!=expected.ExecutableVersion || CompatibilityReport.Hash(exe)!=expected.ExecutableSHA256)
                throw new InvalidDataException($"Unsupported executable ({version}). Native compatibility must be reviewed.");
        });
        report.Inspect($"regulation.bin {expected.Version}",()=>{
            if(CompatibilityReport.Hash(regulation)!=expected.RegulationSHA256)
                throw new InvalidDataException("Unrecognized regulation.bin");
            reg=SFUtil.DecryptERRegulation(regulation);
            Check(reg.Version==expected.Version,"Unsupported regulation "+reg.Version);
        });
        report.Inspect("Save IDs, progression and event flags",FlagRegistry.Validate);
        report.Inspect("Catalog, roster, modes and balance",CheckRoster);
        if(reg==null || !report.Healthy) { report.Finish(); return; }
        var indexed=new Dictionary<string,HashSet<int>>();
        void Row(string table,int id)
        {
            if(!indexed.TryGetValue(table,out var rows))
                indexed[table]=rows=Table(table,reg).Rows.Select(r=>r.ID).ToHashSet();
            Check(rows.Contains(id),$"Missing {table} row {id}");
        }
        foreach(var group in pool.GroupBy(kv=>kv.Value.Map))
        {
            MSBE source=null;
            report.Inspect("Source "+group.Key,()=>source=Map(group.Key));
            if(source==null) continue;
            foreach(var (id,unit) in group)
                report.Inspect($"Enemy {id} on {unit.Map}",()=>{
                    Row("NpcParam",unit.Param);
                    Row("NpcThinkParam",unit.Think);
                    Check(source.Parts.Enemies.Any(e=>e.NPCParamID==unit.Param && e.ThinkParamID==unit.Think &&
                        e.ModelName==$"c{unit.Param/10000:D4}"),"NPC/AI binding changed");
                });
        }
        foreach(var (t,a) in Battles())
            report.Inspect($"Arena {a.Id} ({a.Map}, anchor {a.Anchor})",()=>{
                var map=Map(a.Map);
                Row("SpEffectParam",a.Scale);
                Check(map.Parts.Enemies.Count(e=>e.EntityID==a.Anchor)==1 && map.Parts.Players.Count>0,"Missing anchor or spawn");
                var script=Script(a.Map);
                var occupied=script.Events.Select(e=>e.ID).ToHashSet();
                foreach(int offset in Enumerable.Range(ArenaOffset.Battle,10)
                    .Concat(Enumerable.Range(ArenaOffset.Position+1,a.Waves.Length))
                    .Concat(Enumerable.Range(2471,15))
                    .Concat(new[]{ArenaOffset.Relay,ArenaOffset.HeraldDeath,ArenaOffset.Trace,ArenaOffset.Monitor}))
                    Check(!occupied.Contains(a.Base+offset),"Event conflict "+(a.Base+offset));
                var ids=map.Parts.GetEntries().Select(p=>(int)p.EntityID)
                    .Concat(map.Regions.GetEntries().Select(p=>(int)p.EntityID)).ToHashSet();
                if(a.AshTier>0)
                {
                    ids.UnionWith(map.Parts.GetEntries().SelectMany(p=>p.EntityGroupIDs).Select(x=>(int)x));
                    ids.UnionWith(map.Events.GetEntries().Select(e=>(int)e.EntityID));
                    foreach(int id in Enumerable.Range(a.SpawnBase+extraActor,ArenaOffset.Zones-extraActor))
                        Check(!ids.Contains(id),"Party spawn ID conflict "+id);
                }
                var created=Enumerable.Range(a.SpawnBase+ArenaOffset.Actors,a.Waves.Sum(w=>w.Length))
                    .Concat(Enumerable.Range(a.SpawnBase+ArenaOffset.Zones,8))
                    .Concat(Enumerable.Range(a.SpawnBase+a.PartyZones,places))
                    .Append(a.Base+ArenaOffset.PlayerEntry).Append(ArrivalZone(a));
                var variants = Enumerable.Range(1,a.Waves.Length).Where(w=>a.Variants[w-1]!=null)
                    .SelectMany(w=>Enumerable.Range(Alternative(a,w,1),8));
                if(t==0) Check(!ids.Contains(courtHerald) && !ids.Contains(heraldEnemy),"Court actors");
                foreach(var id in created.Concat(variants)) Check(!ids.Contains(id),"Map ID conflict "+id);
            });
        foreach(var (key,item) in catalog.Items)
            report.Inspect("Item "+key,()=>Row(equipTables[item.Type],item.Id));
        foreach(var tier in loot.Tiers)
            report.Inspect("Rewards "+tier.Tier,()=>{
                foreach(int id in new[]{tier.Rune,tier.Stone,tier.Somber}) Row("EquipParamGoods",id);
            });
        report.Inspect("Hardcore trophies and retreat",()=>{
            Row("EquipParamGoods",memoryOfGrace);
            Row("EquipParamProtector",pumpkinBase);
            foreach(bool ash in new[]{false,true})
                Check(relics.Where(r=>r.Ash==ash).Select(r=>r.Tier).SequenceEqual(Enumerable.Range(1,lastStage)),"Missing relic tier");
            Check(relics.Where(r=>r.Ash).Select(r=>r.Claim).SequenceEqual(Enumerable.Range(11100491,7))
                && relics.Where(r=>r.Ash).All(r=>FlagRegistry.Additional.Contains(r.Claim)),"Ash trophy save flags");
            foreach(int id in new[]{320810,320811,320812,320814,320815,320816,330010,312310,340900,320200,321800,330500})
                Row("SpEffectParam",id);
            foreach(var relic in relics) Row(relic.TableName,relic.Source);
        });
        report.Inspect("Katana and court encounter",()=>{
            Check(bladeTaken==11100510 && trialWon==11100498 &&
                Enumerable.Range(bladeTaken,6).Append(trialWon).All(FlagRegistry.Additional.Contains),"Doomed save flags");
            foreach(int id in new[]{9000000,9030000}) Row("EquipParamWeapon",id);
            Row("SwordArtsParam",doubleSlash);
            var slash=Table("EquipParamGem",reg).Rows.Single(r=>r.ID==11200);
            Check(Convert.ToInt32(slash["swordArtsParamId"].Value)==doubleSlash &&
                Convert.ToInt32(slash["canMountWep_katana"].Value)==1,"Double Slash katana compatibility");
            Row("SpEffectParam",5121800);
            Row("NpcParam",543850079);
            Row("NpcThinkParam",543850000);
            Row("CharaInitParam",23180);
            foreach(int armor in new[]{930000,1940100,880200,880300}) Row("EquipParamProtector",armor);
            Check(FlagRegistry.Additional.Contains(strangerMet),"Stranger greeting flag");
            var roundtable=Map(hub);
            Check(roundtable.Events.Treasures.Count(t=>t.ItemLotID==11100000 && t.TreasurePartName=="AEG099_600_9000")==1 &&
                roundtable.Parts.Assets.Count(a=>a.EntityID==11101570)==1 &&
                roundtable.Parts.Assets.Count(a=>a.EntityID==11101573)==1 &&
                roundtable.Models.Assets.Any(m=>m.Name=="AEG099_990") &&
                !roundtable.Parts.Assets.Any(a=>a.ModelName=="AEG099_990" && a.InstanceID==9700),"Lower corridor pickup");
            var intro=Map(chapel);
            Check(intro.Events.Treasures.Any(t=>t.TreasurePartName=="AEG099_990_9001" && t.ItemLotID==10010010) &&
                intro.Parts.Assets.Any(a=>a.Name=="AEG099_990_9001" && a.ModelName=="AEG099_990" && a.EntityID==0),
                "Floor pickup template");
            Check(!Script(hub).Events.Any(e=>e.ID==warningEvent),"Blade warning event collision");
        });
        report.Inspect("Roundtable glow and lighting",()=>{
            float Exposure(string file)=>Convert.ToSingle(GPARAM.Read(Get($"param/drawparam/{file}.gparam.dcx")).Params
                .Single(p=>p.Key=="Tone Map[Yebis]").Fields.Single(f=>f.Key=="GS Presents - ToneMap-Exposure").Values.First().Value);
            Check(Exposure("m00_00_0001_commonevent")<Exposure("m11_10_0000"),"Expected lower exposure in the alternate Hold");
            Check(BND4.Read(Get(hubFxPath)).Files.Any(f=>f.Name.EndsWith("f000811100.fxr")) &&
                File.Exists(sb+"FXR/fxr_schema.json"),"Table effect and FXR schema");
            Check(!Script(hub).Events.Any(e=>e.ID==darkGraceEvent),"Black grace event collision");
        });
        report.Inspect("Starting weapons and class attributes",()=>{
            Row("EquipParamWeapon",2000000);
            Row("SpEffectParam",310000);
            Row("SpEffectParam",duelRecovery);
            Check(FlagRegistry.Additional.Contains(fellToMalenia),"Prologue death flag");
            for(int c=0;c<10;c++) Row("CharaInitParam",3000+c);
            Check(!indexed["EquipParamWeapon"].Any(id=>id>=dullBlade && id<dullBlade+10000),"Dulled Blade ID range");
            Check(!Table("ItemLotParam_map",reg).Rows.Any(x=>x.ID==legacyBladeLot),"Legacy blade award");
            Check(FlagRegistry.Additional.Contains(armedKit) && armedKit==11100499,"Armed kit save flag");
        });
        report.Inspect("Roundtable and prologue",()=>{
            var roundtable=Map(hub);
            foreach(var actor in Enumerable.Range(0,guardSlot+1).Select(Actor))
                Check(actor.Position.Length==3 && roundtable.Parts.Enemies.Count(e=>e.EntityID==actor.Source)==1,"Hub actor "+actor.Source);
            Check(roundtable.Parts.Assets.Single(a=>a.EntityID==balconyBarrier).ModelName=="AEG099_235" &&
                !roundtable.Parts.GetEntries().Any(p=>p.EntityID==balconyGuard) &&
                !roundtable.Regions.GetEntries().Any(r=>r.EntityID is lowerHall or balconyLanding),"Balcony doorway and IDs");
            var water=Map(sea);
            Check(water.Parts.Enemies.Any(e=>e.EntityID==world.DuelAnchor) && water.Parts.Players.Any(e=>e.EntityID==world.DuelPlayer) &&
                water.Regions.GetEntries().Any(e=>e.EntityID==world.DuelRegion),"Prologue spawn");
            var source=Map(haligtree);
            Check(source.Parts.Enemies.Any(e=>e.EntityID==world.DuelSource),"Prologue template");
            var ids=Script(haligtree).Events.Select(e=>e.ID).ToHashSet();
            Check(world.DuelHelpers.Length==2 && world.DuelHelpers.Append(world.DuelPhase).All(i=>ids.Contains(i)),"Prologue events");
            foreach(var m in new[]{hub,sea,haligtree,chapel})
            {
                var script=Script(m);
                foreach(int id in FlagRegistry.Additional) Check(!script.Events.Any(e=>e.ID==id),$"Extension overlaps event {id}");
            }
            foreach(int id in new[]{6102,6103}) Row("ActionButtonParam",id);
        });
        foreach(var f in new[]{graceTalk,talkPath,fieldArchive})
            report.Inspect("Dialogue "+f,()=>BND4.Read(Get(f)));
        foreach(var lang in new[]{"rusru","engus"})
        foreach(var suffix in new[]{"","_dlc01","_dlc02"})
        foreach(var kind in new[]{"item","menu"})
        {
            string f=$"msg/{lang}/{kind}{suffix}.msgbnd.dcx";
            report.Inspect(f,()=>BND4.Read(Get(f)));
        }
        report.Finish();
    }
}
