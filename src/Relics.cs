using SoulsFormats;
partial class Program
{
    record Relic(int Tier,int Source,int Item,int Effect,string Ru,string En,string Bonus,string Stats,string Lore,string Story)
    {
        public bool Charm => Tier is 4 or 5 or 6;
        public string TableName => Charm?"EquipParamAccessory":"EquipParamProtector";
        public int Claim => claimBase+Tier;
    }
    static int TrophyLot(int t)=>pumpkinLot+10*t;
    static readonly Relic[] relics=Content.Read<Relic[]>("Content/Rewards/Relics").OrderBy(r=>r.Tier).ToArray();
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
    static void AddRelics()
    {
        PARAM.Row Passive(int id,int source=310000)
        {
            var row=CopyRow("SpEffectParam",source,id);
            row["maxHpRate"].Value=1f;
            Set(row,"iconId",-1);
            return row;
        }
        void Damage(PARAM.Row row,float scale)
        {
            foreach(var type in new[]{"physics","magic","fire","thunder","dark"})
                row[type+"AttackRate"].Value=scale;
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
            Lot(TrophyLot(r.Tier),r.Item,1,r.Charm?4:3);
            Set(Tab("ItemLotParam_map").Rows.Single(x=>x.ID==TrophyLot(r.Tier)),"getItemFlagId",r.Claim);
        }
    }
}
