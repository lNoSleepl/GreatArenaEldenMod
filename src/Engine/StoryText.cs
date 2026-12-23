global using static StoryText;

internal static class StoryText
{
    internal static Content.Message[] heraldLines => Content.Story.Introduction;
    internal static string Text(string key,bool ru) {
        var line=Content.Messages[key];
        return (ru ? line.Ru : line.En).Replace("{seconds}",Content.Online.ArrivalSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }
    internal static Content.Message[] victoryLines => Content.Story.Victory;
}
