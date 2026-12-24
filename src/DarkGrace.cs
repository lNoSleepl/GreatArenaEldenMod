using SoulsFormats;
partial class Program
{
    const int darkCenter=11102160, darkGraceEvent=11102616, darkGlow=811109;
    const string hubFxPath="sfx/sfxbnd_m11.ffxbnd.dcx";

    static void DarkGrace(MSBE map,EMEVD script)
    {
        var gold=map.Regions.SFX.Single(r=>r.EntityID==11102100 && r.EffectID==811100);
        Check(!map.Regions.GetEntries().Any(r=>r.EntityID==darkCenter),"Black grace region collision");
        var shade=(MSBE.Region.SFX)gold.DeepCopy();
        shade.RegionID=map.Regions.GetEntries().Max(r=>r.RegionID)+1;
        shade.EntityID=darkCenter;
        shade.Name="GreatBattle_BlackGrace";
        shade.EffectID=darkGlow;
        shade.StartDisabled=1;
        map.Regions.SFX.Add(shade);
        BuildDarkGlow();
        BuildHoldLighting();

        // Run after the native choice of normal or burned table. Keep the grace
        // actor, registration, collision, menu and respawn point entirely intact.
        ev=script.Events.Single(e=>e.ID==50);
        Init(darkGraceEvent);
        New(script,darkGraceEvent,false,restartOnRest:true);
        LocalEvent();
        EndIf(heraldSlain,0);
        foreach(int id in new[]{11102100,11102101,darkCenter}) I(2006,1,id,B(0));
        I(2006,2,darkCenter);
        // The Hold's cool, low-exposure lighting preset, independent of the invasion.
        I(2012,11,1,0f);
        Stop();
    }

    const string holdLightPath="param/drawparam/m00_00_0001_commonevent.gparam.dcx";
    static void BuildHoldLighting()
    {
        var light=GPARAM.Read(Get(holdLightPath));
        var exposure=light.Params.Single(p=>p.Key=="Tone Map[Yebis]").Fields
            .Single(f=>f.Key=="GS Presents - ToneMap-Exposure").Values.Single();
        // Normal Hold is 4.2, original invasion preset is 3.6.
        exposure.Value=4.08f;
        Directory.CreateDirectory(target+"param/drawparam");
        light.Write(target+holdLightPath);
    }

    static void BuildDarkGlow()
    {
        var bundle=BND4.Read(Get(hubFxPath));
        const string original="f000811100";
        string replacement=$"f{darkGlow:D9}";
        var source=bundle.Files.Single(f=>f.Name.EndsWith(original+".fxr"));
        var resources=bundle.Files.Single(f=>f.Name.EndsWith(original+".ffxreslist"));
        int next=bundle.Files.Where(f=>f.ID<100000).Max(f=>f.ID)+1;
        Check(!bundle.Files.Any(f=>f.Name.Contains(replacement) || f.ID==400000+next),"Black grace effect collision");
        var fx=FXR.Read(source.Bytes);
        fx.Id=darkGlow;
        var schema=FxrSchema.Load(sb+"FXR/fxr_schema.json");
        var normal=new FxrActionView(schema,fx.AllActions().Single(a=>a.Type==603),FxrGame.ER,fx).GetCurve("blendMode");
        foreach(var action in fx.AllActions().Where(a=>a.Type is 600 or 603 or 604 or 605 or 10012))
        {
            var layer=new FxrActionView(schema,action,FxrGame.ER,fx);
            var color=layer.GetCurve("color1");
            bool rim=action.Type==10012;
            // Additive black disappears. Alpha blend the body, leaving only
            // two faint violet trails so the silhouette reads in dark areas.
            if(!rim) layer.SetCurve("blendMode",normal,null);
            color.ScaleComponent(0,rim ? .05 : 0);
            color.ScaleComponent(1,rim ? .025 : 0);
            color.ScaleComponent(2,rim ? .2 : 0);
            if(action.Type==605) color.ScaleComponent(3,3);
            layer.SetCurve("color1",color,null);
            layer.SetVector("bloomColor",new float[4]);
        }
        bundle.Files.Add(new BinderFile(source.Flags,next,source.Name.Replace(original,replacement),fx.Write()));
        bundle.Files.Add(new BinderFile(resources.Flags,400000+next,resources.Name.Replace(original,replacement),resources.Bytes.ToArray()));
        bundle.Files.Sort((a,b)=>a.ID.CompareTo(b.ID));
        Directory.CreateDirectory(target+"sfx");
        bundle.Write(target+hubFxPath);
    }
}
