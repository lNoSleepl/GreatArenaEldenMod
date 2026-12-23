using SoulsFormats;
using System.Numerics;
partial class Program
{
    const int doomedKatana=9050000, doomedModel=9550, doomedIcon=63550;
    const int bladePickup=11101970;
    const int doubleSlash=112;
    const int doomedHit=898120, doomedLot=8989300, warningEvent=11102615;
    const int heraldEnemy=1035500697, heraldStats=88009001, heraldKit=28991;
    const int heraldBossName=msg+90, darkLine=msg+91, bladeWarning=msg+92;
    static int bladeTaken=>FlagRegistry.Start("story.doomed");
    static int warned=>bladeTaken+1;
    static int darkPath=>bladeTaken+2;
    static int trial=>bladeTaken+3;
    static int heraldSlain=>bladeTaken+4;
    static int emptyCourt=>bladeTaken+5;
    static int trialWon=>FlagRegistry.Start("story.herald.win");

    static void DoomedWeapon()
    {
        // The meteorite katana supplies the sealed +10 somber upgrade path.
        var weapon=CopyRow("EquipParamWeapon",9030000,doomedKatana);
        var uchi=Tab("EquipParamWeapon").Rows.Single(r=>r.ID==9000000);
        foreach(string key in new[]{"behaviorVariationId","spAtkcategory","weight",
            "correctStrength","correctAgility","spEffectBehaviorId0",
            "weakA_DamageRate","weakB_DamageRate","spEffectMsgId0"})
            weapon[key].Value=uchi[key].Value;
        for(int n=0;n<=10;n++) Set(weapon,n==0?"originEquipWep":"originEquipWep"+n,doomedKatana);
        Set(weapon,"swordArtsParamId",doubleSlash);
        Set(weapon,"sortId",1805000);
        Set(weapon,"equipModelId",doomedModel);
        Set(weapon,"iconId",doomedIcon);
        Set(weapon,"attackBasePhysics",100);
        Set(weapon,"attackBaseMagic",65);
        Set(weapon,"properStrength",10);
        Set(weapon,"properAgility",10);
        Set(weapon,"properMagic",10);
        BindTrophy(weapon);
        Set(weapon,"rarity",1);
        // Great Stars applies this slot to the attacker on contact. Strip the
        // heal and give the local event enough time to observe even a killing hit.
        var hit=CopyRow("SpEffectParam",5121800,doomedHit);
        Set(hit,"changeHpRate",0);
        hit["effectEndurance"].Value=3f;
        Set(weapon,"spEffectBehaviorId2",doomedHit);
        Lot(doomedLot,doomedKatana,1,2);
        Set(Tab("ItemLotParam_map").Rows.Single(r=>r.ID==doomedLot),"getItemFlagId",bladeTaken);
    }

    static void HideBlade(MSBE map,EMEVD script)
    {
        // Keep the claim and warning on the original treasure. Use a floor
        // marker with no corpse animation or dependency on the imp statue.
        var treasure=map.Events.Treasures.Single(t=>t.ItemLotID==11100000 && t.TreasurePartName=="AEG099_600_9000");
        var item=(MSBE.Part.Asset)Map(chapel).Parts.Assets.Single(a=>a.Name=="AEG099_990_9001").DeepCopy();
        item.InstanceID=9700;
        item.Name="AEG099_990_9700";
        Check(!map.Parts.Assets.Any(a=>a.EntityID==bladePickup),"Duplicate blade pickup");
        item.EntityID=bladePickup;
        var seal=map.Parts.Assets.Single(x=>x.EntityID==11101570);
        // Centre of walkable face 57 in n11_10_00_00_017400, on the stairs side.
        item.Position=seal.Position+Vector3.Transform(new Vector3(2.2f,.04f,-1.5f),Matrix4x4.CreateRotationY(-MathF.PI/6));
        item.Rotation=new Vector3(0,-30,0);
        map.Parts.Assets.Add(item);
        treasure.TreasurePartName=item.Name;
        treasure.ItemLotID=doomedLot;
        treasure.StartDisabled=1;
        New(script,warningEvent,restartOnRest:true);
        LocalEvent();
        I(2005,4,bladePickup,B(0));
        EndIf(Top(1));
        EndIf(warned);
        I(1003,1,B(1),B(1),B(0),bladeTaken);
        I(2005,4,bladePickup,B(1));
        IfFlag(bladeTaken);
        ConfirmBladeWarning();
    }
    static void ConfirmBladeWarning()
    {
        Wait(2f);
        // Require an explicit OK. Retry if the acquisition panel blocked the prompt.
        I(2007,10,bladeWarning,(short)1,(short)1,0,100f,warned,0,0);
        IfFlag(warned,1,-1);
        I(1,0,(sbyte)-1,12f);
        I(0,0,(sbyte)0,B(1),(sbyte)-1);
        EndIf(warned,0,1);
        Save();
        Stop();
    }

