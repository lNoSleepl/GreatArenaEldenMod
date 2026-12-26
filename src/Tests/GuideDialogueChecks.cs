using SoulsFormats;
partial class Program
{
    static void CheckGuideGreeting(ESD talk,bool ash)
    {
        var m=talk.StateGroups[2147483644];
        Check(m[0].Conditions.First().TargetState==8,"Guide entry");
        int Next(int state,HashSet<int> flags)
        {
            foreach(var c in m[state].Conditions)
            {
                var b=c.Evaluator;
                if(b.SequenceEqual(new byte[]{0x41,0xA1}) ||
                    (b.Length==10 && b[0]==0x4F && b[1]==0x82 && flags.Contains(Int(b,2))==(b[7]==0x41)))
                    return (int)c.TargetState.Value;
            }
            throw new Exception("Missing guide transition");
        }
        int Page(HashSet<int> flags)
        {
            int page=Next(8,flags);
            return page>=61?Next(page,flags):page;
        }
        void ReadPage(HashSet<int> flags,int stage)
        {
            int page=Page(flags);
            var cmd=m[page].EntryCommands.Single();
            Check(cmd.CommandID==17 && Int(cmd.Arguments[1],1)==GuideLine(ash,stage),"Guide line order");
            var after=m[page].Conditions.Single();
            Check(after.Evaluator.SequenceEqual(Convert.FromHexString(dialogClosed)) && Page(flags)==page,"Interrupted guide dialogue");
            int receipt=(int)after.TargetState.Value;
            var mark=m[receipt].EntryCommands.Single();
            Check(mark.CommandID==11 && Int(mark.Arguments[0],1)==GuideHeard(ash,stage)
                && Int(mark.Arguments[1],1)==1 && Next(receipt,flags)==1,"Guide receipt");
            flags.Add(GuideHeard(ash,stage));
        }
        for(int own=0;own<=lastStage;own++)
        for(int other=0;other<=lastStage;other++)
        {
            var flags=new HashSet<int>{Top(1)};
            for(int t=1;t<=other;t++)flags.Add(Access(t+1,!ash));
            for(int t=1;t<=own;t++)flags.Add(Access(t+1,ash));
            for(int t=0;t<=lastStage;t++)flags.Add(GuideHeard(!ash,t));
            ReadPage(flags,0);
            if(own>0)ReadPage(flags,own);
            Check(Page(flags)==1,"Repeated guide dialogue");
            for(int t=own+1;t<=lastStage;t++)
            {
                flags.Add(Access(t+1,ash));
                ReadPage(flags,t);
                Check(Page(flags)==1,"Guide menu after progress");
            }
        }
    }
}
