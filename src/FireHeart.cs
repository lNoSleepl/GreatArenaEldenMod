using SoulsFormats;
partial class Program
{
    const int fireHeartHold=11102625, firePulse=898308;
    static int FireItem(int t)=>8980+t;
    static int FireBuff(int t)=>898300+t;
    static int FireLot(int t)=>8989900+10*t;
    static int FireEvent(Arena arena)=>arena==null?fireHeartHold:arena.Base+2494;

    static void FireGoods()
    {
        // The regeneration field is integral. Alternate 4 and 5 per second
        // using a one-second native subeffect every two seconds.
        var pulse=CopyRow("SpEffectParam",310000,firePulse);
        pulse["maxHpRate"].Value=1f;
        pulse["effectEndurance"].Value=1f;
        Set(pulse,"iconId",-1);
        Set(pulse,"staminaRecoverChangeSpeed",1);
        int icon=Convert.ToInt32(Tab("EquipParamGoods").Rows.Single(r=>r.ID==10060)["iconId"].Value);
        for(int t=1;t<=lastStage;t++)
        {
            var item=CopyRow("EquipParamGoods",shadowShard,FireItem(t));
            Set(item,"iconId",icon);
            Set(item,"sortId",Convert.ToInt32(item["sortId"].Value)+t);
            Lot(FireLot(t),item.ID);
            var effect=CopyRow("SpEffectParam",310000,FireBuff(t));
            Set(effect,"iconId",-1);
            effect["maxHpRate"].Value=1.05f;
            if(t>=2)effect["maxStaminaRate"].Value=1.10f;
            if(t>=3){
                Set(effect,"addStrengthStatus",5);
                Set(effect,"addDexterityStatus",5);
            }
            // Effective poise increases by 15% when incoming poise damage is divided by 1.15.
            if(t>=4)effect["toughnessDamageCutRate"].Value=1f/1.15f;
            if(t>=5){
                Set(effect,"staminaRecoverChangeSpeed",4);
                effect["motionInterval"].Value=2f;
                Set(effect,"cycleOccurrenceSpEffectId",firePulse);
            }
            if(t>=6)foreach(string who in new[]{"Player","Enemy"})
                effect["def"+who+"DmgCorrectRate_Physics"].Value=0.95f;
            if(t>=7)effect["physicsAttackRate"].Value=1.10f;
        }
    }

    static string FireText(int id,int t,bool ru)
    {
        string[] rank=["","I","II","III","IV","V","VI","VII"];
        string[] bonuses=ru
            ? ["Максимум ОЗ +5%","Максимум выносливости +10%","Сила и ловкость +5","Баланс +15%",
               "Восстановление выносливости +4,5 ед./с в среднем","Получаемый физический урон −5%","Физический урон +10%"]
            : ["Max HP +5%","Max stamina +10%","Strength and Dexterity +5","Poise +15%",
               "Stamina recovery +4.5/s on average","Physical damage taken −5%","Physical damage dealt +10%"];
        if(id==10)return (ru?"Огненное сердце ":"Heart of Flame ")+rank[t];
        if(id==20)return (ru?"Путь пепла · ":"Path of Ash · ")+bonuses[t-1];
        return (ru?"С каждой победой на новой арене Пути пепла огонь в твоей груди разгорается сильнее.\n\nДействует, пока находится в инвентаре.\n"
            :"The fire in your chest grows stronger with each new arena conquered on the Path of Ash.\n\nActive while held.\n")
            +string.Join("\n",bonuses.Take(t));
    }

    static void FireHeart(EMEVD s,Arena arena=null)
    {
        int id=FireEvent(arena);
        Prefix(s.Events.Single(x=>x.ID==0),()=>Init(id));
        New(s,id,false,restartOnRest:true);
        FireEffect(arena,false);
    }
    static void FireEffect(Arena arena,bool personal)
    {
        LocalEvent();
        bool hold=arena==null;
        if(personal) IfFlag(personalReady);
        else if(hold)
        {
            Wait(1f);
            I(1003,5,B(1),(sbyte)1);
            IfFlag(hubReady);
        }
        // The highest owned rank takes precedence over lower world progress.
        // Only the Hold can grant a new rank. Use the permanent Ash clear, not the shared tier.
        for(int t=lastStage;t>=1;t--)
        {
            I(3,16,(sbyte)t,B(3),FireItem(t),B(1));
            I(1000,101,B(t),B(1),(sbyte)t);
            if(hold)WhenSet(personal?PersonalClear(t,true):Access(t+1,true),()=>{
                Give(FireLot(t));
                I(3,16,(sbyte)0,B(3),FireItem(t),B(1));
                Jump(t);
            });
        }
        Stop();
        for(int t=1;t<=lastStage;t++)
        {
            Label(t);
            // Recover interrupted exchanges without deleting the last owned heart.
            if(hold)for(int lower=1;lower<t;lower++)
            {
                I(3,16,(sbyte)(8+lower),B(3),FireItem(lower),B(1));
                I(1000,1,B(1),B(0),(sbyte)(8+lower));
                I(2003,24,B(3),FireItem(lower),1);
            }
            if(hold)Save();
            I(4,5,(sbyte)0,10000,FireBuff(t),B(0),(sbyte)0,1f);
            for(int lower=1;lower<t;lower++)I(2004,21,10000,FireBuff(lower));
            I(2004,8,10000,FireBuff(t));
            Wait(1f);
            Stop(1);
        }
    }
}
