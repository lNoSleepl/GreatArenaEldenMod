using SoulsFormats;
using Event = SoulsFormats.EMEVD.Event;
using Inst = SoulsFormats.EMEVD.Instruction;

partial class Program
{
    // A ticket is local to the player who entered combat. The host publishes
    // the settlement result, which remains readable until the next departure.
    static int guestTicket=>FlagRegistry.Start("rewards.party");
    static int waveReceipt=>guestTicket+1;
    static int shadeReceipt=>FlagRegistry.Start("rewards.party.shade");
    const int guestSettlement=11102486;
    static bool IsWaveBundle(int id) =>
        id>=lot && id<lot+stageCount*1000 && (id-lot)%1000 is >=10 and <=150 && id%10==0;

    static void RegisterWaveGuest(EMEVD s,Arena d,Event ctor)
    {
        int at=ctor.Instructions.FindIndex(i=>i.Bank==2000 && i.ID==0 && Int(i.ArgData,4)==d.Base+ArenaOffset.Battle);
        Check(at>=0,"Missing wave ticket anchor");
        int id=d.Base+ArenaOffset.WaveTicket;
        foreach(var p in ctor.Parameters.Where(p=>p.InstructionIndex>at))p.InstructionIndex++;
        ctor.Instructions.Insert(at+1,new Inst(2000,0,new object[]{0,id,0}));
        New(s,id,false);
        LocalEvent();
        Flag(guestTicket,0);
        Init(d.Base+ArenaOffset.StoryTicket);
        IfFlag(partyReady);
        I(3,6,(sbyte)0,(sbyte)1); // the client role can settle after the warp
        EndIf(arrivalCancelled);
        EndIf(active+Tier(d),0);
        Flag(guestTicket);
        Stop();
        RegisterStoryRun(s,d);
    }

    static void LocalWaveRewards(EMEVD s,Event settle)
    {
        // Keep the original bundles (including their material/weapon rolls).
        // Do not broadcast them as well, even when a client loads before the host.
        var code=settle.Instructions;
        foreach(var op in code.Where(i=>i.Bank==2003 && i.ID==36 && IsWaveBundle(Int(i.ArgData))))
            op.ID=4;
        // Only the completed/death branch falls through. In hardcore this
        // branch is restricted to a victory. Early exits pay on the arena.
        int end=code.FindIndex(i=>i.Bank==1014 && i.ID==18);
        Check(end>0,"Missing wave reward cleanup");
        ev=new Event(0);
        Goto(15,shadeRun,0);
        Net(shadeReceipt);
        Label(15);
        WhenSet(finalClear,()=>Net(personalWin));
        Net(waveReceipt);
        code.InsertRange(end,ev.Instructions);
        // Do not clear lastTier and lastWave before a late client can read
        // the receipt. LaunchArena resets both before setting the next arena.
        var reset=code.Single(i=>i.Bank==2003 && i.ID==63 && Int(i.ArgData)==firstTier && Int(i.ArgData,4)==lastWave+14);
        BitConverter.GetBytes(lastTier-1).CopyTo(reset.ArgData,4);
        // Recheck after the loading delay in case this peer initially
        // appeared to be the host.
        int start=code.FindIndex(i=>i.Bank==1003 && i.ID==101 && Int(i.ArgData,4)==attempt);
        Check(start>0,"Missing settlement gate");
        code.Insert(start,new Inst(1003,6,new object[]{B(0),(sbyte)1}));

        New(s,guestSettlement);
        LocalEvent();
        EndIf(guestTicket,0);
        EndIf(arrivalCancelled);
        IfFlag(waveReceipt);
        I(3,6,(sbyte)0,(sbyte)1);
        Wait(.5f);
        EndIf(waveReceipt,0);
        EndIf(guestTicket,0);
        EndIf(arrivalCancelled);
        EndIf(retired);
        EndIf(wiped);
        EndIf(retreat);
        I(1003,5,B(1),(sbyte)1);
        Stop();
        Flag(guestTicket,0);
        for(int t=0;t<stageCount;t++)
            WhenSet(lastTier+t,()=>{
                for(int w=1;w<=15;w++)
                    WhenSet(lastWave+w-1,()=>{
                        Give(PartialLot(t,w));
                        if(t>0)WhenSet(shadeReceipt,()=>Give(ShadeLot(t,w,0)));
                        Msg(msg+300+t*20+w);
                        Jump(0);
                    });
            });
        Label(0);
        Save();
        Stop();
    }
}
