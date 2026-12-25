using SoulsFormats;
partial class Program
{
    const int bloodiedKatana=9090000, bloodiedReinforce=29000, exchangeEvent=11102619;
    const int foolText=msg+98, absorbedText=msg+99;
    static int spiritDefeated=>FlagRegistry.Start("story.bloodied");
    static int bladeExchanged=>spiritDefeated+1;
    static int BloodiedLot(int n)=>8989600+10*n;

    static void GuardClosedCourt()
    {
        SkipOff(pickArena,1);
        Goto(8,spiritDefeated);
    }

    static void BloodiedWeapon()
    {
        var weapon=CopyRow("EquipParamWeapon",doomedKatana,bloodiedKatana);
        int original=Convert.ToInt32(weapon["reinforceTypeId"].Value);
        Set(weapon,"reinforceTypeId",bloodiedReinforce);
        Set(weapon,"spEffectBehaviorId2",-1);
        // Keep smithing materials and attack multipliers. Advance one letter
        // independently at each smithing level, including grade boundaries.
        for(int n=0;n<=10;n++)
        {
            Set(weapon,n==0?"originEquipWep":"originEquipWep"+n,bloodiedKatana);
            var row=CopyRow("ReinforceParamWeapon",original+n,bloodiedReinforce+n);
            foreach(string key in new[]{"correctAgility","correctMagic"})
            {
                float basis=Convert.ToSingle(weapon[key].Value);
                float old=basis*Convert.ToSingle(row[key+"Rate"].Value);
                float improved=old<60 ? 60+(old-25)*30/35 : old<90 ? 90+(old-60)*50/30 : 140+(old-90)*35/50;
                row[key+"Rate"].Value=improved/basis;
            }
            Lot(BloodiedLot(n),bloodiedKatana+n,1,2);
        }
    }

    static void BloodiedExchange(EMEVD s)
    {
        New(s,exchangeEvent,restartOnRest:true);
        LocalEvent();
        EndIf(bladeExchanged);
        IfFlag(spiritDefeated);
        Wait(3.1f);
        // Wait for the weapon to be in the backpack, including after storage.
        for(int n=10;n>=0;n--) I(3,4,(sbyte)-1,B(0),doomedKatana+n,B(1));
        I(0,0,(sbyte)0,B(1),(sbyte)-1);
        for(int n=10;n>=0;n--)
        {
            I(3,4,(sbyte)(n+1),B(0),doomedKatana+n,B(1));
            I(1000,101,B(n),B(1),(sbyte)(n+1));
        }
        Stop(1);
        for(int n=0;n<=10;n++)
        {
            Label(n);
            // On an interrupted exchange, finish removing the old weapon
            // only once the matching replacement is in this player's inventory.
            I(3,4,(sbyte)12,B(0),bloodiedKatana+n,B(1));
            I(1000,1,B(1),B(1),(sbyte)12);
            Give(BloodiedLot(n));
            I(3,4,(sbyte)0,B(0),bloodiedKatana+n,B(1));
            I(2003,24,B(0),doomedKatana+n,1);
            Jump(11);
        }
        Label(11);
        Flag(bladeExchanged);
        Save();
        Msg(absorbedText);
        Stop();
    }
}
