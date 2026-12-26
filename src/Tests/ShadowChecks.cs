using SoulsFormats;
partial class Program
{
    static void CheckShadowOwner(EMEVD script,int id)
    {
        var ctor=script.Events.Single(e=>e.ID==0).Instructions;
        int at=ctor.FindIndex(i=>i.Bank==2000 && i.ID==0 && Int(i.ArgData,4)==id);
        Check(at>=0 && !ctor.Take(at).Any(i=>i.Bank==1000 && i.ID==4),"Unreachable shard initializer");
        var code=script.Events.Single(e=>e.ID==id).Instructions;
        bool Reward(EMEVD.Instruction i)=>i.Bank==2003 && i.ID is 4 or 36 && Int(i.ArgData)==shadowLot;
        bool hold=id==shadowHoldEvent;
        Check(script.Events.Sum(e=>e.Instructions.Count(Reward))==(hold?1:0),"Shard only in Hold");
        int owned=code.FindIndex(i=>i.Bank==3 && i.ID==16 && i.ArgData[0]==0 && Int(i.ArgData,4)==shadowShard);
        Check(owned>1 && code[0].Bank==2000 && code[0].ID==2 &&
            new[]{darkPath,heraldSlain}.All(flag=>code.Take(owned).Any(i=>i.Bank==3 && i.ID==0 &&
                i.ArgData[0]==0 && i.ArgData[1]==1 && Int(i.ArgData,4)==flag)) &&
            code[owned+1].Bank==4 && code[owned+1].ID==5 && Int(code[owned+1].ArgData,8)==shadowGift &&
            code[owned+1].ArgData[12]==0 && code[owned+2].Bank==2004 && code[owned+2].ID==8 &&
            Int(code[owned+2].ArgData,4)==shadowGift,"Shard passive requires ownership");
        if(hold) Check(owned>=7 && Reward(code[owned-1]) && code[owned-1].ID==4 &&
            code[owned-3].Bank==3 && code[owned-3].ID==16 && Int(code[owned-3].ArgData,4)==shadowShard &&
            code[owned-2].Bank==1000 && code[owned-2].ID==1 && code[owned-2].ArgData[0]==1 &&
            code[owned-3].ArgData[0]==1 && code[owned-3].ArgData[8]==1 && code[owned-2].ArgData[1]==1 &&
            code[owned-6].Bank==3 && code[owned-6].ID==0 && Int(code[owned-6].ArgData,4)==hubReady &&
            code[owned-6].ArgData[0]==255 && code[owned-5].Bank==3 && code[owned-5].ID==6 &&
            code[owned-5].ArgData[0]==255 && code[owned-5].ArgData[1]==1 &&
            code[owned-4].Bank==0 && code[owned-4].ID==0 && code[owned-4].ArgData[2]==255,"Local shard settlement");
        if(id==stages[0].Base+2492)
        {
            bool Records(bool dark,bool won,int excluded)
            {
                var flags=new HashSet<int>{active,partyReady,excluded};
                if(dark) flags.Add(darkPath);
                foreach(var op in code)
                {
                    var a=op.ArgData;
                    if(op.Bank==3 && op.ID==0 && Int(a,4)==trialWon && won) flags.Add(trialWon);
                    if(op.Bank==3 && op.ID==0 && !flags.Contains(Int(a,4)))return false;
                    if(op.Bank==1003 && op.ID==2 && flags.Contains(Int(a,4))==(a[1]==1))return false;
                    if(op.Bank==2003 && op.ID==66 && Int(a,4)==heraldSlain)return a[8]==1;
                }
                return false;
            }
            Check(Records(true,true,0) && !Records(false,true,0) && !Records(true,false,0) &&
                new[]{trialWon,spiritRun,arrivalCancelled,death,retreat,wiped,retired}.All(f=>!Records(true,true,f)),
                "Only a dark participant in a new Herald victory");
        }
    }
    static void CheckShadowItems(BND4 archive)
    {
        int GetInt(PARAM.Row r,string key)=>Convert.ToInt32(r[key].Value);
        var good=Table("EquipParamGoods",archive).Rows.Single(r=>r.ID==shadowShard);
        var drop=Table("ItemLotParam_map",archive).Rows.Single(r=>r.ID==shadowLot);
        Check(GetInt(good,"maxNum")==1 && GetInt(good,"isConsume")==0 &&
            GetInt(drop,"lotItemId01")==shadowShard && GetInt(drop,"lotItemCategory01")==1 &&
            GetInt(drop,"lotItemNum01")==1 && GetInt(drop,"lotItemBasePoint01")==1000,"Shadow key item");
        var effects=Table("SpEffectParam",archive).Rows;
        var grant=effects.Single(x=>x.ID==shadowGift);
        var power=effects.Single(x=>x.ID==redPower);
        Check(modifiers.All(k=>GetInt(grant,"add"+k+"Status")==5) &&
            GetInt(grant,"effectEndurance")==-1 && GetInt(power,"effectEndurance")==-1 &&
            GetInt(power,"vfxId")==53210 && (float)power["maxHpRate"].Value==1.2f &&
            new[]{"physics","magic","fire","thunder","dark"}.All(k=>(float)power[k+"AttackRate"].Value==1.2f),
            "Shadow bonuses");
    }
}
