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
    static void Home() => Warp(hub, homePlayer);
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
    static int balconyOpen => FlagRegistry.Start("story.balcony");
    const int balconyExit = 11102626;
    static void BalconyExit(EMEVD script)
    {
        New(script, balconyExit, restartOnRest: true);
        LocalEvent();
        Goto(0, balconyOpen);
        IfFlag(balconyOpen);
        Save();
        Label(0);
        Enable(balconyGuard, 0);
        I(2004, 29, balconyGuard, B(1));
        I(2005, 3, balconyBarrier, B(0));
    }
    static void SecureBalcony(MSBE map, EMEVD script)
    {
        // Keep the native invasion barrier in its doorway. Also recover players
        // who loaded beyond it or downstairs in a save made before this patch.
        HideBlade(map,script);
        BalconyExit(script);
        var gate = map.Parts.Assets.Single(a => a.EntityID == balconyBarrier);
        // Vanilla only loads this asset in the invasion layer (0x04).
        gate.MapStudioLayer = map.Parts.Assets.Single(a => a.EntityID == graceAsset).MapStudioLayer;
        void Recovery(int id, int eventId, string name, Vector3 position, float yaw, float width, float depth)
        {
            var area = (MSBE.Region.Other)map.Regions.Others.Single(r => r.EntityID == regionTemplate).DeepCopy();
            area.Name = "GreatBattle_" + name;
            area.EntityID = (uint)id;
            area.RegionID = map.Regions.GetEntries().Max(r => r.RegionID) + 1;
            area.Position = position;
            area.Rotation = new(0, yaw, 0);
            area.Shape = new MSB.Shape.Box { Width = width, Depth = depth, Height = 8f };
            map.Regions.Others.Add(area);

            if(id==lowerHall) return; // Landing trigger only. Leaving the hall requires the sign.
            New(script, eventId, restartOnRest: true);
            LocalEvent();
            I(3, 2, (sbyte)0, B(1), 10000, id, 1);
            if (id == balconyLanding) EndIf(balconyOpen);
            // Same in-map warp as native event 11100690. The guard is always
            // on the table floor, including after the Herald leaves the hub.
            I(2004, 42, 10000, B(1), tableSpawn, -1, balconyGuard);
            Wait(1.0f);
            Stop(1);
        }
        var outward = Vector3.Transform(Vector3.UnitZ, Matrix4x4.CreateRotationY(gate.Rotation.Y * MathF.PI / 180));
        Recovery(balconyLanding, returnFromLanding, "Landing", gate.Position + outward * 7.25f - Vector3.UnitY * .5f, gate.Rotation.Y, 15, 14);
        // Align the recovery volume with the hall. Leave the staircase and
        // corridor behind the smith outside its near edge.
        var center=new Vector3(-322.8f,-34f,-308f);
        var shift=Vector3.Transform(new Vector3(32,0,26),Matrix4x4.CreateRotationY(-MathF.PI/6));
        Recovery(lowerHall, returnFromHall, "LowerHall", center+shift, -30, 120, 68);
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
        var table = a.Parts.Assets.Single(x => x.EntityID == graceAsset).Position;
        var floor = a.Parts.Enemies.Single(x => x.EntityID == graceActor).CollisionPartName;
        for (int j = 0; j <= guardSlot; j++)
        {
            var placement = Actor(j);
            var npc = (MSBE.Part.Enemy)a.Parts.Enemies.Single(x => x.EntityID == placement.Source).DeepCopy();
            npc.EntityID = (uint)(j == guardSlot ? balconyGuard : herald + j);
            npc.InstanceID = (j <= vendorCount ? 9700 : 9703) + j;
            npc.Name = "c0000_" + npc.InstanceID;
            npc.Position = new Vector3(placement.Position);
            // Characters face local -Z at yaw zero. Keep the arena convention separate.
            var offset = npc.Position - table;
            npc.Rotation = new(0, placement.Rotation ?? MathF.Atan2(offset.X, offset.Z) * 180 / MathF.PI, 0);
            npc.CollisionPartName = floor;
            npc.TalkID = 689001110 + j * 1000000;
            npc.WalkRouteName = null;
            Array.Clear(npc.EntityGroupIDs);
            npc.BackupEventAnimID = -1;
            a.Parts.Enemies.Add(npc);
        }
        PlaceStranger(a);
        PlaceRuneGuide(a);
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
        SecureBalcony(a,s);
        DarkGrace(a,s);
        FinishOpening(s);
        BloodiedExchange(s);
        New(s, enterHub, restartOnRest: true);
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
        I(2003, 23, tableSpawn);
        Flag(ashRequest,0);
        Flag(leaveCourt,0);
        Flag(courtReturn,0);
        Flag(trial,0);
        Flag(trialWon,0);
        ShowGuides();
        RuneEntry();
        I(1003, 1, B(4), B(1), B(0), balconyOpen);
        I(2005, 3, balconyBarrier, B(1));
        I(2004, 29, balconyGuard, B(0));
        Enable(balconyGuard, 1);
        I(2004, 15, balconyGuard, B(1));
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
        New(s, settleRun, restartOnRest: true);
        Wait(1.1f);
        Settlement();
        New(s, launchArena, restartOnRest: true);
        IfFlag(yes);
        IfFlag(hubReady);
        Flag(yes, 0);
        Wait(0.4f);
        // Only the host executes this path in co-op. Check the world unlock again
        // even if a stale menu or a guest requested an unavailable destination.
        Flag(singleArena, 0);
        Flag(emptyCourt,0);
        SkipOff(Top(1),1);
        Flag(emptyCourt);
        SkipOff(heraldSlain,1);
        Flag(emptyCourt);
        SelectHeraldRetry();
        GuardClosedCourt();
        SelectSpirit();
        DuelRoute();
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
        // A confirmation without an explicit menu selection cannot start a run.
        Stop(1);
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
            // Capture the chosen arena's permanent clear state before wave 15 updates it.
            Flag(seedEligible,0);
            foreach(bool ash in new[]{false,true})
            {
                I(1003,1,B(2),B(ash?0:1),B(0),ashRun);
                I(1003,1,B(1),B(1),B(0),Access(t+1,ash));
                Flag(seedEligible);
            }
            I(2003, 23, tableSpawn);
            Go(t);
        }
        Label(8);
        Flag(runeDuel,0);
        Reset(pickArena, pickArena + lastStage);
        Stop(1);
        ArcUnlock(s);
        SpiritBell(s);
        SpiritReset(s);
        FireHeart(s);
        HallActors(a,WaveBrain(543850000));
        InquisitionActors(a);
        HallEvents(s);
        WriteMap(hub, a);
        WriteEvents(hub, s);
    }
}
