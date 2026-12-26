using SoulsFormats;
partial class Program
{
    record Bearer(string Ru,string En,int Weapon,int Armor);
    // Indexed by the existing route slots, not by menu order after filtering.
    static readonly Bearer[] bearers=[
        new("Эйран","Eiran",8030000,790100),
        new("Велис","Velis",2140000,980100),
        new("Сарвен","Sarven",3160000,320100),
        new("Ильвена","Ilvena",3090000,120100),
        new("Ордас","Ordas",4080000,780100),
        new("Морайн","Morain",3150000,230100),
        new("Нерет","Nereth",4060000,760100),
        new("Вальтерн","Valtern",8040000,350100),
        new("Лиора","Liora",9030000,930100),
        new("Сейр","Seir",9040000,650100),
        new("Фаррен","Farren",8010000,660100),
        new("Гальд","Gald",8100000,690100),
        new("Эссель","Essel",4070000,340100),
        new("Рагнар","Ragnar",4050000,720100)
    ];
    const int bearerKit=29010,bearerStats=88009010,shadePower=898400,bearerPayout=898410;
    static int ShadeLot(int t,int w,int kind)=>8991000+kind*1200+(t-1)*160+w*10;
    static int CarrierIndex(Arena d)=>Tier(d)-1+(d.AshTier>0?7:0);
    static void PriestGoods()
    {
        var soul=Tab("EquipParamGoods").Rows.Single(x=>x.ID==darkSoul);
        Set(soul,"isOnlyOne",0);
        Set(soul,"maxNum",15);
        var buff=CopyRow("SpEffectParam",purple,shadePower);
        buff["maxHpRate"].Value=1.40f;
        Damage(buff,1.25f);
        for(int n=1;n<=3;n++)
        {
            var coop=CopyRow("SpEffectParam",310000,shadePower+n);
            coop["maxHpRate"].Value=1f+.55f*n;
            Set(coop,"iconId",-1);
        }
        for(int i=0;i<bearers.Length;i++)
        {
            int t=i%7+1;
            var b=bearers[i];
            var kit=CopyRow("CharaInitParam",hallKit,bearerKit+i);
            Set(kit,"equip_Wep_Right",b.Weapon+10);
            Set(kit,"equip_Armer",b.Armor);
            Set(kit,"equip_Helm",-1);
            Set(kit,"npcPlayerFaceGenId",i%2==0?23180:23220);
            Set(kit,"npcPlayerSex",i%2==0?1:0);
            foreach(var stat in new[]{"baseStr","baseDex","baseMag","baseFai","baseLuc"})Set(kit,stat,48+t*2);
            Set(kit,"soulLv",145+10*t);
            var npc=CopyRow("NpcParam",hallStats,bearerStats+i);
            Set(npc,"hp",14000+3000*t);
            Set(npc,"nameId",bearerText+i);
            Set(CopyRow("SpEffectParam",3269,bearerPayout+i),"soul",20000*t);
        }
        // Half the normal rune stack. Use the same fractional roll as hardcore exits.
        for(int t=1;t<=lastStage;t++)
        for(int w=1;w<=15;w++)
        for(int kind=0;kind<3;kind++)
        {
            if(kind!=0 && w==15)continue;
            int key=ShadeLot(t,w,kind);
            int units=Amount(w)*(kind==0?100:Content.Keep(kind==2));
            if(units>=200) Lot(key++,runes[t],units/200);
            if(units%200!=0)Lot(key,runes[t],1,1,units%200*5);
        }
    }

    static void PriestRewards(EMEVD s,bool hardcore)
    {
        var payout=s.Events.Single(x=>x.ID==settleRun).Instructions;
        int at=payout.FindIndex(x=>x.Bank==1014 && x.ID==18);
        Check(at>=0,"Shadow payout anchor");
        // Hardcore inherits the normal party map. Rebuild the bonus before its cleanup clears insurance.
        int first=payout.FindIndex(x=>x.Bank==1003 && x.ID==1 && Int(x.ArgData,4)==shadeRun);
        if(first>=0){
            int last=payout.FindIndex(first,x=>x.Bank==2003 && x.ID==69 && Int(x.ArgData,4)==shadeRun);
            Check(last>first,"Inherited bonus block");
            payout.RemoveRange(first,last-first+1);
        }
        ev=new EMEVD.Event(0);
        for(int t=1;t<=lastStage;t++)
            WhenSet(shadeRun,()=>WhenSet(attempt,()=>WhenSet(lastTier+t,()=>{
                for(int w=1;w<=15;w++) WhenSet(lastWave+w-1,()=>{
                    void Award(int kind)=>I(2003,kind==0?4:36,ShadeLot(t,w,kind));
                    if(hardcore && w<15)
                    {
                        SkipOff(retreat,4);
                        SkipOff(insured,1);
                        Award(2);
                        I(1003,1,B(1),B(1),B(0),insured);
                        Award(1);
                    }
                    else Award(0);
                });
            })));
        Net(shadeRun,0);
        payout.InsertRange(at+1,ev.Instructions);
    }

