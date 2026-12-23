using SoulsFormats;
partial class Program
{
    record Relic(int Tier,bool Charm,int Source,int Item,int Effect,string Ru,string En,string Bonus,string Stats,string Lore,string Story)
    {
        public bool Ash { get; init; }
        public int LotId => TrophyLot(Tier,Ash);
        public string TableName => Charm?"EquipParamAccessory":"EquipParamProtector";
        public int Claim => Ash ? FlagRegistry.Start("rewards.ash")+Tier-1 : claimBase+Tier;
    }
    // Preserve the released lot numbers even if another path is added.
    static int TrophyLot(int t,bool ash)=>pumpkinLot+10*((ash?7:0)+t);
    static readonly Relic[] relics=Content.Read<Relic[]>("Content/Rewards/Relics")
        .Concat(Content.Read<Relic[]>("Content/Rewards/AshRelics").Select(r=>r with { Ash=true }))
        .OrderBy(r=>r.Ash).ThenBy(r=>r.Tier).ToArray();
    static void RelicText(bool ru,Action<int,int,string> change)
    {
        foreach(var r in relics)
        {
            int f=r.Charm?13:12;
            string stats=ru?r.Bonus:r.Stats;
            change(f,r.Item,ru?r.Ru:r.En);
            change(f+10,r.Item,stats);
            change(f+14,r.Item,(ru?r.Lore:r.Story)+"\n\n"+stats);
        }
    }
    static void BindTrophy(PARAM.Row item)
    {
        Set(item,"rarity",3);
        Set(item,"sellValue",-1);
        Set(item,"isDrop",0);
        Set(item,"isDiscard",0);
        Set(item,"disableMultiDropShare",1);
    }
    static void Damage(PARAM.Row row,float scale)
    {
        foreach(var type in new[]{"physics","magic","fire","thunder","dark"})
            row[type+"AttackRate"].Value=scale;
    }
    static void AddAshPassive(Relic r,PARAM.Row item)
    {
        if(r.Charm)
        {
            Set(item,"accessoryGroup",r.Item-80000);
            Set(item,"compTrophySedId",-1);
            for(int i=1;i<=4;i++) Set(item,"residentSpEffectId"+i,0);
        }
        else
        {
            Set(item,"residentSpEffectId2",-1);
            Set(item,"residentSpEffectId3",-1);
        }
        // Keep the native attack filters, timing and HP condition on private copies.
        PARAM.Row Effect(int source,int offset=0)=>CopyRow("SpEffectParam",source,r.Effect+offset);
        void Scale(PARAM.Row p,string prefix,float rate)
        {
            foreach(string who in new[]{"Player","Enemy"})
            foreach(string kind in new[]{"Physics","Magic","Fire","Thunder","Dark"})
                p[prefix+who+"DmgCorrectRate_"+kind].Value=rate;
        }
        switch(r.Tier)
        {
            case 1:
                // A helm has three slots. Use the three timed stages of the winged
                // insignia, omitting its fourth, zero-duration refresh effect.
                float[] rates={1.10f,1.17f,1.25f};
                for(int i=0;i<rates.Length;i++)
                {
                    if(i>0) Set(item,"residentSpEffectId"+(i+1),r.Effect+i);
                    var trigger=Effect(320810+i,i);
                    var buff=Effect(320814+i,3+i);
                    Set(trigger,"accumuOverFireId",buff.ID);
                    Scale(buff,"atk",rates[i]);
                }
                break;
            case 2: Damage(Effect(330010),1.20f); break;
            case 3: Damage(Effect(312310),1.25f); break;
            case 4: Scale(Effect(340900),"def",0.50f); break;
            case 5:
                var fire=Effect(320200);
                foreach(string who in new[]{"Player","Enemy"})
                {
                    fire["def"+who+"DmgCorrectRate_Physics"].Value=1f;
                    fire["atk"+who+"DmgCorrectRate_Fire"].Value=1.30f;
                }
                break;
            case 6: Scale(Effect(321800),"atk",1.30f); break;
            case 7: Damage(Effect(330500),1.30f); break;
            default: throw new InvalidDataException("Unknown Ash trophy "+r.Tier);
        }
    }
    static void AddRelics()
    {
        PARAM.Row Passive(int id,int source=310000)
        {
            var row=CopyRow("SpEffectParam",source,id);
            row["maxHpRate"].Value=1f;
            Set(row,"iconId",-1);
            return row;
        }
        void Heal(int id,int percent)
        {
            var heal=Passive(id,350301);
            Set(heal,"changeHpRate",-percent);
            Set(heal,"changeHpPoint",0);
        }
        Heal(waveHeal,10);
        Heal(rescueHeal,35);
        foreach(var r in relics)
        {
            var item=CopyRow(r.TableName,r.Source,r.Item);
            BindTrophy(item);
            Set(item,"sortId",Convert.ToInt32(item["sortId"].Value)+1);
            Set(item,r.Charm?"refId":"residentSpEffectId",r.Effect);
            Lot(r.LotId,r.Item,1,r.Charm?4:3);
            Set(Tab("ItemLotParam_map").Rows.Single(x=>x.ID==r.LotId),"getItemFlagId",r.Claim);
            if(r.Ash)
            {
                AddAshPassive(r,item);
                continue;
            }
            var p=Passive(r.Effect);
            switch(r.Tier)
            {
                case 1:
                    p["maxStaminaRate"].Value=1.15f;
                    Set(p,"staminaRecoverChangeSpeed",9);
                    Set(p,"addDexterityStatus",5);
                    break;
                case 2:
                    item["toughnessCorrectRate"].Value=Convert.ToSingle(item["toughnessCorrectRate"].Value)+0.020f;
                    p["motionInterval"].Value=1f;
                    Set(p,"changeHpPoint",-5);
                    foreach(string who in new[]{"Player","Enemy"})
                        p["def"+who+"DmgCorrectRate_Physics"].Value=0.90f;
                    break;
                case 3:
                    p["physicsAttackRate"].Value=1.10f;
                    Set(item,"residentSpEffectId2",898013);
                    Damage(Passive(898013,320900),1.25f);
                    Heal(898023,3);
                    break;
                case 4:
                    Set(p,"changePoisonResistPoint",150);
                    Set(p,"changeDiseaseResistPoint",150);
                    Set(p,"changeCurseResistPoint",100);
                    Set(item,"residentSpEffectId1",898016);
                    var guard=Passive(898016,340800);
                    Set(guard,"conditionHp",40);
                    foreach(string who in new[]{"Player","Enemy"})
                    foreach(string type in new[]{"Physics","Magic","Fire","Thunder","Dark"})
                        guard["def"+who+"DmgCorrectRate_"+type].Value=0.85f;
                    break;
                case 5:
                    p["equipWeightChangeRate"].Value=1.30f;
                    p["saAttackPowerRate"].Value=1.25f;
                    Set(p,"changeSuperArmorPoint",20);
                    break;
                case 6: break; // Marker for the local arena event.
                case 7:
                    p["maxHpRate"].Value=1.15f;
                    foreach(string stat in new[]{"LifeForce","Endure","Strength","Dexterity","Willpower","Magic","Faith","Luck"})
                        Set(p,"add"+stat+"Status",10);
                    Damage(p,1.20f);
                    Set(item,"residentSpEffectId2",898020);
                    var regen=Passive(898020);
                    regen["motionInterval"].Value=1f;
                    Set(regen,"changeMpPoint",-2);
                    break;
            }
        }
    }
}
