using SoulsFormats;
partial class Program
{
    const int shadowShard=8998, shadowLot=8989500, shadowGift=898200, redPower=898201, redFill=898202;
    // Scene-only decisions: every wave publishes either success or failure before streaming.
    const int shadowFlags=11102800, shadowRoll=11102840, shadowTrace=11102850;
    static int RedWave(int w)=>shadowFlags+2*(w-1);
    static int ShadowSide(int w)=>11102853+2*(w-1);
    static void ShadowGoods()
    {
        var item=CopyRow("EquipParamGoods",8172,shadowShard);
        foreach(var k in new[]{"isConsume","isDiscard","isDeposit","isDrop","isEquip"}) Set(item,k,0);
        Set(item,"sellValue",-1);
        Set(item,"maxNum",1);
        Set(item,"isOnlyOne",1);
        Lot(shadowLot,shadowShard);
        var buff=CopyRow("SpEffectParam",310000,shadowGift);
        buff["maxHpRate"].Value=1f;
        Set(buff,"iconId",-1);
        foreach(var key in modifiers) Set(buff,"add"+key+"Status",5);
        // Retain the tested red phantom shader without changing team or AI.
        var red=CopyRow("SpEffectParam",18698,redPower);
        red["maxHpRate"].Value=1.2f;
        Damage(red,1.2f);
        var fill=CopyRow("SpEffectParam",350301,redFill);
        Set(fill,"changeHpRate",-100);
        Set(fill,"changeHpPoint",0);
        Set(fill,"iconId",-1);
    }
    static string ShadowText(int id,bool ru)=>id switch {
        10=>ru?"Осколок тьмы":"Shard of Darkness",
        20=>ru?"Повышает все характеристики на 5. Темная душа привлекает кровавых охотников.":"Raises all attributes by 5. A dark soul attracts bloody hunters.",
        _=>ru?"Осколок тьмы, поглотившей Глашатая.\n\nПока осколок при тебе, все характеристики повышены на 5. На каждой волне с вероятностью 20% появляется красный фантом. В бою с боссами тьма вместо этого усиливает их.\n\nУ отмеченных тьмой на 20% больше здоровья и урона."
            :"A shard of the darkness that consumed the Herald.\n\nRaises all attributes by 5 while held. Each wave has a 20% chance to summon a red phantom or empower the bosses instead.\n\nThose marked by darkness have 20% more HP and deal 20% more damage."
    };
    const int shadowHoldEvent=11102618;
    static void ShadowOwner(EMEVD s,int eventId)
    {
        // Arena constructors stop before the vanilla tail on a live run.
        Prefix(s.Events.Single(x=>x.ID==0),()=>Init(eventId));
        New(s,eventId,false,restartOnRest:true);
        ShadowPassive(eventId);
    }
    static void ShadowPassive(int eventId)
    {
        LocalEvent();
        if(eventId==stages[0].Base+2492)
        {
            // A client can lag behind the shared battle script. Listen for
            // the host's kill while this player is in the Court encounter.
            Goto(0,heraldSlain);
            IfFlag(partyReady);
            EndIf(active,0);
            EndIf(arrivalCancelled);
            EndIf(spiritRun);
            EndIf(trialWon);
            IfFlag(trialWon);
            EndIf(spiritRun);
            EndIf(death);
            EndIf(retreat);
            EndIf(wiped);
            EndIf(retired);
            EndIf(darkPath,0);
            Goto(0,heraldSlain);
            Flag(heraldSlain);
            Flag(heraldRetry,0);
            Flag(retryLinePending,0);
            Save();
            Label(0);
        }
        IfFlag(darkPath);
        IfFlag(heraldSlain);
        if(eventId==shadowHoldEvent)
        {
            // The host settles the run. Guests have no local hubReady signal.
            Wait(3.1f);
            IfFlag(hubReady,1,-1);
            I(3,6,(sbyte)-1,(sbyte)1);
            I(0,0,(sbyte)0,B(1),(sbyte)-1);
            I(3,16,(sbyte)1,B(3),shadowShard,B(1));
            I(1000,1,B(1),B(1),(sbyte)1);
            Give(shadowLot);
        }
        I(3,16,(sbyte)0,B(3),shadowShard,B(1));
        I(4,5,(sbyte)0,10000,shadowGift,B(0),(sbyte)0,1f);
        I(2004,8,10000,shadowGift);
        Wait(1f);
        Stop(1);
    }
    static void ChooseShadow(int w)
    {
        ToGuest(17);
        Goto(16,heraldSlain,0);
        Reset(shadowRoll,shadowRoll+4);
        I(2003,17,shadowRoll,shadowRoll+4,B(1));
        Goto(16,shadowRoll,0);
        Net(RedWave(w));
        Jump(17);
        Label(16);
        Net(RedWave(w)+1);
        Label(17);
        AwaitAny(RedWave(w),2);
    }
    static void Empower(int actor)
    {
        I(2004,8,actor,redPower);
        I(2004,8,actor,redFill);
    }
}
