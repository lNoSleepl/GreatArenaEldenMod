using SoulsFormats;
partial class Program
{
    static void CheckInquisition(EMEVD s,MSBE map,BND4 archive)
    {
        var kits=Table("CharaInitParam",archive).Rows.ToDictionary(r=>r.ID);
        var stats=Table("NpcParam",archive).Rows.ToDictionary(r=>r.ID);
        var weapons=Table("EquipParamWeapon",archive).Rows.ToDictionary(r=>r.ID);
        var rates=Table("ReinforceParamWeapon",archive).Rows.ToDictionary(r=>r.ID);
        var lots=Table("ItemLotParam_map",archive).Rows.ToDictionary(r=>r.ID);
        int V(PARAM.Row r,string name)=>Convert.ToInt32(r[name].Value);
        var scene=s.Events.Single(e=>e.ID==hallFight).Instructions;
        var attack=scene.SkipWhile(x=>x.Bank!=1014||x.ID!=5).ToList();
        Check(attack.Any(i=>i.Bank==2007&&i.ID==4&&Int(i.ArgData)==inquisitionText+1),"Inquisition greeting");
        for(int j=0;j<3;j++)
        {
            int id=inquisitor+j;
            var enemy=map.Parts.Enemies.Single(n=>n.EntityID==id);
            var kit=kits[enemy.CharaInitID];
            var npc=stats[enemy.NPCParamID];
            var w=weapons[church[j].Weapon/100*100];
            Check(V(kit,"equip_Wep_Right")==church[j].Weapon && V(npc,"hp")==church[j].Hp &&
                V(npc,"getSoul")==0 && V(npc,"spEffectID4")==-1 && V(w,"attackBaseDark")>0 &&
                V(w,"swordArtsParamId")>0 && enemy.CollisionPartName=="h016000","Inquisition kit "+j);
            Check(attack.Count(x=>x.Bank==4&&x.ID==0&&Int(x.ArgData,4)==id&&x.ArgData[0]==1)==1 &&
                attack.Count(x=>x.Bank==2003&&x.ID==11&&Int(x.ArgData,4)==id)==2,"Inquisition gate "+j);
        }
        Check(attack.FindIndex(x=>x.Bank==2003 && x.ID==69 && Int(x.ArgData,4)==hallDead)>
            attack.FindLastIndex(x=>x.Bank==4&&x.ID==0),"All three must die");
        Check(s.Events.Single(x=>x.ID==hallCall).Instructions.Any(x=>x.Bank==1003 && x.ID==2 &&
            Int(x.ArgData,4)==churchFight),"No shadows during Inquisition");
        var award=s.Events.Single(x=>x.ID==hallLoot).Instructions;
        Check(award.Any(x=>x.Bank==2003&&x.ID==66&&Int(x.ArgData,4)==inquisitionWon) &&
            award.Any(x=>x.Bank==1003&&x.ID==101&&Int(x.ArgData,4)==churchFight),"Dark victory");
        int[] types=[doomedKatana,bloodiedKatana,darkKatana,bloodDarkKatana];
        for(int n=0;n<=10;n++)
        foreach(var key in new[]{"correctAgility","correctMagic"})
        {
            float Scaling(int id)=>V(weapons[id],key)*Convert.ToSingle(rates[V(weapons[id],"reinforceTypeId")+n][key+"Rate"].Value);
            Check(Scaling(darkKatana)>Scaling(doomedKatana) && Scaling(bloodDarkKatana)>Scaling(bloodiedKatana) &&
                Scaling(bloodDarkKatana)>Scaling(darkKatana),"Lost katana scaling "+key+" +"+n);
        }
        foreach(int id in types.Skip(1))
        {
            Check(new[]{"attackBasePhysics","attackBaseMagic","swordArtsParamId","materialSetId","equipModelId","spEffectBehaviorId0"}
                .All(k=>V(weapons[id],k)==V(weapons[doomedKatana],k)) &&
                Enumerable.Range(0,11).All(n=>V(weapons[id],n==0?"originEquipWep":"originEquipWep"+n)==id),"Katana identity");
        }
        var dispatcher=s.Events.Single(e=>e.ID==exchangeEvent).Instructions;
        int Route(HashSet<int> f)
        {
            for(int j=0;j<dispatcher.Count;j++)
            {
                var op=dispatcher[j];var a=op.ArgData;
                if(op.Bank==1003 && op.ID==101 && f.Contains(Int(a,4))==(a[1]==1))
                    j=dispatcher.FindIndex(x=>x.Bank==1014&&x.ID==a[0]);
                if(op.Bank==1003 && op.ID==2 && f.Contains(Int(a,4))==(a[1]==1))return -1;
                if(op.Bank==3 && op.ID==0 && a[0]==0 && !f.Contains(Int(a,4)))return -1;
                if(op.Bank==0 && op.ID==0 && !f.Contains(spiritDefeated)&&!f.Contains(inquisitionWon))return -1;
                if(op.Bank==2000 && op.ID==0)return Int(a,4);
            }
            return -1;
        }
        int Swap(HashSet<int> f,int held)
        {
            var code=s.Events.Single(e=>e.ID==Route(f)).Instructions;
            int at=code.FindIndex(i=>i.Bank==1014&&i.ID==held%100);
            var row=lots[Int(code[at+3].ArgData)];
            int next=V(row,"lotItemId01");
            Check(code.Any(i=>i.Bank==3&&i.ID==4&&Int(i.ArgData,4)==held&&i.ArgData[0]==255) &&
                Int(code[at+1].ArgData,4)==next && code[at+2].Bank==1000 && code[at+2].ID==1 &&
                code[at+2].ArgData[0]==1 && code[at+2].ArgData[1]==1 &&
                Int(code[at+4].ArgData,4)==next && code[at+4].ArgData[0]==0 &&
                code[at+5].Bank==2003 && code[at+5].ID==24 && Int(code[at+5].ArgData,4)==held &&
                V(row,"lotItemCategory01")==2 && V(row,"lotItemNum01")==1,"Unsafe exchange "+held);
            f.Add(Int(code.Single(i=>i.Bank==2003&&i.ID==66).ArgData,4));
            return next;
        }
        foreach(bool spiritFirst in new[]{false,true})
        for(int n=0;n<=10;n++)
        for(int level=n;level<=10;level++)
        {
            var f=new HashSet<int>{spiritFirst?spiritDefeated:inquisitionWon};
            int blade=Swap(f,doomedKatana+n);
            Check(blade==(spiritFirst?bloodiedKatana:darkKatana)+n && Route(f)==-1,"First evolution");
            f.Add(spiritFirst?inquisitionWon:spiritDefeated);
            Check(Swap(f,blade+level-n)==bloodDarkKatana+level && Route(f)==-1,"Second evolution");
        }
        for(int n=0;n<=10;n++)
        {
            var f=new HashSet<int>{spiritDefeated,inquisitionWon};
            Check(Swap(f,Swap(f,doomedKatana+n))==bloodDarkKatana+n && Route(f)==-1,"Both pending");
        }
    }
}
