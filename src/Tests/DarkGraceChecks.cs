using SoulsFormats;
partial class Program
{
    static void CheckDarkGrace(string root,EMEVD lobby,bool online)
    {
        var exposure=GPARAM.Read(root+holdLightPath).Params.Single(p=>p.Key=="Tone Map[Yebis]").Fields
            .Single(f=>f.Key=="GS Presents - ToneMap-Exposure").Values.Single();
        Check((float)exposure.Value==4.08f,"Adjusted Hold exposure");
        var map=MSBE.Read(root+mapPath(hub));
        var gold=map.Regions.SFX.Single(r=>r.EntityID==11102100);
        var shade=map.Regions.SFX.Single(r=>r.EntityID==darkCenter);
        Check(gold.EffectID==811100 && gold.StartDisabled==0 && shade.StartDisabled==1 &&
            shade.EffectID==darkGlow && shade.Position==gold.Position && shade.Rotation==gold.Rotation &&
            shade.ActivationPartName==gold.ActivationPartName && shade.RegionID!=gold.RegionID,"Table glow placement");
        var pre=lobby.Events.Single(e=>e.ID==50).Instructions.Where(i=>i.Bank==2000 && i.ID==0)
            .Select(i=>Int(i.ArgData,4)).ToList();
        Check(pre.Contains(11102100) && !pre.Contains(11100680) && pre.Count(id=>id==darkGraceEvent)==1 &&
            pre.IndexOf(darkGraceEvent)>pre.IndexOf(11102100),"Load after native lighting, without invasion");
        var handler=lobby.Events.Single(e=>e.ID==darkGraceEvent);
        var code=handler.Instructions;
        Check(handler.RestBehavior==EMEVD.Event.RestBehaviorType.Restart &&
            code.Select(i=>(i.Bank,i.ID)).SequenceEqual(new[]{(2000,2),(1003,2),(2006,1),(2006,1),(2006,1),(2006,2),(2012,11),(1000,4)}) &&
            code[0].ArgData[0]==0 && code[1].ArgData[1]==0 && Int(code[1].ArgData,4)==heraldSlain &&
            code.Skip(2).Take(3).Select(i=>Int(i.ArgData)).SequenceEqual(new[]{11102100,11102101,darkCenter}) &&
            Int(code[5].ArgData)==darkCenter && Int(code[6].ArgData)==1,"Only a personal Herald victory darkens the Hold");
        foreach(var i in code)
            Check(coopLengths.Value.TryGetValue((i.Bank,i.ID),out var sizes) && sizes.Contains(i.ArgData.Length),"Glow instruction layout");
        var travel=lobby.Events.Single(e=>e.ID==launchArena).Instructions;
        int resets=0;
        for(int k=1;k<travel.Count;k++)
        {
            if(travel[k].Bank!=2012 || travel[k].ID!=12) continue;
            var gate=travel[k-1];
            Check(gate.Bank==1003 && gate.ID==1 && gate.ArgData[0]==1 && gate.ArgData[1]==0 &&
                Int(gate.ArgData,4)==heraldSlain && travel[k].ArgData.Length==4 &&
                travel.Skip(k+1).Take(2).Any(i=>i.Bank==2003 && i.ID==14),"Clear lighting before travel");
            resets++;
        }
        Check(resets==stageCount*(online?2:1),"Lighting reset for each destination and player");
        if(root==target) CheckDarkGlow();
        else Check(CompatibilityReport.Hash(root+hubFxPath)==CompatibilityReport.Hash(target+hubFxPath),"Profile glow mismatch");
        Console.WriteLine($"VERIFIED personal black grace, rest, dim Hold and {resets} lighting resets.");
    }

    static void CheckDarkGlow()
    {
        var baseFiles=BND4.Read(Get(hubFxPath)).Files;
        var files=BND4.Read(target+hubFxPath).Files.ToDictionary(f=>f.ID);
        Check(files.Count==baseFiles.Count+2 && baseFiles.All(f=>files[f.ID].Name==f.Name &&
            files[f.ID].Bytes.Span.SequenceEqual(f.Bytes.Span)),"Preserve every native Roundtable effect");
        var added=files.Values.Single(f=>f.Name.EndsWith($"f{darkGlow:D9}.fxr"));
        var resources=files[400000+added.ID];
        Check(resources.Name.EndsWith($"f{darkGlow:D9}.ffxreslist") &&
            resources.Bytes.Span.SequenceEqual(baseFiles.Single(f=>f.Name.EndsWith("f000811100.ffxreslist")).Bytes.Span),"Black grace textures");
        var fx=FXR.Read(added.Bytes);
        var schema=FxrSchema.Load(sb+"FXR/fxr_schema.json");
        int body=0, rims=0;
        foreach(var action in fx.AllActions().Where(a=>a.Type is 600 or 603 or 604 or 605 or 10012))
        {
            var layer=new FxrActionView(schema,action,FxrGame.ER,fx);
            var curve=layer.GetCurve("color1");
            var color=curve.Evaluate(.5f);
            Check(color[3]>0,"Invisible grace layer");
            if(action.Type==10012)
            {
                Check(color[2]>color[0] && color[0]>color[1] && color[2]<.2f,"Soft violet trail");
                rims++;
            }
            else
            {
                Check(layer.GetCurve("blendMode").Evaluate(.5f)[0]==2 && curve.Keyframes.Count>0 &&
                    curve.Keyframes.All(k=>k.Value.Take(3).All(v=>v==0)),"Black alpha blended layer");
                body++;
            }
        }
        Check(fx.Id==darkGlow && body==8 && rims==2,"Black grace layers");
    }
}
