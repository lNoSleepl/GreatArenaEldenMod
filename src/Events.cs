using SoulsFormats;
using System.Numerics;
using static System.Console;
using Event = SoulsFormats.EMEVD.Event;
using Inst = SoulsFormats.EMEVD.Instruction;
partial class Program
{
    static Event ev;
    static void I(int b, int n, params object[] args)
    {
        ev.Instructions.Add(new Inst(b, n, args));
    }
    static byte B(int x) => (byte)x;
    static void Flag(int id, int value = 1) => I(2003, 66, B(0), id, B(value));
    static void Reset(int first, int last) => I(2003, 22, first, last, B(0));
    static void IfFlag(int id, int value = 1, int group = 0) => I(3, 0, (sbyte)group, B(value), B(0), id);
    static void Goto(int label, int flag, int value = 1) => I(1003, 101, B(label), B(value), B(0), flag);
    static void Label(int label) => I(1014, label);
    static void Stop(int restart = 0) => I(1000, 4, B(restart));
    static void EndIf(int flag, int value = 1, int restart = 0) => I(1003, 2, B(restart), B(value), B(0), flag);
    static void Wait(float f) => I(1001, 0, f);
    static void Save() => I(2000, 5, B(0));
    static void Msg(int id) => I(2007, 4, id);
    static void Give(int id) => I(2003, 4, id);
    static void Enable(int id, int value) => I(2004, 5, id, B(value));
    static void Brain(int id, int value) => I(2004, 1, id, B(value));
    static void Init(int id) => I(2000, 0, 0, id, 0);
    static void New(EMEVD s, int id, bool init = true, bool restartOnRest = false)
    {
        if (s.Events.Any(x => x.ID == id))
            throw new Exception("Event collision " + id);
        if (init)
        {
            ev = s.Events.Single(x => x.ID == 0);
            Init(id);
        }
        ev = new Event(id, restartOnRest ? Event.RestBehaviorType.Restart : Event.RestBehaviorType.Default);
        s.Events.Add(ev);
    }
    static void Warp(string map, int player)
    {
        var a = map[1..].Split('_').Select(byte.Parse).ToArray();
        I(2003, 14, a[0], a[1], a[2], a[3], player, 0);
    }
    static void Home() => Warp(hub, 11100980);
    static void Go(int t)
    {
        Flag(active + t);
        Save();
        Wait(0.3f);
        WarpPath(t);
    }
    static void Alive()
    {
        I(4, 0, (sbyte)14, 10000, B(1), (sbyte)0, 1f);
        I(1000, 2, B(0), B(1), (sbyte)14);
    }
    static void WriteEvents(string m, EMEVD s)
    {
        var path = target + evPath(m);
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        s.Write(path);
        var back = EMEVD.Read(path);
        if (back.Events.Count != s.Events.Count || back.Events.Zip(s.Events).Any(x => x.First.ID != x.Second.ID || !x.First.Instructions.Select(a => (a.Bank, a.ID, Convert.ToHexString(a.ArgData))).SequenceEqual(x.Second.Instructions.Select(a => (a.Bank, a.ID, Convert.ToHexString(a.ArgData))))))
            throw new Exception("Events " + m);
        WriteLine($"OK {m} events={back.Events.Count}");
    }
    static void WriteMap(string m, MSBE a)
    {
        var path = target + mapPath(m);
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        a.Write(path);
        var back = MSBE.Read(path);
        if (back.Parts.Enemies.Count != a.Parts.Enemies.Count || !back.Parts.Enemies.Select(x => (x.EntityID, x.ModelName, x.NPCParamID, x.Position, x.CollisionPartName)).SequenceEqual(a.Parts.Enemies.Select(x => (x.EntityID, x.ModelName, x.NPCParamID, x.Position, x.CollisionPartName))))
            throw new Exception("Map " + m);
    }
    const int pickArena = 11100520, singleArena = 11100528;
    static int Top(int t) => unlocked + t;
    const int graceActor = 11100950, graceAsset = 11101950, graceId = 11100000, graceWarp = 71190;
    // Native event selects the Roundtable prompt (6102/6103) instead of the small field grace.
    const int tableGraceEvent = 11100790, tableGraceMode = 11102790;
    const int lowerHall=11102612, returnFromHall=11102611, tableSpawn=11102020;
    static void BalconyReturn(MSBE map, EMEVD script)
    {
        // The Cipher Pata pickup is a map treasure, independent of NPC drops.
        Check(map.Events.Treasures.RemoveAll(t=>t.ItemLotID==11100000 && t.TreasurePartName=="AEG099_600_9000")==1,
            "Lower hall pickup");
        var hall=(MSBE.Region.Other)map.Regions.Others.Single(r=>r.EntityID==11102766).DeepCopy();
        hall.Name="GreatBattle_LowerHall";
        hall.EntityID=lowerHall;
        hall.Position=new(-297f,-34f,-294f);
        hall.Rotation=Vector3.Zero;
        hall.Shape=new MSB.Shape.Box { Width=120f, Depth=120f, Height=8f };
        map.Regions.Others.Add(hall);

        // A local in-map warp also recovers a save loaded in a side room.
        // Copy the herald's upper-floor collision without reloading the lobby.
        New(script,returnFromHall,restartOnRest:true);
        LocalEvent();
        I(3,2,(sbyte)0,B(1),10000,lowerHall,1);
        I(2004,74,10000,B(1),tableSpawn,-1,herald,B(0),B(1));
        Wait(1.5f);
        Stop(1);
    }
    static void Lobby()
    {
        var a = Map(hub);
        var s = Script(hub);
        var ctor = s.Events.Single(x => x.ID == 0);
        var pre = s.Events.Single(x => x.ID == 50);
        Check(ctor.Parameters.Count == 0 && pre.Parameters.Count == 0, "Hub constructor parameters");
        ctor.Instructions.RemoveAll(i => i.Bank == 2000 && !(i.ID == 0 && Int(i.ArgData, 4) is 11100020 or 11100030 or 11100031 or 11102600 or 11102602 or 11102605 or 11102606 or 11102620 or 11103700 or tableGraceEvent));
        pre.Instructions.RemoveAll(i => i.Bank == 2000 && Int(i.ArgData, 4) == 11100680);
        var inactive = a.Parts.Enemies.Where(x => x.EntityID != graceActor && x.EntityID != 11100140 && x.EntityID != 11100715 && x.EntityID != 11100775).ToList();
        void HideVanillaActors()
        {
            foreach (var extra in inactive)
            {
                int id = (int)extra.EntityID;
                Enable(id, 0);
                I(2004, 29, id, B(1));
            }
        }
        ev = pre;
        HideVanillaActors();
        var hewg = s.Events.Single(x => x.ID == 11103700);
        Prefix(hewg, () => EndIf(smith, 0));
        var back = (MSBE.Region.Other)a.Regions.Others.First(x => x.EntityID == 11102766).DeepCopy();
        back.Name = "GreatBattle_Balcony";
        back.EntityID = portal;
        back.Position = new(-305.236f, -19.889f, -297.818f);
        back.Shape = new MSB.Shape.Sphere(2.25f);
        a.Regions.Others.Add(back);
        // Keep the table, its chairs and the routes out of the hall clear.
        var table = a.Parts.Assets.Single(x => x.EntityID == graceAsset).Position;
        Vector3[] spots = [
            new(-331.39f, -21.96f, -307.78f),
            new(-325.05f, -21.96f, -316.64f),
            new(-318.50f, -21.96f, -315.58f),
            new(-318.62f, -21.96f, -300.95f),
            new(-328.04f, -21.96f, -314.13f),
            new(-314.72f, -21.96f, -308.39f),
            new(-326.45f, -21.96f, -299.93f)
        ];
        for (int j = 0; j <= vendorCount; j++)
        {
            var npc = (MSBE.Part.Enemy)a.Parts.Enemies.Single(x => x.EntityID == new[] { 11100730, 11100725, 11100750, 11100735, 11100710, 11100745, 11100740 }[j]).DeepCopy();
            npc.EntityID = (uint)(herald + j);
            npc.Name = "c0000_" + (9700 + j);
            npc.InstanceID = 9700 + j;
            npc.Position = spots[j];
            var inward = table - npc.Position;
            npc.Rotation = new(0, MathF.Atan2(inward.X, inward.Z) * 180 / MathF.PI, 0);
            npc.TalkID = 689001110 + j * 1000000;
            npc.WalkRouteName = null;
            Array.Clear(npc.EntityGroupIDs);
            npc.BackupEventAnimID = -1;
            a.Parts.Enemies.Add(npc);
        }
        PlaceGuides(a);
        foreach (var extra in inactive)
        {
            extra.TalkID = 0;
            // Keep disabled actors on the floor: a grace reset can briefly reload them.
            // Local rows also prevent rewards if the engine still processes a death.
            int row = 88100000 + (int)extra.EntityID % 10000;
            var hidden = CopyRow("NpcParam", extra.NPCParamID, row);
            Set(hidden, "getSoul", 0);
            Set(hidden, "itemLotId_enemy", -1);
            Set(hidden, "itemLotId_map", -1);
            extra.NPCParamID = row;
        }
        // Preconstructor 50 only covers loading. Grace restores map actors and
        // clears temporary flags, so restart both ends of the travel handshake.
        BalconyReturn(a,s);
        FinishOpening(s);
        New(s, 11102490, restartOnRest: true);
        HideVanillaActors();
        // Native Roundtable grace and t000001000. Reapply the leveling gates on
        // every visit, including saves that skipped the introductory chapel.
        Flag(graceId);
        Flag(graceWarp);
        Flag(4680);
        Flag(4699);
        Enable(graceActor, 1);
        I(2004, 29, graceActor, B(0));
        I(2004, 15, graceActor, B(1));
        Flag(joined);
        Flag(unlocked);
        Reset(active, active + lastStage);
        Reset(cleared, cleared + 14);
        Reset(yes, cancel);
        Reset(pickArena, pickArena + lastStage);
        Flag(hubReady, 0);
        I(2003, 23, 11102020);
        Flag(ashRequest,0);
        Flag(leaveCourt,0);
        Flag(courtReturn,0);
        ShowGuides();
        for (int j = 1; j <= vendorCount; j++)
        {
            int id = herald + j;
            Enable(id, 0);
            I(2004, 29, id, B(1));
            Goto(4 + j, VendorFlag(j), 0);
            I(2004, 29, id, B(0));
            Enable(id, 1);
            I(2004, 15, id, B(1));
            Label(4 + j);
        }
        Goto(11, smith);
        Enable(11100715, 0);
        I(2004, 29, 11100715, B(1));
        Label(11);
        Wait(1.0f);
        // The old final boss now opens the seventh arena, never the eighth.
        SkipOff(oldVictory, 1);
        Flag(Top(6));
        // Saves from 0.7 have permanent clear flags but no intermediate stock flags.
        for (int t = 1; t < stageCount; t++)
        {
            SkipOff(t == lastStage ? won : Top(t + 1), 2);
            Flag(StockFlag(t, 1));
            Flag(StockFlag(t, 2));
        }
        EndIf(gift);
        Lot(lot + 9000, 8590);
        Lot(lot + 9001, 8158);
        Give(lot + 9000);
        Flag(gift);
        Save();
        EndIf(attempt);
        Msg(msg + 3);
        New(s, 11102493, restartOnRest: true);
        Wait(1.1f);
        Settlement();
        New(s, 11102492, restartOnRest: true);
        I(3, 2, (sbyte)0, B(1), 10000, portal, 1);
        EndIf(Top(1));
        Msg(msg + 7);
        Wait(3f);
        I(1003, 201, B(1), B(0), 10000, portal, 1);
        Flag(yes);
        Stop();
        New(s, 11102491, restartOnRest: true);
        IfFlag(yes);
        IfFlag(hubReady);
        Flag(yes, 0);
        Wait(0.4f);
        // Only the host executes this path in co-op. Check the world unlock again
        // even if a stale menu or a guest requested an unavailable destination.
        Flag(singleArena, 0);
        Flag(ashRun,0);
        SkipOff(ashRequest,1);
        Flag(ashRun);
        Flag(ashRequest,0);
        for (int t = 0; t < stageCount; t++)
        {
            SkipOff(pickArena + t, 7);
            Goto(8, Top(t), 0);
            SkipOff(ashRun,1);
            Goto(8, Access(t,true),0);
            I(1003,1,B(1),B(1),B(0),ashRun);
            Goto(8, Access(t,false),0);
            Flag(singleArena);
            Goto(t, pickArena + t);
        }
        // The balcony only serves as a shortcut before the fork.
        Goto(8,Top(1));
        Flag(singleArena);
        for (int t = 0; t < stageCount; t++)
        {
            Label(t);
            Reset(pickArena, pickArena + lastStage);
            Reset(active, active + lastStage);
            Reset(cleared, cleared + 14);
            Flag(death, 0);
            Reset(firstTier, lastWave + 14);
            Flag(attempt);
            Flag(firstTier + t);
            I(2003, 23, 11102020);
            Go(t);
        }
        Label(8);
        Reset(pickArena, pickArena + lastStage);
        Stop(1);
        WriteMap(hub, a);
        WriteEvents(hub, s);
    }
}
