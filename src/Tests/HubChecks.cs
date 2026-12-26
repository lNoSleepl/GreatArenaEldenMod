using SoulsFormats;
using System.Numerics;
using static System.Console;
partial class Program
{
    static void CheckBalcony(EMEVD script,MSBE map)
    {
        bool Inside(int id, Vector3 p)
        {
            var r = map.Regions.Others.Single(x => x.EntityID == id);
            var box = (MSB.Shape.Box)r.Shape;
            var d = Vector3.Transform(p-r.Position, Matrix4x4.CreateRotationY(-r.Rotation.Y*MathF.PI/180));
            return Math.Abs(d.X)<=box.Width/2 && Math.Abs(d.Z)<=box.Depth/2 && d.Y>=0 && d.Y<=box.Height;
        }
        var entry = script.Events.Single(e => e.ID == enterHub).Instructions;
        var skip=entry.Single(i=>i.Bank==1003 && i.ID==1 && Int(i.ArgData,4)==balconyOpen);
        var exit=script.Events.Single(e=>e.ID==balconyExit).Instructions;
        Check(skip.ArgData[0]==4 && skip.ArgData[1]==1 && Int(entry[entry.IndexOf(skip)+1].ArgData)==balconyBarrier &&
            exit.Select(i=>(i.Bank,i.ID)).SequenceEqual(new[]{(2000,2),(1003,101),(3,0),(2000,5),(1014,0),(2004,5),(2004,29),(2005,3)}) &&
            Int(exit[1].ArgData,4)==balconyOpen && Int(exit[2].ArgData,4)==balconyOpen &&
            Int(exit[5].ArgData)==balconyGuard && exit[5].ArgData[4]==0 &&
            Int(exit[6].ArgData)==balconyGuard && exit[6].ArgData[4]==1 &&
            Int(exit[7].ArgData)==balconyBarrier && exit[7].ArgData[4]==0,"Balcony stays open on reload");
        var gate = map.Parts.Assets.Single(a => a.EntityID == balconyBarrier);
        var guard = map.Parts.Enemies.Single(n => n.EntityID == balconyGuard);
        var center = map.Parts.Assets.Single(a => a.EntityID == graceAsset).Position;
        var spawn = map.Regions.GetEntries().Single(x => x.EntityID == tableSpawn);
        var balcony = map.Regions.GetEntries().Single(x => x.EntityID == 11102620);
        var outward = Vector3.Normalize(gate.Position-center);
        var across = Vector3.Cross(Vector3.UnitY,outward);
        Check(gate.ModelName=="AEG099_235" && (gate.MapStudioLayer & guard.MapStudioLayer & 1)!=0 && entry.Any(i=>i.Bank==2005 && i.ID==3 &&
            Int(i.ArgData)==balconyBarrier && i.ArgData[4]==1),"Balcony barrier");
        Check(Vector3.Dot(gate.Position-guard.Position,outward) is >.7f and <1.5f &&
            Math.Abs(Vector3.Dot(guard.Position-center,across)) < .2f &&
            entry.Any(i=>i.Bank==2004 && i.ID==15 && Int(i.ArgData)==balconyGuard && i.ArgData[4]==1),"Guard at entrance");
        foreach (var actor in map.Parts.Enemies.Where(n=>n.EntityID>=balconyGuard && n.EntityID<=guide+1))
        {
            var forward = Vector3.Transform(-Vector3.UnitZ, Matrix4x4.CreateRotationY(actor.Rotation.Y*MathF.PI/180));
            Check(Vector3.Dot(forward,Vector3.Normalize(center-actor.Position))>.999f &&
                actor.CollisionPartName==guard.CollisionPartName, "Hub facing and floor "+actor.EntityID);
            Check(!Inside(balconyLanding,actor.Position) && !Inside(lowerHall,actor.Position),"NPC inside recovery area");
        }
        foreach (float side in new[]{-3f,0,3f})
        foreach (float height in new[]{0f,2f,4f})
            Check(Inside(balconyLanding,gate.Position+outward+across*side+Vector3.UnitY*height),"Doorway bypass");
        Check(Inside(balconyLanding,balcony.Position) && !Inside(balconyLanding,spawn.Position)
            && !Inside(balconyLanding,center) && !Inside(lowerHall,spawn.Position) && !Inside(lowerHall,balcony.Position),"Hub recovery overlap");
        var treasure=map.Events.Treasures.Single(t=>t.ItemLotID==doomedLot);
        var pickup=map.Parts.Assets.Single(a=>a.Name==treasure.TreasurePartName);
        Check(!map.Events.Treasures.Any(t=>t.ItemLotID==11100000) && treasure.StartDisabled==1 &&
            treasure.InChest==0 && treasure.ActionButtonID==-1 && pickup.ModelName=="AEG099_990" &&
            pickup.GameEditionDisable==0 && pickup.MapStudioLayer==uint.MaxValue && pickup.EntityID==bladePickup &&
            pickup.PartNames.All(string.IsNullOrEmpty) && pickup.EntityGroupIDs.All(g=>g==0),"Story-gated floor pickup");
        var seal=map.Parts.Assets.Single(a=>a.EntityID==11101570);
        var fog=map.Parts.Assets.Single(a=>a.EntityID==11101573);
        var second=map.Parts.Assets.Single(a=>a.EntityID==11101578);
        var local=Vector3.Transform(pickup.Position-seal.Position,Matrix4x4.CreateRotationY(MathF.PI/6));
        var towardStairs=Vector3.Transform(Vector3.UnitZ,Matrix4x4.CreateRotationY(fog.Rotation.Y*MathF.PI/180));
        Check(local.X is >=-5.6f and <=-5.1f && local.Z is >=-3f and <=-2.4f &&
            pickup.Position.Y-fog.Position.Y is >0f and <.12f &&
            Vector3.Dot(pickup.Position-fog.Position,towardStairs)<-3.5f &&
            Vector3.Dot(pickup.Position-second.Position,Vector3.Transform(Vector3.UnitZ,Matrix4x4.CreateRotationY(second.Rotation.Y*MathF.PI/180)))>5f,
            "Katana between the two seals");
        var calls=script.Events.Single(e=>e.ID==0).Instructions.Where(i=>i.Bank==2000 && i.ID==6);
        Check(calls.Count(i=>Int(i.ArgData,4)==90005620 && Int(i.ArgData,8)==bladeSealOpen &&
            Int(i.ArgData,12)==11101570 && Int(i.ArgData,16)==11101571 && Int(i.ArgData,20)==0)==1 &&
            calls.Count(i=>Int(i.ArgData,4)==90005621 && Int(i.ArgData,8)==bladeSealOpen &&
            Int(i.ArgData,12)==11101573)==1 && (bladeSealOpen<claimBase || bladeSealOpen>=claimBase+8),"One-key seal and matching fog");
        Check(secondSealOpen!=bladeSealOpen && (secondSealOpen<claimBase || secondSealOpen>=claimBase+8) &&
            calls.Count(i=>Int(i.ArgData,4)==90005620 && Int(i.ArgData,8)==secondSealOpen &&
            Int(i.ArgData,12)==11101575 && Int(i.ArgData,16)==11101576 && Int(i.ArgData,20)==0)==1 &&
            calls.Count(i=>Int(i.ArgData,4)==90005621 && Int(i.ArgData,8)==secondSealOpen &&
            Int(i.ArgData,12)==11101578)==1,"Independent second seal and fog");
        Check(!Inside(lowerHall,pickup.Position) && !Inside(balconyLanding,pickup.Position)
            && !Inside(lowerHall,seal.Position) && Inside(lowerHall,new(-315.052f,-31.579f,-262.887f))
            && Inside(lowerHall,new(balcony.Position.X,-32.61f,balcony.Position.Z))
            && Inside(lowerHall,map.Parts.Assets.Single(x=>x.EntityID==11101620).Position),
            "Staircase and lower hall separation");
        foreach(var (id,area) in new[]{(returnFromLanding,balconyLanding),(returnFromHall,lowerHall)})
        {
            var index=map.Regions.Others.Single(r=>r.EntityID==area).RegionID;
            Check(map.Regions.GetEntries().Count(r=>r.RegionID==index)==1,"Duplicate recovery region");
            var code=script.Events.Single(x=>x.ID==id).Instructions.ToList();
            if(id==returnFromHall)
            {
                Check(code.Any(x=>x.Bank==3 && x.ID==24 && Int(x.ArgData,4)==9290 && Int(x.ArgData,8)==hallSign)
                    && !code.Any(x=>x.Bank==3 && x.ID==2),"Manual hall exit only");
                continue;
            }
            if(id==returnFromLanding)
            {
                var stop=code[2];
                Check(stop.Bank==1003 && stop.ID==2 && stop.ArgData[0]==0 && stop.ArgData[1]==1 &&
                    Int(stop.ArgData,4)==balconyOpen,"Free balcony after farewell");
                code.RemoveAt(2);
            }
            Check(code.Select(i=>(i.Bank,i.ID)).SequenceEqual(new[]{(2000,2),(3,2),(2004,42),(1001,0),(1000,4)}) &&
                code[0].ArgData[0]==0 && code[1].ArgData[1]==1 && Int(code[1].ArgData,4)==10000 && Int(code[1].ArgData,8)==area &&
                Int(code[2].ArgData)==10000 && code[2].ArgData[4]==1 && Int(code[2].ArgData,8)==tableSpawn &&
                Int(code[2].ArgData,16)==balconyGuard && code[4].ArgData[0]==1,"Local recovery "+id);
        }
        Check(!script.Events.Any(e=>e.ID==11102492) && !map.Regions.GetEntries().Any(r=>r.EntityID==11102497)
            && !script.Events.SelectMany(e=>e.Instructions).Any(i=>i.Bank==2003 && i.ID is 66 or 69 &&
                Int(i.ArgData,4)==yes && i.ArgData[8]==1),"Arena request outside dialogue");
        WriteLine("VERIFIED katana behind first one-key seal, before second fog.");
        WriteLine("VERIFIED table-facing NPCs, guard, balcony barrier and manual hall exit.");
    }
    static void CheckAfterRest(EMEVD script, MSBE map)
    {
        CheckBalcony(script,map);
        var keeper=map.Parts.Enemies.Single(n=>n.EntityID==runeGuide);
        var traveler=map.Parts.Enemies.Single(n=>n.EntityID==stranger);
        Check(keeper.Position==traveler.Position && keeper.Rotation==traveler.Rotation,"Shared stairs placement");
        EMEVD.Event EventAt(long id) => script.Events.Single(e=>e.ID==id);
        foreach(int id in new[]{enterHub,launchArena,returnFromHall,returnFromLanding,balconyExit,settleRun})
        {
            Check(EventAt(id).RestBehavior==EMEVD.Event.RestBehaviorType.Restart, "Rest handler "+id);
            Check(EventAt(0).Instructions.Count(i=>i.Bank==2000 && i.ID==0 && Int(i.ArgData,4)==id)==1, "Hub initialization "+id);
        }
        var entry=EventAt(enterHub);
        var route=EventAt(launchArena).Instructions;
        var hidden=map.Parts.Enemies.Where(n=>n.NPCParamID is >=88100000 and <88110000).Select(n=>(int)n.EntityID).ToArray();
        Check(hidden.Length==25 && route.Any(i=>i.Bank==3 && i.ID==0 && Int(i.ArgData,4)==hubReady),"Rest route");
        foreach(bool after in new[]{false,true})
        foreach(bool struck in new[]{false,true})
        foreach(bool closed in new[]{false,true})
        for(int mask=0;mask<8;mask++)
        {
            if(closed && (!after || !struck)) continue;
            var flags=new HashSet<int>{gift,joined,unlocked};
            if(closed) flags.Add(spiritDefeated);
            flags.Add(bladeTaken);
            if(struck) flags.Add(darkPath);
            if(after){flags.Add(Top(1));flags.Add(milestoneBase);} // Already settled first clear.
            if((mask&1)!=0)flags.Add(gear);
            if((mask&2)!=0)flags.Add(smith);
            if((mask&4)!=0)flags.Add(spiritsOpen);
            for(int rest=0;rest<3;rest++)
            {
                flags.Remove(hubReady);
                flags.Add(yes);
                flags.Add(pickArena+2);
                var enabled=new Dictionary<int,bool>();
                var disabled=new Dictionary<int,bool>();
                var code=entry.Instructions;
                for(int j=0;j<code.Count;j++)
                {
                    var op=code[j]; var a=op.ArgData;
                    if(op.Bank==1001)break;
                    if(op.Bank==1003 && op.ID==101 && flags.Contains(Int(a,4))==(a[1]==1))
                        j=code.FindIndex(x=>x.Bank==1014 && x.ID==a[0]);
                    if(op.Bank==2004 && op.ID==5)enabled[Int(a)]=a[4]==1;
                    if(op.Bank==2004 && op.ID==29)disabled[Int(a)]=a[4]==1;
                }
                Check(hidden.All(id=>!enabled[id] && disabled[id]),"Vanilla NPC after rest");
                Check(enabled[runeGuide]==(after&&!struck) && disabled[runeGuide]!=(after&&!struck),"Rune guide after rest");
                Check(enabled[balconyGuard] && !disabled[balconyGuard],"Missing guard after rest");
                Check(enabled[herald]==(!after&&!struck) && disabled[herald]==(after||struck) && enabled[graceActor],"Herald or table after rest");
                Check(enabled[stranger]==(struck&&!closed) && disabled[stranger]!=enabled[stranger],"Stranger after rest");
                foreach(var id in new[]{guide,guide+1})
                    Check(enabled[id]==after && disabled[id]!=after,"Guide after rest");
                for(int n=1;n<=vendorCount;n++)
                    Check(enabled[herald+n]==flags.Contains(VendorFlag(n)) && disabled[herald+n]!=enabled[herald+n],"Vendor after rest");
                if(!flags.Contains(smith))Check(!enabled[11100715] && disabled[11100715],"Smith after rest");
                Check(Collect(entry,flags).Count==0 && !flags.Contains(yes) && !flags.Contains(pickArena+2),"Stale choice or repeat gift");
                Check(Collect(EventAt(settleRun),flags).Count==0 && flags.Contains(hubReady),"Rest payout or travel lock");
            }
        }
        WriteLine("VERIFIED 120 Roundtable rest cycles: NPC visibility, no duplicate awards and travel readiness.");
    }
    static void CheckGrace(EMEVD script, MSBE map)
    {
        CheckAfterRest(script,map);
        var actor = map.Parts.Enemies.Single(x => x.EntityID == graceActor);
        var site = map.Parts.Assets.Single(x => x.EntityID == graceAsset);
        Check(actor.TalkID == 1000 && site.ModelName == "AEG099_060"
            && System.Numerics.Vector3.Distance(actor.Position, site.Position) < 0.5f, "Central grace placement");
        Check(script.Events.Single(e => e.ID == 0).Instructions.Count(i => i.Bank == 2009 && i.ID == 3
            && Int(i.ArgData) == graceId && Int(i.ArgData, 4) == graceAsset) == 1, "Grace registration");
        Check(script.Events.Single(e => e.ID == 0).Instructions.Count(i => i.Bank == 2000 && i.ID == 0
            && Int(i.ArgData, 4) == tableGraceEvent) == 1, "Missing Roundtable prompt initializer");
        var mode = script.Events.Single(e => e.ID == tableGraceEvent);
        Check(mode.Instructions.Any(i => i.Bank == 2003 && i.ID == 69 && Int(i.ArgData, 4) == tableGraceMode
            && i.ArgData[8] == 1), "Missing synchronized Roundtable interaction flag");
        var init = script.Events.Single(e => e.ID == enterHub).Instructions.TakeWhile(i => i.Bank != 1001).ToList();
        foreach (int flag in new[] { graceId, graceWarp, 4680, 4699 })
            Check(init.Any(i => i.Bank == 2003 && i.ID == 66 && Int(i.ArgData, 4) == flag && i.ArgData[8] == 1), "Grace flag " + flag);
        Check(init.Any(i => i.Bank == 2004 && i.ID == 5 && Int(i.ArgData) == graceActor && i.ArgData[4] == 1), "Grace disabled");
        WriteLine("VERIFIED Roundtable grace, synchronized table prompt and level-up gates.");
    }
    static void CheckStranger(MSBE map,BND4 archive,BND4 talks)
    {
        var npc=map.Parts.Enemies.Single(n=>n.EntityID==stranger);
        var original=map.Parts.Enemies.Single(n=>n.EntityID==herald);
        var kit=Table("CharaInitParam",archive).Rows.Single(r=>r.ID==npc.CharaInitID);
        var door=map.Parts.Assets.Single(a=>a.EntityID==11101548).Position;
        Check(Vector3.Distance(npc.Position,StrangerStairs(map))<.02f && npc.Position.Y>original.Position.Y &&
            Vector3.Distance(npc.Position,door)<Vector3.Distance(original.Position,door)-4f &&
            npc.Rotation==original.Rotation && npc.TalkID==strangerTalk &&
            npc.CharaInitID==strangerKit && original.CharaInitID!=strangerKit &&
            Convert.ToInt32(kit["equip_Helm"].Value)==930000 && Convert.ToInt32(kit["equip_Armer"].Value)==1940100 &&
            Convert.ToInt32(kit["equip_Subwep_Right"].Value)==-1,"Stranger appearance");
        var talk=ESD.Read(talks.Files.Single(f=>f.Name.EndsWith("t"+strangerTalk+".esd")).Bytes);
        var states=talk.StateGroups[2147483644];
        var gate=states[8].Conditions.Skip(1).ToList();
        var wonGate=states[8].Conditions.First();
        Check(wonGate.TargetState==34 && Int(wonGate.Evaluator,2)==heraldSlain &&
            Int(states[34].Conditions.First().Evaluator,2)==victoryHeard &&
            Int(states[35].EntryCommands.Single().Arguments[1],1)==victoryText &&
            Int(states[36].EntryCommands.First().Arguments[0],1)==victoryHeard,"Stranger victory");
        var options=states[2].EntryCommands;
        Check(options.Count==3 && Int(options[0].Arguments[2],1)==msg+30 && Int(options[1].Arguments[2],1)==spiritName &&
            Enumerable.Range(0,2).All(i=>Int(options[i].Arguments[0],2)==heraldSlain && options[i].Arguments[0][7]==0x40+i &&
            Int(options[i].Arguments[1],1)==1),"Spirit replaces court");
        var line=states[30].EntryCommands.Single();
        var mark=states[31].EntryCommands.Single();
        Check(gate.Count==3 && gate[0].TargetState==32 && Int(gate[0].Evaluator,2)==retryLinePending &&
            Int(states[32].EntryCommands.Single().Arguments[1],1)==retryText && states[32].Conditions.Single().TargetState==33 &&
            Int(states[33].EntryCommands[0].Arguments[0],1)==retryLinePending && states[33].Conditions.Single().TargetState==1,"Stranger retry");
        Check(strangerMet!=heraldMet && gate[1].TargetState==1 && gate[2].TargetState==30 &&
            Int(gate[1].Evaluator,2)==strangerMet && line.CommandID==17 && Int(line.Arguments[1],1)==strangerGreeting &&
            states[30].Conditions.Single().TargetState==31 && states[30].Conditions.Single().Evaluator.SequenceEqual(Convert.FromHexString(dialogClosed)) &&
            mark.CommandID==11 && Int(mark.Arguments[0],1)==strangerMet && states[31].Conditions.Single().TargetState==1 &&
            Int(talk.StateGroups[2147483647][2].EntryCommands[0].Arguments[0],1)==strangerButton &&
            Convert.ToInt32(Table("ActionButtonParam",archive).Rows.Single(x=>x.ID==strangerButton)["textId"].Value)==strangerName,"Stranger greeting and courtyard");
    }
    static void CheckGuardDialogue(ESD talk)
    {
        var m=talk.StateGroups[2147483644];
        for(int memory=0;memory<=lastStage;memory++)
        for(int ash=0;ash<=lastStage;ash++)
        {
            var flags=new HashSet<int>{Top(1)};
            for(int t=1;t<=memory;t++)flags.Add(Access(t+1,false));
            for(int t=1;t<=ash;t++)flags.Add(Access(t+1,true));
            for(int visit=0;visit<2;visit++)
            {
                if(visit==1 && memory+ash==0)flags.Clear();
                if(visit==1)flags.Add(darkPath);
                int state=8;
                for(int n=0;n<4 && state!=30 && state!=33 && state!=36;n++)
                    state=(int)m[state].Conditions.First(c=>c.Evaluator.Length==2 ||
                        flags.Contains(Int(c.Evaluator,2))).TargetState.Value;
                bool ready=memory+ash>=2;
                Check(state==(ready?(visit==1?36:33):30) && Int(m[state].EntryCommands.Single().Arguments[1],1)==
                    (ready && visit==1?inquisitionText:msg+(ready?79:78)),
                    "Balcony threshold");
                var close=m[state].Conditions.Single();
                Check(close.Evaluator.SequenceEqual(Convert.FromHexString(dialogClosed)) &&
                    close.TargetState==(ready?34:24),"Guard waits for dialogue close");
            }
        }
        var mark=m[34].EntryCommands.Single();
        Check(mark.CommandID==11 && Int(mark.Arguments[0],1)==balconyOpen && Int(mark.Arguments[1],1)==1 &&
            m[34].Conditions.Single().TargetState==24,"Guard farewell flag");
    }
    static void CheckHub()
    {
        var s = Built(hub);
        var a = MSBE.Read(target + mapPath(hub));
        CheckGrace(s, a);
        var entry = s.Events.Single(x => x.ID == enterHub).Instructions;
        var prompt = s.Events.Single(x => x.ID == launchArena).Instructions;
        var n = entry.Single(i => i.Bank == 2003 && i.ID == 23);
        Check(a.Regions.GetEntries().Any(r => r.EntityID == Int(n.ArgData) && r.GetType().Name == "SpawnPoint"), "No respawn");
        var es = BND4.Read(target + talkPath);
        var reg2 = SFUtil.DecryptERRegulation(target + "regulation.bin");
        CheckHall(s,a,reg2);
        CheckStranger(a,reg2,es);
        var rows = Table("NpcParam", reg2).Rows.ToDictionary(r => r.ID);
        var hidden = a.Parts.Enemies.Where(x => x.NPCParamID is >= 88100000 and < 88110000).ToList();
        Check(hidden.Count == 25, "Hidden Roundtable actors");
        foreach (var npc in hidden)
        {
            var row = rows[npc.NPCParamID];
            Check(npc.Position.Y > -50 && Convert.ToInt32(row["getSoul"].Value) == 0
                && Convert.ToInt32(row["itemLotId_enemy"].Value) == -1
                && Convert.ToInt32(row["itemLotId_map"].Value) == -1, "Hidden NPC payout");
        }
        var grace = ESD.Read(GraceFile(BND4.Read(target + graceTalk)).Bytes);
        var graceCommands = grace.StateGroups.Values.SelectMany(g => g.Values).SelectMany(s => s.EntryCommands).ToList();
        Check(!graceCommands.Any(EmptyGraceChoice), "Empty grace entry");
        foreach (int label in new[] { 15000540, 15000390, 15000371, 15000395, 15000530 })
            Check(graceCommands.Any(c => c.Arguments.Any(arg => arg.SequenceEqual(Number(label)))), "Missing grace action " + label);
        WriteLine("VERIFIED no empty grace action and no rune or item drops from hidden NPCs.");
        var buttons = Table("ActionButtonParam", reg2);
        foreach (int id in new[] { 6102, 6103 })
        {
            var row = buttons.Rows.Single(r => r.ID == id);
            Check((float)row["radius"].Value == 5.75f && (float)row["height"].Value == 2f
                && (float)row["baseHeightOffset"].Value == -0.5f && (int)row["allowAngle"].Value == 135,
                "Roundtable prompt dimensions");
        }
        var guard = a.Parts.Enemies.Single(x=>x.EntityID==balconyGuard);
        var talkGuard = ESD.Read(es.Files.Single(x=>x.Name.EndsWith("t"+guard.TalkID+".esd")).Bytes);
        var statesGuard = talkGuard.StateGroups[2147483644];
        CheckGuardDialogue(talkGuard);
        var warning = statesGuard[30];
        var showWarning = warning.EntryCommands.Single();
        Check(statesGuard[0].Conditions.Single().TargetState==8 && showWarning.CommandID==17 &&
            Int(showWarning.Arguments[1],1)==msg+78 && warning.Conditions.Single().TargetState==24 &&
            warning.Conditions.Single().Evaluator.SequenceEqual(Convert.FromHexString(dialogClosed)) &&
            Int(talkGuard.StateGroups[2147483647][2].EntryCommands[0].Arguments[0],1)==button+guardSlot &&
            (int)buttons.Rows.Single(r=>r.ID==button+guardSlot)["textId"].Value==msg+49,"Guard dialogue and prompt");
        var stock = Table("ShopLineupParam", reg2).Rows.Where(x => x.ID >= merchant && x.ID < merchant + vendorCount * shopRange).ToList();
        var traders = a.Parts.Enemies.Where(x => x.EntityID >= herald && x.EntityID <= herald + vendorCount).ToList();
        Check(traders.Select(x => x.CharaInitID).Distinct().Count() == 7 && traders.Select(x => x.TalkID).Distinct().Count() == 7, "Unique merchants");
        var center = a.Parts.Assets.Single(x => x.EntityID == graceAsset).Position;
        var arrival = a.Regions.GetEntries().Single(x => x.EntityID == tableSpawn).Position;
        var door = a.Parts.Assets.Single(x => x.EntityID == 11101548).Position;
        var axis = Vector3.Normalize((door-center) with { Y=0 });
        var side = Vector3.Cross(axis,Vector3.UnitY);
        for(int j=0;j<2;j++)
        {
            var offset=a.Parts.Enemies.Single(n=>n.EntityID==guide+j).Position-center;
            Check(Vector3.Dot(offset,axis) is >9 and <9.6f &&
                Math.Abs(Vector3.Dot(offset,side)-(j==0?-1.15f:1.15f))<.1f,"Guide clearance at the doorway");
        }
        foreach (var x in traders)
        {
            var delta = center - x.Position;
            Check(delta.Length() is >= 8f and <= 9.25f && MathF.Abs(delta.Y) < 0.1f, "Roundtable perimeter");
            Check(System.Numerics.Vector3.Distance(x.Position, arrival) >= 2f, "Blocked hub arrival");
        }
        foreach (var x in traders)
        foreach (var y in traders.Where(y => y.EntityID > x.EntityID))
            Check(System.Numerics.Vector3.Distance(x.Position, y.Position) >= 3, "Vendor spacing");
        var arc=stock.Single(x=>x.ID==arcShop);
        Check(Convert.ToInt32(arc["equipId"].Value)==190 && Convert.ToInt32(arc["eventFlag_forRelease"].Value)==arcOpen
            && Convert.ToInt32(arc["sellQuantity"].Value)==-1,"Rune Arc stock");
        stock.Remove(arc);
        Check(stock.Count == stockList.Length, "Shop count");
        for (int j = 0; j <= vendorCount; j++)
        {
            var npc = a.Parts.Enemies.Single(x => x.EntityID == herald + j);
            if (j == 0)
            {
                var states = ESD.Read(es.Files.Single(x => x.Name.EndsWith("t" + npc.TalkID + ".esd")).Bytes).StateGroups[2147483644];
                var gate = states[8].Conditions;
                Check(states[0].Conditions.Single().TargetState == 8 && gate.Count == 2
                    && gate[0].Evaluator.SequenceEqual((byte[])[0x4F, 0x82, .. BitConverter.GetBytes(heraldMet), 0x85, 0x41, 0x95, 0xA1])
                    && gate[0].TargetState == 1 && states[1].Conditions.Single().TargetState == 2, "Herald repeat visit");
                var page = states[gate[1].TargetState.Value];
                foreach (int i in Enumerable.Range(0, heraldLines.Length))
                {
                    var show = page.EntryCommands.Single();
                    var next = page.Conditions.Single();
                    Check(show.CommandBank == 1 && show.CommandID == 17 && Int(show.Arguments[0], 1) == 7
                        && Int(show.Arguments[1], 1) == heraldText + i
                        && next.Evaluator.SequenceEqual(Convert.FromHexString(dialogClosed)), "Herald greeting page " + i);
                    page = states[next.TargetState.Value];
                }
                var mark = page.EntryCommands.Single();
                Check(mark.CommandID == 11 && Int(mark.Arguments[0], 1) == heraldMet && mark.Arguments[1][0] == 0x41
                    && page.Conditions.Single().TargetState == 1, "Herald greeting completion");
                WriteLine("VERIFIED Roundtable perimeter, first greeting and return to arena selection.");
                for(int role=-1;role<2;role++)
                {
                    bool ash=role==1;
                    var actor=role<0 ? npc : a.Parts.Enemies.Single(x=>x.EntityID==guide+role);
                    var dialogue=ESD.Read(es.Files.Single(f=>f.Name.EndsWith("t"+actor.TalkID+".esd")).Bytes);
                    if(role>=0) CheckGuideGreeting(dialogue,ash);
                    var menu=dialogue.StateGroups[2147483644];
                    int count=role<0?1:stageCount-1;
                    Check(menu[2].EntryCommands.Count==count+1 && menu[4].Conditions.Count==count+1
                        && menu[4].Conditions.Last().TargetState==7 && menu[7].Conditions[0].TargetState==24,"Guide leave");
                    for(int index=0;index<count;index++)
                    {
                        int t=role<0?0:index+1;
                        var choice=menu[2].EntryCommands[index];
                        var args=choice.Arguments;
                        int offset=t==0?0:1;
                        if(t>0) Check(choice.CommandBank==5 && Int(args[0],2)==Access(t,ash),"Guide path gate");
                        Check(Int(args[offset],1)==index+1 && Int(args[offset+1],1)==msg+(ash&&t>0?80:30)+t,"Guide text");
                        var selected=menu[4].Conditions[index];
                        if(index>0) Check(selected.Evaluator.SequenceEqual(new byte[]{0xAF,B(0x41+index),0x95,0xA1}),"Guide selection");
                        var state=menu[selected.TargetState.Value];
                        Check(state.EntryCommands.Select(x=>Int(x.Arguments[0],1)).SequenceEqual(new[]{ashRequest,pickArena+t,yes})
                            && Int(state.EntryCommands[0].Arguments[1],1)==(ash&&t>0?1:0)
                            && state.Conditions.Single().TargetState==24,"Guide direction");
                    }
                }
                var field=ESD.Read(BND4.Read(target+fieldArchive).Files.Single(f=>f.Name.EndsWith("t"+fieldTalk+".esd")).Bytes).StateGroups[2147483644];
                var paths=field[8].Conditions;
                Check(paths.Count==2 && paths[0].Evaluator.SequenceEqual((byte[])[0x4F,0x82,..BitConverter.GetBytes(trial),0x85,0x41,0x95,0xA1])
                    && paths[1].Evaluator.SequenceEqual(new byte[]{0x41,0xA1}),"Herald dialogue branch");
                var darkSpeech=field[paths[0].TargetState.Value];
                Check(Int(darkSpeech.EntryCommands.Single().Arguments[1],1)==darkLine
                    && darkSpeech.Conditions.Single().TargetState==33
                    && darkSpeech.Conditions.Single().Evaluator.SequenceEqual(Convert.FromHexString(dialogClosed)),"Dark dialogue before fight");
                var step=field[paths[1].TargetState.Value];
                for(int i=0;i<victoryLines.Length;i++){
                    var line=step.EntryCommands.Single();
                    Check(line.CommandID==17 && Int(line.Arguments[1],1)==msg+74+i && step.Conditions.Single().Evaluator.SequenceEqual(Convert.FromHexString(dialogClosed)),"Court dialogue");
                    step=field[step.Conditions.Single().TargetState.Value];
                }
                Check(Int(step.EntryCommands.Single().Arguments[0],1)==leaveCourt && step.Conditions.Single().TargetState==24,"Court return");
            }
            if (j > 0)
            {
                var talk = ESD.Read(es.Files.Single(x => x.Name.EndsWith("t" + npc.TalkID + ".esd")).Bytes);
                if (j == 2)
                {
                    var m = talk.StateGroups[2147483644];
                    Check(Int(m[0].Conditions[0].Evaluator, 2) == Top(2) && m[0].Conditions.Last().TargetState == 9
                        && m[4].Conditions[0].TargetState == 9 && m[4].Conditions[1].TargetState == 5, "Keeper options");
                    Check(m[13].EntryCommands.Any(c => c.CommandID == 113)
                        && m[11].Conditions.Single().TargetState == 24 && m[12].Conditions.Last().TargetState == 24
                        && m[15].Conditions.First().TargetState == 16 && m[15].Conditions.Last().TargetState == 24
                        && m[16].EntryCommands.Single().CommandID == 52
                        && Int(m[16].EntryCommands.Single().Arguments[1], 1) == 8185, "Rebirth and cancellation");
                }
                var open = talk.StateGroups[2147483644][9].EntryCommands.Single();
                int left = Int(open.Arguments[0], 1), right = Int(open.Arguments[1], 1);
                Check(stock.Count(x => x.ID >= left && x.ID <= right) == stockList.Count(o => o.Vendor == j - 1) && left == merchant + shopRange * (j - 1) && right == left + shopRange - 1, "Wrong vendor inventory");
            }
        }
        for(int progress=0;progress<=stageCount;progress++)
        {
            var legacy=Enumerable.Range(unlocked,Math.Min(stageCount,progress+1)).ToHashSet();
            legacy.Add(gift);
            if(progress==stageCount)legacy.Add(won);
            Collect(s.Events.Single(e=>e.ID==enterHub),legacy);
            Check(legacy.Contains(forkSaved),"Fork migration missing");
            for(int t=2;t<=stageCount;t++)
                Check(legacy.Contains(Access(t,false))==(t<=progress) && !legacy.Contains(Access(t,true)),"Split legacy saves");
            legacy.Add(Top(2));
            legacy.Add(Access(2,true));
            Collect(s.Events.Single(e=>e.ID==enterHub),legacy);
            Check(legacy.Contains(Access(2,false))==(progress>=2),"Migration repeated after Ash clear");
        }
        foreach(bool ash in new[]{false,true})
        for(int other=1;other<stageCount;other++)
        for (int tier = 0; tier < stageCount; tier++)
        for (int w = 0; w <= 15; w++)
        // -2 cancels, -1 is an orphan confirmation without any NPC choice.
        for (int action = -2; action < stageCount; action++)
        {
            var flags = Enumerable.Range(unlocked, tier + 1).ToHashSet();
            flags.Add(forkSaved);
            for(int t=2;t<=tier;t++)flags.Add(Access(t,ash));
            if(tier>0)for(int t=2;t<=other;t++){flags.Add(Access(t,!ash));flags.Add(Top(t));}
            flags.Add(active + tier);
            flags.Add(pickArena + (tier + 1) % stageCount);
            flags.Add(death);
            for (int k = 0; k < w; k++)
                flags.Add(cleared + k);
            flags.Add(gift);
            Check(Collect(s.Events.Single(e=>e.ID==enterHub),flags).Count==0,"Repeat gift on route");
            Check(flags.Contains(death), "Result lost before payment");
            flags.Remove(death);
            flags.Add(hubReady);
            Check(flags.Contains(unlocked + tier) && !flags.Contains(death) && !flags.Any(x => x >= active && x < cleared + 15), "Death reset");
            int destination = 0;
            if (action != -2) flags.Add(yes);
            if (action >= 0) flags.Add(pickArena + action);
            if(ash && action>0) flags.Add(ashRequest);
            for (int k = 0; k < prompt.Count; k++)
            {
                var i = prompt[k];
                var arg = i.ArgData;
                if (i.Bank == 1000 && i.ID == 4)
                    break;
                if (i.Bank == 1003 && i.ID == 1 && flags.Contains(Int(arg, 4)) == (arg[1] == 1))
                    k += arg[0];
                if (i.Bank == 1003 && i.ID == 101 && flags.Contains(Int(arg, 4)) == (arg[1] == 1))
                    k = prompt.FindIndex(x => x.Bank == 1014 && x.ID == arg[0]);
                if (i.Bank == 3 && i.ID == 0 && !flags.Contains(Int(arg, 4)))
                    break;
                if (i.Bank == 2003 && i.ID == 22)
                    flags.RemoveWhere(x => x >= Int(arg) && x <= Int(arg, 4));
                if (i.Bank == 2003 && i.ID == 66)
                {
                    if (arg[8] == 1) flags.Add(Int(arg, 4));
                    else flags.Remove(Int(arg, 4));
                }
                if (i.Bank == 2003 && i.ID == 14)
                    destination = Int(arg, 4);
            }
            int selected = action;
            bool launch = selected >= 0 && selected <= tier;
            Check(flags.Contains(attempt) == launch && flags.Contains(singleArena) == launch, $"Mode choice={action} tier={tier} other={other} ash={ash}");
            Check(!flags.Any(x => x >= pickArena && x < singleArena) && !flags.Contains(yes), "Stale choice");
            Check(Enumerable.Range(unlocked, tier + 1).All(flags.Contains), "Lost progression");
            if (launch)
                Check(flags.Contains(seedEligible)==!flags.Contains(Access(selected+1,ash)) &&
                    flags.Contains(emptyCourt)==flags.Contains(Top(1)), "Arena replay state");
            if (launch)
                Check(flags.Contains(firstTier + selected) && flags.Contains(active + selected), "New run flags");
            Check(destination == (launch ? (ash && selected>0 ? ashPath[selected] : stages[selected]).Base + ArenaOffset.PlayerEntry : 0), "Dialog exit");
        }
        foreach (int flag in new[] { gear, smith, spiritsOpen })
        {
            Check(Built(stages[0].Map).Events.Single(x => x.ID == stages[0].Base + ArenaOffset.Battle).Instructions.Any(i => i.Bank == 2003 && i.ID == 66 && Int(i.ArgData, 4) == flag), "Unlock");
            Check(entry.Any(i => i.Bank == 1003 && i.ID == 101 && Int(i.ArgData, 4) == flag), "Gate");
        }
        CheckMarket(stock);
        WriteLine("VERIFIED 17920 hub paths, death reset, 12 NPCs, 6 shop ranges and spawn point.");
    }

