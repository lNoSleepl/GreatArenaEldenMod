using SoulsFormats;
partial class Program
{
    static void CheckRuneTrials(string root,BND4 archive,bool online,bool hard)
    {
        var hold=EMEVD.Read(root+evPath(hub));
        var map=MSBE.Read(root+mapPath(Lake.Map));
        var lake=EMEVD.Read(root+evPath(Lake.Map));
        var route=hold.Events.Single(e=>e.ID==launchArena).Instructions;
        var talk=ESD.Read(BND4.Read(root+talkPath).Files.Single(f=>f.Name.EndsWith("t"+runeTalk+".esd")).Bytes);
        var m=talk.StateGroups[2147483644];
        var lots=Table("ItemLotParam_map",archive).Rows.ToDictionary(r=>r.ID);
        var arc=Table("ShopLineupParam",archive).Rows.Single(x=>x.ID==arcShop);
        int V(PARAM.Row row,string key)=>Convert.ToInt32(row[key].Value);
        Check(V(arc,"equipId")==190 && V(arc,"equipType")==3 && V(arc,"value")==4000 &&
            V(arc,"eventFlag_forRelease")==arcOpen && V(arc,"sellQuantity")==-1,"Conditional Rune Arc");
        var unlock=hold.Events.Single(e=>e.ID==11102624).Instructions;
        int[] goods=[0,191,10080,192,0,193,194,195];
        Check(unlock.Where(x=>x.Bank==3&&x.ID==16).Select(x=>Int(x.ArgData,4)).SequenceEqual(goods.Where(g=>g!=0)),"Arc ownership");
        var dispatch=lake.Events.Single(x=>x.ID==Lake.Base+ArenaOffset.Battle).Instructions;
        int branch=dispatch.FindIndex(x=>x.Bank==1003&&x.ID==1&&Int(x.ArgData,4)==runeDuel);
        Check(branch>=0 && dispatch[branch].ArgData[0]==9 && dispatch[branch+9].Bank==1000 &&
            dispatch[branch+9].ID==4 && Enumerable.Range(0,8).All(i=>dispatch[branch+i+1].Bank==2000 &&
            Int(dispatch[branch+i+1].ArgData,4)==DuelEvent(i)),"Duel bypasses waves");
        foreach(var e in lake.Events.Where(x=>x.ID>=DuelEvent(0)&&x.ID<=DuelEvent(7))
            .Concat(hold.Events.Where(x=>x.ID==11102624||x.ID==launchArena||x.ID==enterHub)))
            foreach(var op in e.Instructions){
                Check(coopLengths.Value.TryGetValue((op.Bank,op.ID),out var sizes)&&sizes.Contains(op.ArgData.Length),
                    "Duel layout "+op.Bank+"/"+op.ID);
                if(op.Bank==1003 && op.ID==101)
                    Check(e.Instructions.Count(x=>x.Bank==1014&&x.ID==op.ArgData[0])==1,"Duel branch target");
            }
        int claim=0;
        for(int i=0;i<8;i++){
            var choice=m[2].EntryCommands[i];
            Check(choice.Arguments[0].SequenceEqual(DuelVisible(i)) && Int(choice.Arguments[1],1)==i+1 &&
                Int(choice.Arguments[2],1)==runeText+i+1,"Duel menu");
            var select=m[m[4].Conditions[i].TargetState.Value].EntryCommands;
            Check(select.Select(x=>Int(x.Arguments[0],1)).SequenceEqual(new[]{runeDuel,pickArena+i,yes}),"Duel selection");
            var a=map.Parts.Enemies.Single(n=>n.EntityID==DuelActor(i));
            Check(map.Parts.GetEntries().Count(x=>x.Name==a.Name)==1 && a.NPCParamID==88009200+i,"Duel actor");
            var fight=lake.Events.Single(e=>e.ID==DuelEvent(i));
            var code=fight.Instructions;
            int killed=code.FindIndex(x=>x.Bank==4&&x.ID==0&&Int(x.ArgData,4)==DuelActor(i));
            Check(killed>0 && code.Any(x=>x.Bank==2003&&x.ID==14&&Int(x.ArgData,4)==homePlayer),"Duel end");
            var prizes=code.Where(x=>x.Bank==2003&&x.ID is 4 or 36).ToList();
            Check(prizes.Count==(online||goods[i]==0?0:1),"Duel reward count");
            if(online)prizes=lake.Events.Single(e=>e.ID==Lake.Base+ArenaOffset.StoryTicket).Instructions
                .Where(x=>x.Bank==2003 && x.ID==4 && Int(x.ArgData)==duelLot+10*i).ToList();
            Check(prizes.Count==(goods[i]==0?0:1),"Personal duel reward count");
            if(goods[i]!=0){
                var prize=prizes.Single();
                var row=lots[Int(prize.ArgData)];
                Check((online || code.IndexOf(prize)>killed) && prize.ID==4 && V(row,"lotItemId01")==goods[i] &&
                    V(row,"getItemFlagId")==runeClaims+claim++ && V(row,"lotItemNum01")==1,"Duel prize");
            }
            foreach(bool dark in new[]{false,true})
            for(int left=-1;left<=7;left++)
            for(int right=left<0?-1:0;right<=(left<0?-1:7);right++){
                var flags=new HashSet<int>{runeDuel,pickArena+i,yes,hubReady};
                if(dark)flags.Add(darkPath);
                if(left>=0)flags.Add(Top(1));
                for(int n=1;n<=left;n++)flags.Add(Access(n+1,false));
                for(int n=1;n<=right;n++)flags.Add(Access(n+1,true));
                int warp=0;
                for(int j=0;j<route.Count;j++){
                    var op=route[j];var a0=op.ArgData;
                    if(op.Bank==1000&&op.ID==4)break;
                    if(op.Bank==1003&&op.ID is 101 or 1 && flags.Contains(Int(a0,4))==(a0[1]==1))
                        j=op.ID==1?j+a0[0]:route.FindIndex(x=>x.Bank==1014&&x.ID==a0[0]);
                    if(op.Bank==2003&&op.ID is 66 or 69){
                        if(a0[8]==1)flags.Add(Int(a0,4));else flags.Remove(Int(a0,4));
                    }
                    if(op.Bank==2003&&op.ID is 22 or 63)flags.RemoveWhere(x=>x>=Int(a0)&&x<=Int(a0,4));
                    if(op.Bank==2003&&op.ID==14){warp=Int(a0,4);break;}
                }
                bool ok=!dark && Math.Min(left,right)>=i;
                Check(warp==(ok?Lake.Base+ArenaOffset.PlayerEntry:0) && flags.Contains(runeDuel)==ok,"Duel gate "+i+"/"+left+"/"+right);
                if(!ok)continue;
                Check(flags.Contains(active+duelTier)&&flags.Contains(ashRun),"Duel path");
                flags.Add(partyReady);
                for(int k=0;k<8;k++){
                    var test=new HashSet<int>(flags);
                    var awards=Collect(lake.Events.Single(e=>e.ID==DuelEvent(k)),test);
                    Check(test.Contains(duelWin)==(k==i) && awards.Count==(!online&&k==i&&goods[i]!=0?1:0) &&
                        !test.Contains(finalClear)&&!test.Contains(lastWave+14),"Duel isolation");
                }
                foreach(int loss in hard?new[]{death,retreat,wiped,retired}:new[]{death})
                    Check(Collect(fight,new HashSet<int>(flags){loss}).Count==0,"Lost duel prize");
            }
        }
        Console.WriteLine($"VERIFIED 1040 duel routes, six unique Great Runes, Rune Arc, online={online}, hardcore={hard}");
    }
}
