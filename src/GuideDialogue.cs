using SoulsFormats;
partial class Program
{
    static readonly Content.Message[][] guideLines = [
        Content.Read<Content.Message[]>("Content/Story/MemoryGuide"),
        Content.Read<Content.Message[]>("Content/Story/AshGuide")
    ];
    static int GuideLine(bool ash,int stage) => msg+860+(ash?10:0)+stage;
    static int GuideHeard(bool ash,int stage) =>
        FlagRegistry.Start(ash?"story.guide.ash":"story.guide.memory")+stage;

    static void GuideText(bool ru,Action<int,string> add)
    {
        foreach(bool ash in new[]{false,true})
        {
            var lines=guideLines[ash?1:0];
            Check(lines.Length==stageCount,"Expected one greeting and seven guide responses");
            for(int i=0;i<lines.Length;i++)
                add(GuideLine(ash,i),ru?lines[i].Ru:lines[i].En);
        }
    }

    static void GuideGreeting(ESD talk,bool ash)
    {
        var m=talk.StateGroups[2147483644];
        static ESD.Condition Is(int id,int value,int next) =>
            new(next,[0x4F,0x82,..BitConverter.GetBytes(id),0x85,B(0x40+value),0x95,0xA1]);
        static ESD.Condition Always(int next) => new(next,[0x41,0xA1]);

        // Use the highest clear on this path, including for returning characters.
        // A heard response goes straight to the menu, never to older dialogue.
        m[8].Conditions=[Is(GuideHeard(ash,0),0,40)];
        for(int i=lastStage;i>=0;i--)
        {
            int show=40+i, heard=GuideHeard(ash,i);
            if(i>0)
            {
                m[8].Conditions.Add(Is(Access(i+1,ash),1,60+i));
                m.Add(60+i,new ESD.State{Conditions=[Is(heard,1,1),Always(show)]});
            }
            m.Add(show,new ESD.State {
                EntryCommands=[new ESD.CommandCall(1,17,Number(7),Number(GuideLine(ash,i)),Number(1),Number(0),Number(1))],
                Conditions=[new ESD.Condition(50+i,Convert.FromHexString(dialogClosed))]
            });
            m.Add(50+i,new ESD.State {
                EntryCommands=[TalkFlag(heard)],
                Conditions=[Always(1)]
            });
        }
        m[8].Conditions.Add(Always(1));
    }
}