    static int BearerActor(Arena d)=>d.SpawnBase+4550;
    static int BearerEvent(Arena d)=>d.Base+2495;
    static void BearerMap(MSBE map,Arena d,MSBE court)
    {
        int i=CarrierIndex(d);
        var source=court.Parts.Enemies.Single(x=>x.EntityID==spiritActor);
        var actor=(MSBE.Part.Enemy)source.DeepCopy();
        var anchor=map.Parts.Enemies.Single(x=>x.EntityID==d.Base+ArenaOffset.Actors);
        actor.Name="c0000_9777";
        actor.InstanceID=9777;
        actor.EntityID=(uint)BearerActor(d);
        Check(!map.Parts.GetEntries().Any(x=>x.EntityID==actor.EntityID || x.Name==actor.Name)
            && !map.Regions.GetEntries().Any(x=>x.EntityID==actor.EntityID),"Carrier collision "+d.Id);
        actor.CharaInitID=bearerKit+i;
        actor.NPCParamID=bearerStats+i;
        actor.Position=map.Regions.Others.Single(r=>r.EntityID==CoopZone(d,0)).Position;
        actor.Rotation=Turn(d.Start-actor.Position);
        actor.CollisionPartName=anchor.CollisionPartName;
        if(d.Id=="limgrave_colosseum")actor.DisplayDataStruct.DisplayGroups[0]|=1;
        actor.MapStudioLayer=anchor.MapStudioLayer;
        actor.WalkRouteName=null;
        actor.BackupEventAnimID=-1;
        actor.ChrActivateCondParamID=0;
        Array.Clear(actor.EntityGroupIDs);
        actor.EntityGroupIDs[0]=(uint)SpiritTargets(d);
        if(!map.Models.GetEntries().Any(m=>m.Name=="c0000"))
            map.Models.Players.Add((MSBE.Model.Player)court.Models.Players.First(m=>m.Name=="c0000").DeepCopy());
        map.Parts.Enemies.Add(actor);
    }

    static void BearerWaves(EMEVD s,Arena d)
    {
        int id=BearerActor(d), index=CarrierIndex(d);
        var ctor=s.Events.Single(e=>e.ID==0);
        var pre=s.Events.SingleOrDefault(e=>e.ID==50);
        if(pre!=null) Prefix(pre,()=>HallHide(id));
        Prefix(ctor,()=>HallHide(id));
        for(int w=1;w<15;w++)
        {
            var move=s.Events.Single(e=>e.ID==d.Base+ArenaOffset.Position+w);
            Check(move.Parameters.Count==0,"Wave parameters");
            var code=move.Instructions;
            var starts=code.Select((op,j)=>(op,j)).Where(x=>x.op.Bank==2004 && x.op.ID==1 && x.op.ArgData[4]==1)
                .Select(x=>x.j).ToList();
            Check(starts.Count>0,"No active units");
            // Keep the effect inside the same variant, group size and reserve checks as the AI.
            for(int j=0;j<code.Count;j++)
                if(code[j].Bank==1003 && code[j].ID==1)
                {
                    var a=code[j].ArgData;
                    int end=j+a[0];
                    a[0]=checked((byte)(a[0]+3*starts.Count(k=>k>j && k<=end)));
                }
            foreach(int j in starts.OrderDescending())
            {
                int unit=Int(code[j].ArgData);
                ev=new EMEVD.Event(0);
                SkipOff(shadeRun,2);
                I(2004,8,unit,shadePower);
                I(2004,8,unit,redFill);
                code.InsertRange(j,ev.Instructions);
            }
        }
        var final=s.Events.Single(x=>x.ID==d.Base+ArenaOffset.Position+15).Instructions;
        int at=final.FindIndex(x=>x.Bank==2007 && x.ID==4 && Int(x.ArgData)==WaveKey(d,15));
        Check(at>0,"Final wave dispatch");
        ev=new EMEVD.Event(0);
        SkipOff(shadeRun,2);
        Init(BearerEvent(d));
        Stop();
        final.InsertRange(at,ev.Instructions);
        New(s,BearerEvent(d),false);
        EndIf(shadeRun,0);
        EndIf(spawnSignal+14,0);
        Msg(bearerText+index);
        HallShow(id);
        I(2004,15,id,B(1));
        for(int k=0;k<rotations;k++)
        {
            SkipOff(Formation(15)+k,1);
            PlaceFighter(id,CoopZone(d,2*k+offsets[0]));
        }
        Wait(1.3f);
        for(int n=1;n<=3;n++){
            SkipOff(PartyFlag(15)+n,2);
            I(2004,8,id,shadePower+n);
            I(2004,8,id,redFill);
        }
        I(2003,11,(sbyte)1,id,(short)0,bearerText+index);
        HallAttack(id);
        I(2000,0,14*hudSize,d.Base+hudEvent,id,hudSlots,hudSlots+hudSize,complete+14);
        Wait(.6f);
        ToGuest(0);
        I(4,0,(sbyte)0,id,B(1),(sbyte)0,1f);
        EndIf(retreat);
        EndIf(wiped);
        Net(complete+14);
        Label(0);
        IfFlag(complete+14);
        I(2003,11,(sbyte)0,id,(short)0,bearerText+index);
        I(2004,34,id,B(0),(sbyte)0);
        I(2004,29,id,B(1));
        Flag(traceWave+60+14);
        Flag(spawnSignal+14,0);
        Stop();

        // Personal trophy, including a guest's first win in another host's world.
        int receipt=d.Base+2496;
        Prefix(ctor,()=>Init(receipt));
        New(s,receipt,false);
        BearerReward(d);
    }
    static void BearerReward(Arena d)
    {
        int index=CarrierIndex(d);
        LocalEvent();
        EndIf(BearerClaim(index));
        IfFlag(shadeRun);
        IfFlag(spawnSignal+14);
        IfFlag(complete+14);
        EndIf(retreat);
        EndIf(wiped);
        EndIf(retired);
        EndIf(arrivalCancelled);
        RequireBearerPath(d);
        Give(soulLot);
        I(2004,8,10000,bearerPayout+index);
        Flag(BearerClaim(index));
        Save();
    }
}
