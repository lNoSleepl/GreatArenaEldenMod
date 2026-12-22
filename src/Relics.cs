using SoulsFormats;
partial class Program
{
    const int heartEffect=898015, featherEffect=898018, waveHeal=898021, rescueHeal=898022;
    const int featherSpent=11100564, featherArmed=11100565, featherShield=11100566;
    record Relic(int Tier,int Source,int Item,int Effect,string Ru,string En,string Bonus,string Stats,string Lore,string Story)
    {
        public bool Charm => Tier is 4 or 5 or 6;
        public string TableName => Charm?"EquipParamAccessory":"EquipParamProtector";
        public int Claim => 11100570+Tier;
    }
    static int TrophyLot(int t)=>pumpkinLot+10*t;
    static readonly Relic[] relics={
        new(1,860300,8845300,898010,"След алого волка","Red Wolf's Trail",
            "Максимум выносливости +15%, восстановление +9 ед./с, ловкость +5.",
            "Max stamina +15%, stamina recovery +9/s, Dexterity +5.",
            "Алый волк уже был за спиной охотника, когда тот заметил первый след.",
            "By the time the hunter found the first print, the red wolf was behind him."),
        new(2,270100,8846100,898011,"Кора Золотого Древа","Bark of the Golden Tree",
            "Восстанавливает 5 ОЗ/с. Физический урон по владельцу −10%, баланс +20.",
            "Restores 5 HP/s. Physical damage taken −10%, poise +20.",
            "Из каждой зарубки на коре Воплощения Древа Эрд сочится золотая роса.",
            "Golden dew wells in each axe mark on the bark of the Erdtree Avatar."),
        new(3,210200,8847200,898012,"Длани палача Марэ","Marais Executioner's Grasp",
            "Физический урон +10%, критический урон +25%. Гибель врага восполняет 3% ОЗ.",
            "Physical damage +10%, critical damage +25%. Each enemy death restores 3% of max HP.",
            "Колючки впились в ладони палача. С каждым ударом хватка лишь крепла.",
            "Thorns pierced the executioner's palms. Each blow tightened his grip."),
        new(4,1190,88001,heartEffect,"Сердце изъязвлённого духа","Ulcerated Spirit's Heart",
            "Иммунитет +150, жизненная сила +100. В конце волны восстанавливает 10% ОЗ. При ОЗ до 40% снижает урон на 15%.",
            "Immunity +150, vitality +100. Restores 10% of max HP after each wave. Take 15% less damage at 40% HP or lower.",
            "Корни давно истлели, но в тишине между битвами ещё слышен стук сердца.",
            "The roots have rotted away. Between battles, a heartbeat can still be heard."),
        new(5,3001,88002,898017,"Ядро Падающей звезды","Fallingstar Core",
            "Максимальная нагрузка +30%, урон по стойке +25%, баланс +20.",
            "Max equip load +30%, stance damage +25%, poise +20.",
            "Зверь пал. Песок Воющих дюн по-прежнему тянется к его каменному сердцу.",
            "The beast fell. The sands of the Wailing Dunes still rise toward its stony heart."),
        new(6,4080,88003,featherEffect,"Перо последнего вздоха","Feather of the Last Breath",
            "Раз за арену удерживает ОЗ на единице, восполняет 35% ОЗ и дарует 3 секунды неуязвимости.",
            "Once per arena, holds you at 1 HP, restores 35% of max HP and grants 3 seconds of invincibility.",
            "Птица смерти обронила перо. На миг погребальный огонь вспыхнул вновь.",
            "A feather fell from the Deathbird. For a moment the funeral flame flared anew."),
        new(7,510000,8848000,898019,"Корона Звёздной Бездны","Crown of the Starry Abyss",
            "Все характеристики +10, урон +20%, максимум ОЗ +15%. Восстанавливает 2 ОК/с.",
            "All attributes +10, damage +20%, max HP +15%. Restores 2 FP/s.",
            "В пустоте, где исчез Астель, осталась лишь тонкая дуга звёзд.",
            "Where Astel vanished, a slender arc of stars remained.")
    };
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