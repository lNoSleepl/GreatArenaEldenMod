using SoulsFormats;
partial class Program
{
    static void CheckGuestWaves(EMEVD script,bool hard)
    {
        var host=script.Events.Single(x=>x.ID==settleRun);
        var guest=script.Events.Single(x=>x.ID==guestSettlement);
        var g=guest.Instructions;
        Check(g[0].Bank==2000 && g[0].ID==2 && g[0].ArgData[0]==0 &&
              g.All(i=>i.Bank!=2003 || i.ID is not (36 or 69 or 63)), "Guest must not broadcast awards or change shared progress");
        Check(script.Events.Single(e=>e.ID==0).Instructions.Count(i=>i.Bank==2000 && i.ID==0 &&
              Int(i.ArgData,4)==guestSettlement)==1,"One guest settlement");
        foreach(var i in g.Concat(host.Instructions))
            Check(coopLengths.Value.TryGetValue((i.Bank,i.ID),out var lens) && lens.Contains(i.ArgData.Length),"Wave payout layout");
        var travel=script.Events.Single(e=>e.ID==launchArena);
        foreach(int flag in new[]{waveReceipt,shadeReceipt})
            Check(travel.Instructions.Count(i=>i.Bank==2003 && i.ID==69 && Int(i.ArgData,4)==flag && i.ArgData[8]==0)==stageCount,"Stale settlement");
        var localLots=host.Instructions.Where(i=>i.Bank==2003 && i.ID==4).Select(i=>Int(i.ArgData)).ToHashSet();
        Check(!host.Instructions.Any(i=>i.Bank==2003 && i.ID==36 && IsWaveBundle(Int(i.ArgData))),"Broadcast duplicates a local bundle");
        List<int> Payout(HashSet<int> f,bool client=true){
            var result=new List<int>();
            for(int k=0;k<g.Count;k++){
                var i=g[k];var a=i.ArgData;
                bool Match()=>f.Contains(Int(a,4))==(a[1]==1);
                switch(i.Bank,i.ID){
                    case (3,0):case (1003,2):if(i.Bank==3?!Match():Match())return result;break;
                    case (3,6):if(!client || a[1]!=1)return result;break;
                    case (1003,5):if(client && a[1]==1)k+=a[0];break;
                    case (1003,1):if(Match())k+=a[0];break;
                    case (1000,4):return result;
                    case (1000,103):k=g.FindIndex(x=>x.Bank==1014 && x.ID==a[0]);break;
                    case (2003,66):Check(Int(a,4)==guestTicket && a[8]==0,"Guest ticket only");f.Remove(guestTicket);break;
                    case (2003,4):result.Add(Int(a));break;
                    case (2000,2):case (2000,5):case (2007,4):case (1014,_):case (1001,0):break;
                    default:throw new Exception("Guest opcode "+i.Bank+"/"+i.ID);
                }
            }
            return result;
        }
        foreach(var (t,d) in Battles())
        foreach(bool dark in new[]{false,true})
        for(int w=0;w<=15;w++){
            if(t==0 && dark)continue;
            var f=new HashSet<int>{attempt,firstTier+t,60000,singleArena,expectedGuests};
            if(w>0){f.Add(lastWave+w-1);f.Add(lastTier+t);}
            if(w==15)f.Add(finalClear);else f.Add(death);
            if(dark)f.Add(shadeRun);
            if(d.AshTier>0)f.Add(ashRun);
            var expected=new List<int>();
            if(w>0 && (!hard || w==15)){
                expected.Add(PartialLot(t,w));
                if(dark)expected.Add(ShadeLot(t,w,0));
            }
            var early=new HashSet<int>(f){guestTicket};
            Check(Payout(early).Count==0 && early.Contains(guestTicket),"Guest arriving before host");
            if(hard && w<15){
                var exit=new HashSet<int>(f){retreat,exitAwarded,guestTicket};
                exit.Remove(death);
                Collect(host,exit);
                Check(!exit.Contains(waveReceipt) && Payout(exit).Count==0,"No full reward on an insured exit");
            }
            var paid=Collect(host,f);
            Check(paid.Where(localLots.Contains).SequenceEqual(expected),"Host wave payout "+d.Id+"/"+w);
            Check(Collect(host,f).Count==0,"Second host award");
            Check(Payout(new(f)).Count==0 && Payout(new(f){guestTicket},false).Count==0,"No visitor or host double payment");
            foreach(int flag in new[]{retired,wiped,retreat,arrivalCancelled})
                Check(Payout(new(f){guestTicket,flag}).Count==0,"Ineligible guest");
            for(int n=0;n<3;n++){
                var peer=new HashSet<int>(f){guestTicket};
                Check(Payout(peer).SequenceEqual(expected) && Payout(peer).Count==0,"Guest settlement "+d.Id+"/"+w);
            }
        }
        Console.WriteLine("VERIFIED local guest wave bundles, 15 arenas, early/late arrival, three guests, replay, hardcore="+hard);
    }
}
