using SoulsFormats;
partial class Program
{
    static void CheckHall(EMEVD s,MSBE map,BND4 archive)
    {
        CheckInquisition(s,map,archive);
        var ctor=s.Events.Single(e=>e.ID==0).Instructions;
        foreach(int id in new[]{hallFight,hallCall,hallStart,hallLoot,returnFromHall})
        {
            var e=s.Events.Single(x=>x.ID==id);
            Check(ctor.Count(i=>i.Bank==2000 && i.ID==0 && Int(i.ArgData,4)==id)==1 &&
                e.RestBehavior==EMEVD.Event.RestBehaviorType.Restart,"Hall init "+id);
            foreach(var i in e.Instructions)
            {
                Check(coopLengths.Value.TryGetValue((i.Bank,i.ID),out var sizes) && sizes.Contains(i.ArgData.Length),
                    "Hall opcode "+i.Bank+"/"+i.ID);
                if(i.Bank==1003 && i.ID==101)
                    Check(e.Instructions.Count(j=>j.Bank==1014 && j.ID==i.ArgData[0])==1,"Hall branch");
            }
        }
        Check(!ctor.Any(i=>i.Bank==2000 && i.ID==0 && Int(i.ArgData,4)==11102620),"Native hall exit conflict");
        var scene=s.Events.Single(x=>x.ID==hallFight).Instructions;
        var enter=s.Events.Single(x=>x.ID==hallStart).Instructions;
        Check(enter.Any(i=>i.Bank==3 && i.ID==2 && Int(i.ArgData,8)==lowerHall) &&
            scene.Any(i=>i.Bank==2007 && i.ID==4 && Int(i.ArgData)==twistedLine),"Landing dialogue");
        foreach(int flag in new[]{darkPath,hallWon,inquisitionWon,churchFight})
            Check(scene.Any(i=>i.Bank==1003 && i.ID==101 && Int(i.ArgData,4)==flag && i.ArgData[1]==1 &&
                i.ArgData[0]==(flag==darkPath?3:flag==churchFight?5:1)),"Hall route "+flag);
        foreach(int flag in new[]{hallFree,hallDead})
            Check(s.Events.Single(x=>x.ID==returnFromHall).Instructions.Any(i=>i.Bank==3 && i.ID==0 &&
                Int(i.ArgData,4)==flag && i.ArgData[0]==255),"Manual exit route "+flag);
        var call=s.Events.Single(x=>x.ID==hallCall).Instructions;
        var hp=call.Single(i=>i.Bank==4 && i.ID==2 && i.ArgData[0]==0);
        Check(Int(hp.ArgData,4)==twisted && hp.ArgData[8]==3 && BitConverter.ToSingle(hp.ArgData,12)==.5f &&
            call.Any(i=>i.Bank==4 && i.ID==2 && i.ArgData[8]==5 && Int(i.ArgData,12)==0),"Living boss below half");
        for(int n=1;n<=2;n++)
            Check(call.Count(i=>i.Bank==2004 && i.ID==5 && Int(i.ArgData)==twisted+n && i.ArgData[4]==1)==1 &&
                scene.Last(i=>i.Bank==2004 && i.ID==5 && Int(i.ArgData)==twisted+n).ArgData[4]==0,"Shadow lifetime");
        var award=s.Events.Single(x=>x.ID==hallLoot).Instructions;
        Check(award.Any(i=>i.Bank==1003 && i.ID==101 && Int(i.ArgData,4)==soulReceived) &&
            award.Count(i=>i.Bank==2003 && i.ID==4 && Int(i.ArgData)==soulLot)==1 &&
            award.Count(i=>i.Bank==2004 && i.ID==8 && Int(i.ArgData,4)==soulPayout)==1,"Hall award");
        int Value(string t,int key,string name)=>Convert.ToInt32(Table(t,archive).Rows.Single(r=>r.ID==key)[name].Value);
        var stats=Table("NpcParam",archive);
        var kits=Table("CharaInitParam",archive);
        for(int n=0;n<3;n++)
        {
            var actor=map.Parts.Enemies.Single(x=>x.EntityID==twisted+n);
            var npc=stats.Rows.Single(r=>r.ID==actor.NPCParamID);
            var kit=kits.Rows.Single(r=>r.ID==actor.CharaInitID);
            Check(actor.CollisionPartName=="h016000" && actor.TalkID==0 && actor.ThinkParamID>=thinkBase &&
                Convert.ToInt32(kit["equip_Wep_Right"].Value)==(n==0?hallBlade+5:1010006) &&
                Convert.ToInt32(kit["soulLv"].Value)==80 &&
                Convert.ToInt32(npc["hp"].Value)==(n==0?6000:800) &&
                Convert.ToInt32(npc["spEffectID4"].Value)==purple && Convert.ToInt32(npc["getSoul"].Value)==0,"Hall actor "+n);
        }
        var weapons=Table("EquipParamWeapon",archive);
        int Art(int id)=>Convert.ToInt32(weapons.Rows.Single(r=>r.ID==id)["swordArtsParamId"].Value);
        Check(Art(hallBlade)==Art(riversOfBlood) && Art(doomedKatana)==doubleSlash &&
            Value("SpEffectVfxParam",purple,"phantomParamOverwriteId")==hallTint &&
            Value("PhantomParam",hallTint,"edgeColorB")==221,"Boss weapon and shader");
        Check(Value("SpEffectParam",soulPayout,"soul")==100000 && Value("ItemLotParam_map",soulLot,"lotItemId01")==darkSoul &&
            Value("EquipParamGoods",darkSoul,"refId_default")==-1,"Dark soul reward");
    }
}
