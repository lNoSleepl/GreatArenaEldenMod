using SoulsFormats;
partial class Program
{
    const int blasphemous=3140000, flameClaymore=3180500, purifiedBlade=3230000, purifiedLot=8995000;
    static int forgePending=>FlagRegistry.Start("story.purified");
    static int purifiedReceived=>forgePending+1;
    static void PurifiedWeapon()
    {
        // Keep the original row for existing saves. Only newly generated sources change.
        foreach(var row in Tab("ShopLineupParam").Rows)
            if(Convert.ToInt32(row["equipType"].Value)==0 && Convert.ToInt32(row["equipId"].Value)==blasphemous)
                Set(row,"equipId",flameClaymore);
        foreach(var id in new[]{4214,12014})
        {
            var kit=Tab("CharaInitParam").Rows.Single(r=>r.ID==id);
            foreach(string hand in new[]{"equip_Wep_Right","equip_Subwep_Left"})
            {
                int level=Convert.ToInt32(kit[hand].Value)-blasphemous;
                if(level is >=0 and <=10)Set(kit,hand,flameClaymore+level);
            }
        }
        var sword=CopyRow("EquipParamWeapon",blasphemous,purifiedBlade);
        for(int n=0;n<=10;n++)Set(sword,n==0?"originEquipWep":"originEquipWep"+n,purifiedBlade);
        Set(sword,"correctStrength",55);
        Set(sword,"correctAgility",55);
        Set(sword,"correctFaith",80);
        Set(sword,"attackBaseDark",60);
        Set(sword,"correctType_Dark",4);
        Lot(purifiedLot,purifiedBlade,1,2);
        Set(Tab("ItemLotParam_map").Rows.Single(r=>r.ID==purifiedLot),"getItemFlagId",purifiedReceived);
    }
}