    static void BladeWatcher(int t,bool online)
    {
        LocalEvent();
        if(online) IfFlag(partyReady);
        EndIf(heraldSlain);
        if(t==0) EndIf(emptyCourt);
        Goto(0,darkPath);
        I(4,5,(sbyte)0,10000,doomedHit,B(1),(sbyte)0,1f);
        EndIf(active+t,0);
        EndIf(death);
        EndIf(finalClear);
        Flag(darkPath);
        Save();
        Label(0);
        if(t==0)
        {
            if(online) Net(trial); else Flag(trial);
        }
        Stop();
    }

    static void PlaceHostileHerald(MSBE map,MSBE.Part.Enemy speaker,Arena d)
    {
        // Keep the Herald's face and armour, but use a fighting human NPC's
        // behaviour, not the invulnerable merchant. The actors never coexist on screen.
        var enemy=(MSBE.Part.Enemy)speaker.DeepCopy();
        enemy.EntityID=heraldEnemy;
        enemy.InstanceID=9713;
        enemy.Name="c0000_9713";
        enemy.TalkID=0;
        enemy.ThinkParamID=WaveBrain(543850000);
        enemy.CharaInitID=heraldKit;
        enemy.NPCParamID=heraldStats;
        Array.Clear(enemy.SpEffectSetParamID);
        map.Parts.Enemies.Add(enemy);
        var kit=CopyRow("CharaInitParam",speaker.CharaInitID,heraldKit);
        Set(kit,"equip_Wep_Right",9000000);
        Set(kit,"equip_Subwep_Right",-1);
        Set(kit,"wepParamType_Right1",0);
        Set(kit,"wepParamType_Right2",0);
        Set(kit,"HpEstMax",0);
        Set(kit,"MpEstMax",0);
        Set(kit,"baseVit",33);
        var row=CopyRow("NpcParam",543850079,heraldStats);
        Set(row,"teamType",6);
        Set(row,"getSoul",0);
        Set(row,"itemLotId_map",-1);
        Set(row,"itemLotId_enemy",-1);
        Set(row,"estusFlaskRecoveryParamId",-1);
        Set(row,"disableRespawn",0);
        Set(row,"disableInitializeDead",0);
        Set(row,"spEffectID3",d.Scale);
        Set(row,"GameClearSpEffectID",-1);
        // Keep the hostile Herald at 85% of the opening boss HP.
        var last=map.Parts.Enemies.Single(x=>x.EntityID==d.Base+ArenaOffset.Actors+d.Waves.Sum(w=>w.Length)-1);
        int bossHp=Convert.ToInt32(Tab("NpcParam").Rows.Single(r=>r.ID==last.NPCParamID)["hp"].Value);
        Set(row,"hp",HeraldHp(bossHp));
    }

    static int HeraldHp(int bossHp) => (bossHp*85+50)/100;

    static void CourtEnding()
    {
        Goto(18,trialWon);
        Goto(18,emptyCourt);
        Goto(18,Top(1));
        I(2004,29,courtHerald,B(0));
        Enable(courtHerald,1);
        I(2004,15,courtHerald,B(1));
        Msg(msg+77);
        IfFlag(leaveCourt);
        Wait(0.65f);
        Goto(18,trial,0);
        Enable(courtHerald,0);
        I(2004,29,courtHerald,B(1));
        I(2004,63,heraldEnemy,600f);
        I(2004,34,heraldEnemy,B(1),(sbyte)0);
        I(2004,29,heraldEnemy,B(0));
        Enable(heraldEnemy,1);
        I(2004,15,heraldEnemy,B(0));
        I(2004,2,heraldEnemy,B(6));
        Wait(0.8f);
        I(2003,11,(sbyte)1,heraldEnemy,(short)0,heraldBossName);
        Brain(heraldEnemy,1);
        I(2004,11,heraldEnemy,10000);
        I(2004,20,heraldEnemy);
        Wait(0.6f);
        I(4,0,(sbyte)0,heraldEnemy,B(1),(sbyte)0,1f);
        EndIf(death);
        Alive();
        Flag(trialWon);
        I(2003,11,(sbyte)0,heraldEnemy,(short)0,heraldBossName);
        SkipOff(darkPath,1);
        Flag(heraldSlain);
        Save();
        Wait(2f);
        Label(18);
    }
}
