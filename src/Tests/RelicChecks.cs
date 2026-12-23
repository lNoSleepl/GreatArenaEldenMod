using SoulsFormats;
partial class Program
{
    static void CheckRelics(BND4 archive,Dictionary<int,PARAM.Row> lots,EMEVD.Event settlement,bool online)
    {
        int V(PARAM.Row row,string key)=>Convert.ToInt32(row[key].Value);
        var effects=Table("SpEffectParam",archive).Rows.ToDictionary(x=>x.ID);
        var items=relics.Select(r=>r.TableName).Distinct().ToDictionary(name=>name,name=>Table(name,archive));
        Check(relics.Select(r=>r.Tier).SequenceEqual(Enumerable.Range(1,stageCount-1)),"Hardcore trophy coverage");
        void Bound(PARAM.Row row)=>Check(V(row,"rarity")==3 && V(row,"sellValue")==-1 && V(row,"isDrop")==0
            && V(row,"isDiscard")==0 && V(row,"disableMultiDropShare")==1,"Trophy binding "+row.ID);
        Bound(items["EquipParamProtector"].Rows.Single(x=>x.ID==pumpkinHelm));
        foreach(var r in relics)
        {
            var row=items[r.TableName].Rows.Single(x=>x.ID==r.Item);
            Bound(row);
            Check(V(row,r.Charm?"refId":"residentSpEffectId")==r.Effect && effects.ContainsKey(r.Effect),"Trophy passive");
            int id=TrophyLot(r.Tier);
            var lot=lots[id];
            Check(V(lot,"lotItemId01")==r.Item && V(lot,"lotItemCategory01")== (r.Charm?4:3)
                && V(lot,"lotItemNum01")==1 && V(lot,"lotItemBasePoint01")==1000
                && lots.Values.Single(x=>V(x,"getItemFlagId")==r.Claim).ID==id && !lots.ContainsKey(id+1),"Unique trophy "+id);
            Check(settlement.Instructions.Count(i=>i.Bank==2003 && i.ID==(online?36:4) && Int(i.ArgData)==id)==1,"Trophy recipients "+id);
        }
        void Stat(int id,string field,float expected)=>Check(Math.Abs(Convert.ToSingle(effects[id][field].Value)-expected)<0.0001f,"Trophy "+id+" "+field);
        Stat(898010,"maxStaminaRate",1.15f);
        Stat(898010,"staminaRecoverChangeSpeed",9);
        Stat(898010,"addDexterityStatus",5);
        Stat(898011,"changeHpPoint",-5);
        Stat(898011,"defEnemyDmgCorrectRate_Physics",0.90f);
        Stat(898012,"physicsAttackRate",1.1f);
        Stat(898013,"physicsAttackRate",1.25f);
        Stat(898023,"changeHpRate",-3);
        Stat(heartEffect,"changePoisonResistPoint",150);
        Stat(heartEffect,"changeCurseResistPoint",100);
        Stat(898016,"conditionHp",40);
        Stat(898016,"defEnemyDmgCorrectRate_Magic",0.85f);
        Stat(898017,"equipWeightChangeRate",1.3f);
        Stat(898017,"saAttackPowerRate",1.25f);
        Stat(898017,"changeSuperArmorPoint",20);
        Stat(featherEffect,"maxHpRate",1);
        Stat(898019,"maxHpRate",1.15f);
        Stat(898019,"magicAttackRate",1.2f);
        Stat(898020,"changeMpPoint",-2);
        Stat(waveHeal,"changeHpRate",-10);
        Stat(rescueHeal,"changeHpRate",-35);
        Console.WriteLine("VERIFIED 8 bound hardcore trophies, separate claims and effects, online="+online);
    }
    static void CheckRelicEvents(EMEVD arena,int start)
    {
        var ctor=arena.Events.Single(e=>e.ID==0);
        var kills=arena.Events.Single(e=>e.ID==start+2426);
        var calls=arena.Events.SelectMany(e=>e.Instructions)
            .Where(i=>i.Bank==2000 && i.ID==0 && Int(i.ArgData,4)==start+2426).ToList();
        Check(calls.Count>=15 && calls.Select(i=>Int(i.ArgData)).Distinct().Count()==calls.Count
            && calls.All(i=>Int(i.ArgData,8)>0) && kills.Parameters.Count==2
            && kills.Instructions.Any(i=>i.Bank==2004 && i.ID==8 && Int(i.ArgData,4)==898023),"Death heal hooks");
        foreach(int n in Enumerable.Range(2470,15).Append(2425))
        {
            int id=start+n;
            Check(ctor.Instructions.Count(i=>i.Bank==2000 && i.ID==0 && Int(i.ArgData,4)==id)==1,"Relic initialization");
            var code=arena.Events.Single(e=>e.ID==id).Instructions;
            Check(code[0].Bank==2000 && code[0].ID==2 && code[0].ArgData[0]==0,"Local relic");
            bool rescue=n==2425;
            Check(code.Any(i=>i.Bank==4 && i.ID==5 && Int(i.ArgData,8)==(rescue?featherEffect:heartEffect)),"Equipment gate");
            Check(Int(code.Single(i=>i.Bank==2004 && i.ID==8).ArgData,4)==(rescue?rescueHeal:waveHeal),"Local heal");
            if(!rescue)
            {
                Check(Int(code.Single(i=>i.Bank==3 && i.ID==0).ArgData,4)==cleared+n-2470,"Heal once per wave");
                continue;
            }
            Check(code.Any(i=>i.Bank==1003 && i.ID==2 && Int(i.ArgData,4)==featherSpent)
                && code.Single(i=>i.Bank==2003 && i.ID==66 && Int(i.ArgData,4)==featherSpent).ArgData[8]==1,"Feather charge");
            Check(code.Where(i=>i.Bank==2004 && i.ID==12).Select(i=>i.ArgData[4]).SequenceEqual(new byte[]{1,0,0})
                && code.Where(i=>i.Bank==2004 && i.ID==15).Select(i=>i.ArgData[4]).SequenceEqual(new byte[]{1,0})
                && BitConverter.ToSingle(code.Single(i=>i.Bank==1001 && i.ID==0).ArgData)==3f,"Feather protection");
        }
    }
}
