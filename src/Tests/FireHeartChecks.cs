using SoulsFormats;
partial class Program
{
    static void CheckFireGoods(BND4 archive)
    {
        var items=Table("EquipParamGoods",archive).Rows.ToDictionary(x=>x.ID);
        var effects=Table("SpEffectParam",archive).Rows.ToDictionary(x=>x.ID);
        var lots=Table("ItemLotParam_map",archive).Rows.ToDictionary(x=>x.ID);
        int V(PARAM.Row r,string k)=>Convert.ToInt32(r[k].Value);
        float F(PARAM.Row r,string k)=>Convert.ToSingle(r[k].Value);
        var pulse=effects[firePulse];
        Check(F(pulse,"effectEndurance")==1 && F(pulse,"maxHpRate")==1 &&
            V(pulse,"staminaRecoverChangeSpeed")==1,"Fire Heart recovery pulse");
        for(int t=1;t<=lastStage;t++){
            var item=items[FireItem(t)];
            var buff=effects[FireBuff(t)];
            var lot=lots[FireLot(t)];
            Check(new[]{"isConsume","isDrop","isDiscard","isDeposit","isEquip"}.All(k=>V(item,k)==0)
                && V(item,"sellValue")==-1 && V(item,"maxNum")==1 && V(item,"isOnlyOne")==1 &&
                V(lot,"lotItemId01")==item.ID && V(lot,"lotItemNum01")==1 && V(lot,"lotItemBasePoint01")==1000
                && !lots.ContainsKey(lot.ID+1),"Fire Heart item "+t);
            Check(F(buff,"effectEndurance")==-1 && F(buff,"maxHpRate")==1.05f &&
                F(buff,"maxStaminaRate")== (t>=2?1.1f:1f) && V(buff,"addStrengthStatus")== (t>=3?5:0) &&
                V(buff,"addDexterityStatus")== (t>=3?5:0) && F(buff,"equipWeightChangeRate")==1f &&
                F(buff,"toughnessDamageCutRate")== (t>=4?1f/1.15f:1f) &&
                V(buff,"staminaRecoverChangeSpeed")== (t>=5?4:0) &&
                (t<5 || (V(buff,"cycleOccurrenceSpEffectId")==firePulse && F(buff,"motionInterval")==2)) &&
                new[]{"Player","Enemy"}.All(w=>F(buff,"def"+w+"DmgCorrectRate_Physics")== (t>=6?0.95f:1f)) &&
                F(buff,"physicsAttackRate")== (t==7?1.10f:1f),"Fire Heart cumulative stats "+t);
        }
    }
    static void CheckFireEvent(EMEVD s,Arena d=null)
    {
        int id=FireEvent(d);
        var init=s.Events.Single(x=>x.ID==0).Instructions;
        int pos=init.FindIndex(i=>i.Bank==2000&&i.ID==0&&Int(i.ArgData,4)==id);
        Check(pos>=0 && !init.Take(pos).Any(i=>i.Bank==1000&&i.ID==4),"Fire Heart initializer");
        var e=s.Events.Single(x=>x.ID==id);
        var code=e.Instructions;
        Check(code.First().Bank==2000&&code.First().ID==2&&e.RestBehavior==EMEVD.Event.RestBehaviorType.Restart,"Personal Fire Heart");
        foreach(var op in code) Check(coopLengths.Value.TryGetValue((op.Bank,op.ID),out var sizes)&&sizes.Contains(op.ArgData.Length),"Fire Heart instruction "+op.Bank+"/"+op.ID);
        for(int level=0;level<=lastStage;level++)
        for(int owned=0;owned<=lastStage;owned++)
        {
            var inventory=new HashSet<int>();
            if(owned>0)inventory.Add(FireItem(owned));
            if(owned>1)inventory.Add(FireItem(owned-1)); // interrupted exchange
            int expected=d==null?Math.Max(level,owned):owned;
            var cond=new bool[16];
            int applied=0,grants=0;
            int LabelAt(byte n)=>code.FindIndex(x=>x.Bank==1014&&x.ID==n);
            for(int j=0;j<code.Count;j++){
                var op=code[j];var a=op.ArgData;
                if(op.Bank==1000&&op.ID==4)break;
                switch((op.Bank,op.ID)){
                    case (3,16):
                        cond[a[0]]=inventory.Contains(Int(a,4));
                        if(a[0]==0)Check(cond[0],"Missing replacement");
                        break;
                    case (1000,101):if(cond[a[2]]==(a[1]==1))j=LabelAt(a[0]);break;
                    case (1000,103):j=LabelAt(a[0]);break;
                    case (1000,1):if(cond[a[2]]==(a[1]==1))j+=a[0];break;
                    case (1003,1):
                        int flag=Int(a,4);
                        bool local=s.Events.Any(x=>x.ID==personalSettlement);
                        int first=local?PersonalClear(1,true):Access(2,true);
                        Check(flag>=first&&flag<first+lastStage,"Ash gate");
                        if(flag>=first+level)j+=a[0];
                        break;
                    case (2003,4):
                        Check(Int(a)==FireLot(expected)&&d==null,"Fire Heart award");
                        inventory.Add(FireItem(expected));grants++;break;
                    case (2003,24):
                        Check(inventory.Contains(FireItem(expected))&&inventory.Remove(Int(a,4)),"Safe upgrade");break;
                    case (2004,8):
                        Check(Int(a,4)==FireBuff(expected),"Fire Heart buff");applied++;break;
                }
            }
            Check(grants==(expected>owned?1:0)&&applied==(expected>0?1:0)&&
                (d!=null||inventory.Count==applied),"Fire Heart rank "+level+"/"+owned);
        }
    }
}
