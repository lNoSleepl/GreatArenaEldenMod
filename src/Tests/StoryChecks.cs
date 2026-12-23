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
        int V(PARAM.Row r,string name)=>Convert.ToInt32(r[name].Value);
        var weapons=Table("EquipParamWeapon",archive).Rows.ToDictionary(w=>w.ID);
        var dull=weapons[dullBlade];
        Check(V(dull,"attackBasePhysics")==70 && V(weapons[2000000],"attackBasePhysics")==110 &&
            V(dull,"equipModelId")==V(weapons[2000000],"equipModelId") && V(dull,"wepType")==3 &&
            V(dull,"properStrength")==8 && V(dull,"properAgility")==8 &&
            V(dull,"correctStrength")==25 && V(dull,"correctAgility")==15 &&
            Enumerable.Range(0,26).All(n=>V(dull,n==0?"originEquipWep":"originEquipWep"+n)==dullBlade),
            "Independent, usable Dulled Blade");
        var award=Table("ItemLotParam_map",archive).Rows.Single(x=>x.ID==legacyBladeLot);
        Check(V(award,"lotItemId01")==dullBlade && V(award,"lotItemCategory01")==2 && V(award,"lotItemNum01")==1 &&
            V(award,"lotItemBasePoint01")==1000,"Legacy blade award");
        var marker=intro.FindIndex(i=>i.Bank==3 && i.ID==16 && Int(i.ArgData,4)==dullBlade);
        Check(marker>0 && intro[marker+1].Bank==1000 && intro[marker+1].ID==1 && intro[marker+1].ArgData[1]==0 &&
            intro[marker+2].Bank==2003 && intro[marker+2].ID==66 && Int(intro[marker+2].ArgData,4)==armedKit,
            "Bind blade ownership before prologue");
        foreach(var i in cleanup.Concat(intro))
            Check(coopLengths.Value.TryGetValue((i.Bank,i.ID),out var lengths) && lengths.Contains(i.ArgData.Length),
                "Prologue layout "+i.Bank+"/"+i.ID);
        for(int c=0;c<10;c++)
        {
            var orig=source.Rows.Single(x=>x.ID==3000+c);
            var current=classes.Rows.Single(x=>x.ID==3000+c);
            var bonus=effects.Rows.Single(x=>x.ID==classBuff+c);
            var kit=Kit(orig);
            var equipped=Kit(current);
            Check(V(current,"soulLv")==1 && equipped.Single(x=>x.id==dullBlade)==(0,dullBlade,1) &&
                (V(current,"equip_Subwep_Right")==dullBlade || V(current,"equip_Subwep_Right3")==dullBlade),
                "One permanent sword in a spare right-hand slot "+c);
            var expected=kit.Select(x=>x.type==0 && x.id<50000000 && V(weapons[x.id],"weaponCategory")!=12
                ? (x.type,x.id+10,x.count) : x).ToArray();
            Check(equipped.Where(x=>x.id!=dullBlade).SequenceEqual(expected),"Upgrade weapons only "+c);
            int primary=V(orig,"equip_Wep_Right");
            Check(V(current,"equip_Wep_Right")==primary+10 &&
                intro.Where(i=>i.Bank==3 && i.ID==4 && (sbyte)i.ArgData[0]==-1-c)
                    .Select(i=>Int(i.ArgData,4)).SequenceEqual(new[]{primary+10,primary}),"Class recognition "+c);
            for(int j=0;j<8;j++)
                Check(V(current,"base"+baseAttributes[j])==10 &&
                    3*V(orig,"base"+baseAttributes[j])==10+V(bonus,"add"+modifiers[j]+"Status"),"Triple class stat "+c);
            Check(main.Count(i=>i.Bank==2004 && i.ID==8 && Int(i.ArgData,4)==classBuff+c)==1,"Duel bonus "+c);
            foreach(bool armed in new[]{false,true})
            {
                var removed=new List<(int,int,int)>();
                var stripped=new List<int>();
                var gifts=new List<int>();
                for(int j=0;j<cleanup.Count;j++)
                {
                    var i=cleanup[j];
                    if((i.Bank==1003 && i.ID==101 && Int(i.ArgData,4)==armedKit && armed==(i.ArgData[1]==1)) ||
                        (i.Bank==1000 && i.ID==103))
                    {
                        j=cleanup.FindIndex(j+1,x=>x.Bank==1014 && x.ID==i.ArgData[0]);
                        Check(j>=0,"Missing cleanup label");
                    }
                    if(i.Bank==1003 && i.ID==1 && Int(i.ArgData,4)!=originFlag+c) j+=i.ArgData[0];
                    if(i.Bank==2004 && i.ID==21) stripped.Add(Int(i.ArgData,4));
                    if(i.Bank==2003 && i.ID==24) removed.Add((i.ArgData[0],Int(i.ArgData,4),Int(i.ArgData,8)));
                    if(i.Bank==2003 && i.ID==4) gifts.Add(Int(i.ArgData));
                }
                Check((armed?expected:kit).SequenceEqual(removed) && stripped.SequenceEqual(new[]{classBuff+c}) &&
                    gifts.SequenceEqual(armed?Array.Empty<int>():new[]{legacyBladeLot}),"Prologue cleanup "+c+" armed="+armed);
            }
        }
        Console.WriteLine("VERIFIED 10 classes, triple attributes, +10 weapons, one Dulled Blade and legacy cleanup "+root);
        Console.WriteLine("VERIFIED sea prologue, two phases, 10 class kits, reset, protected death and credits "+root);
    }
}
