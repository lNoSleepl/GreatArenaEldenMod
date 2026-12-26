using SoulsFormats;
partial class Program
{
    static void CheckPriest(string root,bool hard)
    {
        var hubMap=MSBE.Read(root+mapPath(hub));
        var npc=hubMap.Parts.Enemies.Single(x=>x.EntityID==priest);
        Check(npc.CollisionPartName==hubMap.Parts.Enemies.Single(x=>x.EntityID==11100740).CollisionPartName &&
            npc.TalkID==priestTalk && npc.CharaInitID==priestKit,"Fia room");
        var b=BND4.Read(root+talkPath);
        var m=ESD.Read(b.Files.Single(x=>x.Name.EndsWith("t"+priestTalk+".esd")).Bytes).StateGroups[2147483644];
        int Next(int state,HashSet<int> flags)
        {
            return (int)m[state].Conditions.First(c=>c.Evaluator.Length==2 ||
                c.Evaluator.Length==10 && flags.Contains(Int(c.Evaluator,2))).TargetState.Value;
        }
        var prayed=new HashSet<int>();
        for(int n=0;n<6;n++){
            int say=Next(8,prayed);
            Check(Int(m[say].EntryCommands.Single().Arguments[1],1)==priestText+1+n%3,"Prayer cycle");
            foreach(var c in m[m[say].Conditions.Single().TargetState.Value].EntryCommands)
                if(Int(c.Arguments[1],1)==1)prayed.Add(Int(c.Arguments[0],1));else prayed.Remove(Int(c.Arguments[0],1));
        }
        Check(Next(8,[hasSoul])==41 && m[46].Conditions.Last().TargetState==24 &&
            Int(m[47].EntryCommands.Single().Arguments[0],1)==handover &&
            Next(8,[accepted])==40 && Next(8,[accepted,briefed])==48,"Transfer, refusal or second meeting");
        Check(m[2].EntryCommands.Count==16 && m[4].Conditions.Count==16,"Fourteen bearers, donation and exit");
        Check(Next(48,[])==49 && Next(48,[Top(1)])==49 && Next(48,[hasSoul])==1 &&
            Int(m[49].EntryCommands.Single().Arguments[1],1)==priestText+8 &&
            m[47].Conditions.Single().TargetState==50 && Int(m[50].EntryCommands.Single().Arguments[1],1)==priestText+9 &&
            m[4].Conditions[14].TargetState==47 && Int(m[2].EntryCommands[14].Arguments[0],2)==hasSoul,"Priest followup");
        for(int i=0;i<14;i++)Check(Next(48,[Access(i%7+2,i>=7)])==1,"Bearer available");
        var hold=EMEVD.Read(root+evPath(hub));
        var hand=hold.Events.Single(e=>e.ID==priestEvent).Instructions;
        Check(hand.Count(i=>i.Bank==2003 && i.ID==24 && Int(i.ArgData,4)==darkSoul && Int(i.ArgData,8)==1)==2 &&
            hand.Any(i=>i.Bank==1003 && i.ID==2 && Int(i.ArgData,4)==purifiedReceived),"Priest handover");
        var route=hold.Events.Single(e=>e.ID==launchArena).Instructions;
        var pay=hold.Events.Single(e=>e.ID==settleRun);
        for(int i=0;i<14;i++)
        {
            int t=1+i%7;
            bool ash=i>=7;
            var choice=m[2].EntryCommands[i];
            Check(Int(choice.Arguments[0],2)==Access(t+1,ash) && Int(choice.Arguments[2],1)==bearerText+i,"Only cleared arenas");
            var commands=m[m[4].Conditions[i].TargetState.Value].EntryCommands;
            Check(commands.Select(c=>Int(c.Arguments[0],1)).SequenceEqual(new[]{ashRequest,pickArena+t,shadeRequest,yes})
                && Int(commands[0].Arguments[1],1)==(ash?1:0),"Bearer route");
            for(int mask=0;mask<8;mask++)
            {
                var f=new HashSet<int>{yes,hubReady,shadeRequest,pickArena+t,Top(1),Top(t),Access(t,ash),Access(t+1,!ash)};
                if(ash)f.Add(ashRequest);
                if((mask&1)>0)f.Add(accepted);
                if((mask&2)>0)f.Add(briefed);
                if((mask&4)>0)f.Add(Access(t+1,ash));
                int warp=0;
                for(int j=0;j<route.Count;j++)
                {
                    var op=route[j]; var a=op.ArgData;
                    if(op.Bank==1000&&op.ID==4)break;
                    if(op.Bank==1003&&op.ID is 101 or 1 && f.Contains(Int(a,4))==(a[1]==1))
                        j=op.ID==1?j+a[0]:route.FindIndex(x=>x.Bank==1014&&x.ID==a[0]);
                    if(op.Bank==2003&&op.ID is 66 or 69){
                        if(a[8]==1)f.Add(Int(a,4));else f.Remove(Int(a,4));
                    }
                    if(op.Bank==2003&&op.ID is 22 or 63)f.RemoveWhere(x=>x>=Int(a)&&x<=Int(a,4));
                    if(op.Bank==2003&&op.ID==14){warp=Int(a,4);break;}
                }
                Check(warp==(mask==7?(ash?ashPath:stages)[t].Base+ArenaOffset.PlayerEntry:0)
                    && f.Contains(shadeRun)==(mask==7),"Bearer launch "+i+"/"+mask);
            }
            for(int wave=1;wave<=15;wave++)
            for(int kind=0;kind<3;kind++)
            {
                if(kind>0 && (!hard||wave==15))continue;
                var f=new HashSet<int>{60000,attempt,singleArena,lastTier+t,lastWave+wave-1,firstTier+t};
                if(wave==15)f.Add(finalClear);else if(kind>0)f.Add(retreat);else if(!hard)f.Add(death);else continue;
                if(kind==2)f.Add(insured);
                if(ash)f.Add(ashRun);
                var regular=Collect(pay,new HashSet<int>(f));
                f.Add(shadeRun);
                var awards=Collect(pay,f);
                Check(awards.Except(regular).SequenceEqual(new[]{ShadeLot(t,wave,kind)}) &&
                    regular.All(awards.Contains) && !f.Contains(shadeRun),"Shadow payout "+i+"/"+wave+"/"+kind);
            }
        }
    }
    static void CheckBearer(EMEVD s,MSBE map,Arena d)
    {
        int id=BearerActor(d),i=CarrierIndex(d);
        var actor=map.Parts.Enemies.Single(x=>x.EntityID==id);
        Check(actor.NPCParamID==bearerStats+i && actor.CharaInitID==bearerKit+i &&
            actor.EntityGroupIDs.Contains((uint)SpiritTargets(d)),"Bearer identity");
        foreach(var e in s.Events.Where(x=>x.ID==BearerEvent(d)||x.ID==d.Base+2496))
            foreach(var op in e.Instructions)
                Check(coopLengths.Value[(op.Bank,op.ID)].Contains(op.ArgData.Length),"Bearer layout");
        var fight=s.Events.Single(x=>x.ID==BearerEvent(d)).Instructions;
        Check(fight.Count(x=>x.Bank==2004 && x.ID==41 && Int(x.ArgData)==id)==rotations &&
            Int(fight.Single(x=>x.Bank==4 && x.ID==0).ArgData,4)==id &&
            fight.Any(x=>x.Bank==2003 && x.ID==69 && Int(x.ArgData,4)==complete+14),"Bearer kill gate");
        var award=s.Events.Single(x=>x.ID==d.Base+2496).Instructions;
        Check(award.Any(x=>x.Bank==1003 && x.ID==2 && Int(x.ArgData,4)==BearerClaim(i)) &&
            award.Count(x=>x.Bank==2003 && x.ID==4 && Int(x.ArgData)==soulLot)==1 &&
            award.Single(x=>x.Bank==2004&&x.ID==8) is var prize && Int(prize.ArgData,4)==bearerPayout+i,"Bearer award");
        for(int w=1;w<=15;w++)
        {
            var code=s.Events.Single(x=>x.ID==d.Base+ArenaOffset.Position+w).Instructions;
            if(w==15){
                int j=code.FindIndex(x=>x.Bank==2000&&x.ID==0&&Int(x.ArgData,4)==BearerEvent(d));
                Check(j>0 && Int(code[j-1].ArgData,4)==shadeRun && code[j-1].ArgData[0]==2 &&
                    code[j+1].Bank==1000 && code[j+1].ID==4,"Final wave replacement");
            }
            else foreach(int j in Enumerable.Range(0,code.Count).Where(j=>code[j].Bank==2004 && code[j].ID==1 && code[j].ArgData[4]==1))
                Check(Int(code[j-3].ArgData,4)==shadeRun && code[j-3].ArgData[0]==2 &&
                    Int(code[j-2].ArgData)==Int(code[j].ArgData) && Int(code[j-2].ArgData,4)==shadePower &&
                    Int(code[j-1].ArgData,4)==redFill,"Shadow enhancement "+w);
        }
    }
}
