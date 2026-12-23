using SoulsFormats;
partial class Program
{
    static void VerifyStory(string root,BND4 archive)
    {
        var fight=EMEVD.Read(root+evPath(sea));
        var hubScript=EMEVD.Read(root+evPath(hub));
        var intro=EMEVD.Read(root+evPath(chapel)).Events.Single(x=>x.ID==10012609).Instructions;
        var map=MSBE.Read(root+mapPath(sea));
        var position=map.Parts.Players.Single(x=>x.EntityID==seaSpawn).Position;
        var actor=map.Parts.Enemies.Single(x=>x.EntityID==blade);
        Check(position.Y < -700 && actor.ModelName=="c2120" && actor.CollisionPartName=="h008000" &&
            System.Numerics.Vector3.Distance(position,actor.Position) is >10 and <30,"Lower sea duel");
        Check(intro.Any(i=>i.Bank==2003 && i.ID==14 && Int(i.ArgData,4)==seaSpawn),"Prologue travel");
        var cleanup=hubScript.Events.Single(x=>x.ID==finishPrologue).Instructions;
        Check(cleanup[1].Bank==1003 && cleanup[1].ID==2 && cleanup[1].ArgData[1]==0 && Int(cleanup[1].ArgData,4)==duel,"Existing hero protection");
        var events=fight.Events.Where(x=>x.ID>=duelEvent && x.ID<=19002640).ToArray();
        Check(events.Length==5,"Duel event count");
        foreach(var i in events.SelectMany(x=>x.Instructions))
        {
            if(i.Bank==2003 && i.ID is 66 or 69)
                Check(Int(i.ArgData,4)==triumphed,"Unexpected duel flag");
            Check(!(i.Bank==2003 && i.ID is 4 or 16 or 28 or 36),"Arena reward or game ending in prologue");
        }
        var main=events.Single(e=>e.ID==duelEvent).Instructions;
        Check(main.Where(i=>i.Bank==2007 && i.ID==4).Select(i=>Int(i.ArgData)).SequenceEqual(Enumerable.Range(msg+60,6)),"Story and credits");
        Check(events.Single(e=>e.ID==duelEvent+1).Instructions.Any(i=>i.Bank==2003 && i.ID==23 && Int(i.ArgData)==tableSpawn),"Respawn");
        Check(events.Single(e=>e.ID==duelEvent+2).Instructions.Any(i=>i.Bank==2004 && i.ID==12 && Int(i.ArgData)==blade && i.ArgData[4]==0),"Phase two");
        if(root!=target)
        {
            foreach(string f in new[]{evPath(chapel),evPath(sea),mapPath(sea)})
                Check(File.ReadAllBytes(target+f).SequenceEqual(File.ReadAllBytes(root+f)),"Mode-specific duel "+f);
            if(root==HardRoot(false)||root==HardRoot(true))
                Check(hubScript.Events.Single(x=>x.ID==hardWatch).Instructions.Any(i=>i.Bank==3 && i.ID==0 && Int(i.ArgData,4)==duel && i.ArgData[1]==0),"Hardcore prologue exception");
        }
        var source=Table("CharaInitParam",SFUtil.DecryptERRegulation(game+"/regulation.bin"));
        var classes=Table("CharaInitParam",archive);
        var effects=Table("SpEffectParam",archive);
        CheckDoomed(root,archive,hubScript,classes,effects);
        for(int c=0;c<10;c++)
        {
            var orig=source.Rows.Single(x=>x.ID==3000+c);
            var current=classes.Rows.Single(x=>x.ID==3000+c);
            var bonus=effects.Rows.Single(x=>x.ID==classBuff+c);
            var kit=Kit(orig);
            Check(kit.SequenceEqual(Kit(current)) && kit.Length>0,"Class gear "+c);
            for(int j=0;j<8;j++)
                Check(Convert.ToInt32(current["base"+baseAttributes[j]].Value)==10 &&
                    Convert.ToInt32(orig["base"+baseAttributes[j]].Value)==10+Convert.ToInt32(bonus["add"+modifiers[j]+"Status"].Value),"Class stat "+c);
            var removed=new List<(int,int,int)>();
            for(int j=0;j<cleanup.Count;j++)
            {
                var i=cleanup[j];
                if(i.Bank==1003 && i.ID==1 && Int(i.ArgData,4)!=originFlag+c) j+=i.ArgData[0];
                if(i.Bank==2003 && i.ID==24) removed.Add((i.ArgData[0],Int(i.ArgData,4),Int(i.ArgData,8)));
            }
            Check(kit.SequenceEqual(removed),"Remove only the selected kit "+c);
        }
        Console.WriteLine("VERIFIED sea prologue, two phases, 10 class kits, reset, protected death and credits "+root);
    }
}
