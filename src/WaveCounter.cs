using SoulsFormats;
using Inst = SoulsFormats.EMEVD.Instruction;

partial class Program
{
    // Scene-local bits in group 11102, outside the party trace and formation ranges.
    const int hudSlots=11102770, hudSize=13, hudEvent=2491;
    static void AttachCounter(EMEVD script,Arena d,bool partyMode)
    {
        int watcher=d.Base+hudEvent;
        if (!script.Events.Any(x=>x.ID==watcher))
        {
            Prefix(script.Events.Single(x=>x.ID==0),()=>Reset(hudSlots,hudSlots+2*hudSize-1));
            New(script,watcher,false);
            LocalEvent();
            void Arg(int dst,int src)=>ev.Parameters.Add(new EMEVD.Parameter(ev.Instructions.Count,dst,src,4));
            Arg(4,4);
            Flag(0);
            Wait(.6f);
            Arg(4,0);
            I(4,0,(sbyte)-1,0,B(1),(sbyte)0,1f);
            // Release guest observers when the host finishes the wave.
            Arg(4,12);
            IfFlag(0,1,-1);
            I(0,0,(sbyte)0,B(1),(sbyte)-1);
            Arg(4,8);
            Flag(0);
            Stop();
        }
        for(int w=1;w<=15;w++)
        {
            var move=script.Events.Single(e=>e.ID==d.Base+ArenaOffset.Position+w);
            var code=move.Instructions;
            Check(move.Parameters.Count==0 && code[0].Bank==3 && code[0].ID==0 &&
                Int(code[0].ArgData,4)==spawnSignal+w-1,"Unexpected wave entry");
            var extra=new Dictionary<int,Inst>();
            int next=0;
            for(int j=0;j<code.Count;j++)
            {
                var i=code[j]; var a=i.ArgData;
                if(partyMode ? !(i.Bank==2000 && i.ID==0 && Int(a,4)==d.Base+ArenaOffset.Monitor)
                             : !(i.Bank==2004 && i.ID==5 && a[4]==1)) continue;
                int slot=partyMode ? Int(a,12)-traceSlot : next++;
                if(partyMode && Int(a,12)==shadowTrace) slot=12;
                int id=partyMode ? Int(a,8) : Int(a);
                Check(slot>=0 && slot<hudSize,"HUD slot overflow");
                extra.Add(j,new Inst(2000,0,new object[]{(w-1)*hudSize+slot,watcher,id,
                    hudSlots+slot,hudSlots+hudSize+slot,(partyMode?complete:cleared)+w-1}));
            }
            Check(extra.Count>0,"Missing wave observers");
            // Keep the observer inside exactly the same variant and party-size branches.
            for(int j=0;j<code.Count;j++)
                if(code[j].Bank==1003 && code[j].ID==1)
                {
                    var a=code[j].ArgData;
                    int end=j+a[0];
                    a[0]=checked((byte)(a[0]+extra.Keys.Count(k=>k>j && k<=end)));
                }
            foreach(var j in extra.Keys.OrderDescending()) code.Insert(j+1,extra[j]);
            code.Insert(1,new Inst(2003,22,new object[]{hudSlots,hudSlots+2*hudSize-1,B(0)}));
        }
    }
}