    static void CheckMarket(List<PARAM.Row> stock)
    {
        Check(stockList.Select(o => (o.Type, o.Id)).Distinct().Count() == stockList.Length, "Duplicate item");
        for (int v = 0; v < vendorCount; v++)
            Check(stockList.Any(o => o.Vendor == v && o.Release == VendorFlag(v + 1)), "Empty shop on unlock");
        var rare = rareWeapons.Concat(bonusWeapons).SelectMany(a => a).ToHashSet();
        Check(rare.Count == stageCount*6 && rare.SetEquals(stockList.Where(o => o.BossWeapon).Select(o => o.Id)), "Boss inventory");
        Check(stockList.Select(o => o.Release).Distinct().Count() == stageCount*3+1, "Stock gates");
        var arms = stockList.Where(o => o.Type == 0 && (o.Id < 24000000 || o.Id >= 33000000 && o.Id < 50000000)).ToList();
        Check(arms.Any(o => o.Id == 11010000 && o.Vendor == 0 && o.Rank == 1), "Weapon pool and club unlock");
        Check(stockList.All(o => o.Tier > 0 || o.Wave >= catalog.Vendors[o.Vendor].UnlockWave), "Vendor not yet unlocked");
        for (int t = 0; t < stageCount; t++)
        {
            Check(stockList.Count(o => o.Tier == t && o.BossWeapon) == 6, "Arena boss inventory");
            for (int w = 5; w <= 15; w += 5)
            {
                var item = stockList.Single(o => o.Type == 0 && o.Id == Rare(t, w));
                int gate = w == 15 ? (t == lastStage ? won : Top(t + 1)) : StockFlag(t, w / 5);
                Check(item.BossWeapon && item.Vendor == 2 && item.Tier == t && item.Wave == w
                    && item.Release == gate, "Boss shop unlock");
                var second = stockList.Single(o => o.Type == 0 && o.Id == Bonus(t,w));
                Check(second.BossWeapon && second.Vendor == 2 && second.Release == gate && second.Wave == w
                    && second.Price > 0, "Bonus shop unlock");
                Check(item.Price > 0, "Boss price");
            }
            var ins = Built(stages[t].Map).Events.Single(e => e.ID == stages[t].Base + ArenaOffset.Battle).Instructions;
            int wave = 0;
            var gates = new List<int>();
            foreach (var i in ins.Where(i => i.Bank == 2003 && i.ID == 66 && i.ArgData[8] == 1))
            {
                int id = Int(i.ArgData, 4);
                if (id >= lastWave && id < lastWave + 15) wave = id - lastWave + 1;
                if (id == (t == lastStage ? won : Top(t + 1))) Check(wave == 15, "Early final boss sale");
                if (id == StockFlag(t, 1) || id == StockFlag(t, 2) || t == 0 && id == gear)
                {
                    Check(id == StockFlag(t, wave / 5), "Wrong stock phase");
                    gates.Add(wave);
                }
            }
            Check(gates.SequenceEqual(t == 0 ? new[] { 1, 5, 10 } : new[] { 5, 10 }), "Stock timing");
        }
        var slots = new int[vendorCount];
        foreach (var o in stockList)
        {
            int id = merchant + shopRange * o.Vendor + slots[o.Vendor]++;
            var row = stock.Single(r => r.ID == id);
            int V(string k) => Convert.ToInt32(row[k].Value);
            Check(o.Price > 0 && V("equipId") == o.Id && V("equipType") == o.Type && V("value") == o.Price
                && V("sellQuantity") == -1 && V("setNum") == 1 && V("costType") == 0
                && V("eventFlag_forRelease") == o.Release && V("eventFlag_forStock") == 0, "Stock row " + id);
        }
        WriteLine($"VERIFIED {stockList.Length} offers, {stageCount*3+1} permanent unlocks and {rare.Count} boss weapons with both purchase and drop paths.");
    }
}
