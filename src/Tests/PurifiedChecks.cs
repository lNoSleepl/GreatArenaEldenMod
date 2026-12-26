using SoulsFormats;
partial class Program
{
    static void CheckPurification(EMEVD s,BND4 archive)
    {
        var code=s.Events.Single(e=>e.ID==priestEvent).Instructions;
        foreach(var op in code)
            Check(coopLengths.Value[(op.Bank,op.ID)].Contains(op.ArgData.Length),"Elyra event layout");
        int V(PARAM.Row row,string key)=>Convert.ToInt32(row[key].Value);
        bool Old(int value)=>value>=blasphemous && value<=blasphemous+10;
        var weps=Table("EquipParamWeapon",archive).Rows;
        var old=weps.Single(r=>r.ID==blasphemous);
        var sword=weps.Single(r=>r.ID==purifiedBlade);
        Check(V(sword,"swordArtsParamId")==1014 && V(sword,"attackBaseDark")==60 &&
            V(sword,"correctType_Dark")==4 && V(old,"attackBaseDark")==0 &&
            new[]{"correctStrength","correctAgility","correctFaith"}.All(k=>V(sword,k)>V(old,k)) &&
            new[]{"attackBasePhysics","attackBaseFire","swordArtsParamId","materialSetId","reinforceTypeId","equipModelId"}
                .All(k=>V(sword,k)==V(old,k)) &&
            Enumerable.Range(0,11).All(n=>V(sword,n==0?"originEquipWep":"originEquipWep"+n)==purifiedBlade),"Purified blade");
        foreach(string table in new[]{"ShopLineupParam","ShopLineupParam_Recipe","CharaInitParam","ItemLotParam_map","ItemLotParam_enemy"})
        {
            var rows=Table(table,archive).Rows;
            Check(!rows.Any(r=>r.Cells.Any(c=>c.Value is int k && Old(k))),"Original blade in "+table);
            if(table=="ShopLineupParam")
                Check(new[]{101906,886092}.All(id=>V(rows.Single(r=>r.ID==id),"equipId")==flameClaymore),"Claymore replacement");
            if(table=="ItemLotParam_map")
            {
                var prize=rows.Single(r=>V(r,"lotItemId01")==purifiedBlade);
                Check(prize.ID==purifiedLot && V(prize,"getItemFlagId")==purifiedReceived &&
                    V(prize,"lotItemCategory01")==2 && V(prize,"lotItemNum01")==1,"Blade receipt");
            }
        }
        int Run(HashSet<int> flags,ref int souls)
        {
            int awards=0;
            bool has=false;
            for(int pc=0,steps=0;pc<code.Count;pc++)
            {
                Check(++steps<1024,"Transfer loop");
                var op=code[pc];var a=op.ArgData;
                int LabelAt(int label)=>code.FindIndex(x=>x.Bank==1014 && x.ID==label);
                switch((op.Bank,op.ID))
                {
                    case (3,16):
                        has=souls>0;
                        if(a[0]==0&&!has)return awards;
                        break;
                    case (3,0): if(!flags.Contains(Int(a,4)))return awards;break;
                    case (1003,2): if(flags.Contains(Int(a,4))==(a[1]==1))return awards;break;
                    case (1003,101): if(flags.Contains(Int(a,4))==(a[1]==1))pc=LabelAt(a[0]);break;
                    case (1000,101): if(has==(a[1]==1))pc=LabelAt(a[0]);break;
                    case (2003,66): if(a[8]==1)flags.Add(Int(a,4));else flags.Remove(Int(a,4));break;
                    case (2003,24): souls-=Int(a,8);Check(souls>=0,"Soul underflow");break;
                    case (2003,4):
                        Check(Int(a)==purifiedLot && flags.Add(purifiedReceived),"Repeated prize");
                        awards++;
                        break;
                    case (1000,4): if(a[0]==0)return awards;pc=-1;break;
                }
            }
            return awards;
        }
        for(int split=0;split<=14;split++)
        {
            var flags=new HashSet<int>{soulReceived};
            int souls=1;
            Check(Run(flags,ref souls)==0 && souls==1,"Refusal");
            flags.Add(handover);
            Check(Run(flags,ref souls)==0 && souls==0 && flags.Contains(accepted),"First gift");
            for(int i=0;i<14;i++)
            {
                souls++;
                flags.Add(BearerClaim(i));
                if(i+1==split || i==13)
                {
                    flags.Add(handover);
                    Check(Run(flags,ref souls)==(i==13?1:0) && souls==0,"Split gifts "+split);
                }
            }
            Check(Run(flags,ref souls)==0,"Second meeting after prize");
        }
        for(int missing=0;missing<14;missing++)
        {
            var f=Enumerable.Range(0,14).Where(i=>i!=missing).Select(BearerClaim).ToHashSet();
            f.UnionWith([accepted,handover]);
            int souls=13;
            Check(Run(f,ref souls)==0 && souls==0,"Missing bearer "+missing);
        }
        var resume=new HashSet<int>{accepted,forgePending};
        int left=0;
        Check(Run(resume,ref left)==1 && Run(resume,ref left)==0,"Interrupted forge");
    }
}
