using SoulsFormats;
using static System.Console;
partial class Program
{
    static void CheckBalcony(EMEVD script,MSBE map)
    {
        var hall=map.Regions.Others.Single(x=>x.EntityID==lowerHall);
        var box=(MSB.Shape.Box)hall.Shape;
        bool Inside(System.Numerics.Vector3 p)
        {
            var d=p-hall.Position;
            return Math.Abs(d.X)<=box.Width/2 && Math.Abs(d.Z)<=box.Depth/2 && d.Y>=0 && d.Y<=box.Height;
        }
        var pickup=map.Parts.Assets.Single(a=>a.Name=="AEG099_600_9000");
        Check(!map.Events.Treasures.Any(t=>t.ItemLotID==11100000 || t.TreasurePartName==pickup.Name),"Free Cipher Pata");
        var spawn=map.Regions.GetEntries().Single(x=>x.EntityID==tableSpawn);
        var balcony=map.Regions.Others.Single(x=>x.EntityID==portal);
        Check(Inside(pickup.Position) && Inside(new(balcony.Position.X,-32.61f,balcony.Position.Z))
            && map.Parts.Assets.Where(x=>x.EntityID is 11101670 or 11101671 or 11101620).All(x=>Inside(x.Position)),
            "Lower hall and side room coverage");
        Check(!Inside(spawn.Position) && !Inside(balcony.Position) &&
            map.Parts.Enemies.Where(x=>x.EntityID==graceActor || x.EntityID>=herald && x.EntityID<=herald+vendorCount)
                .All(x=>!Inside(x.Position)), "Upper floor blocked");
        var rescue=script.Events.Single(x=>x.ID==returnFromHall);
        var code=rescue.Instructions;
        Check(script.Events.Single(e=>e.ID==0).Instructions.Count(i=>i.Bank==2000 && i.ID==0 && Int(i.ArgData,4)==returnFromHall)==1 &&
            rescue.RestBehavior==EMEVD.Event.RestBehaviorType.Restart &&
            code.Select(i=>(i.Bank,i.ID)).SequenceEqual(new[]{(2000,2),(3,2),(2004,74),(1001,0),(1000,4)}) &&
            code[0].ArgData[0]==0 && code[1].ArgData[1]==1 && Int(code[1].ArgData,4)==10000 && Int(code[1].ArgData,8)==lowerHall &&
            code[2].ArgData.Length==24 && Int(code[2].ArgData)==10000 && Int(code[2].ArgData,8)==tableSpawn &&
            Int(code[2].ArgData,16)==herald && code[4].ArgData[0]==1,"Local repeatable balcony return");
        WriteLine("VERIFIED lower hall recovery, upper floor, local warp and removed pickup.");
    }
    static void CheckAfterRest(EMEVD script, MSBE map)
    {
        CheckBalcony(script,map);
        EMEVD.Event EventAt(long id) => script.Events.Single(e=>e.ID==id);
        foreach(int id in new[]{11102490,11102491,11102492,11102493})
        {
            Check(EventAt(id).RestBehavior==EMEVD.Event.RestBehaviorType.Restart, "Rest handler "+id);
            Check(EventAt(0).Instructions.Count(i=>i.Bank==2000 && i.ID==0 && Int(i.ArgData,4)==id)==1, "Hub initialization "+id);
        }
        var entry=EventAt(11102490);
        var route=EventAt(11102491).Instructions;
        var hidden=map.Parts.Enemies.Where(n=>n.NPCParamID is >=88100000 and <88110000).Select(n=>(int)n.EntityID).ToArray();
        Check(hidden.Length==25 && route.Any(i=>i.Bank==3 && i.ID==0 && Int(i.ArgData,4)==hubReady),"Rest route");
        Check(EventAt(11102492).Instructions.Any(i=>i.Bank==2003 && i.ID==66 && Int(i.ArgData,4)==yes && i.ArgData[8]==1),"Balcony confirmation");
        for(int mask=0;mask<8;mask++)
        {
            var flags=new HashSet<int>{gift,joined,unlocked};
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
                Check(enabled[herald] && !disabled[herald] && enabled[graceActor],"Herald or table after rest");
                for(int n=1;n<=vendorCount;n++)
                    Check(enabled[herald+n]==flags.Contains(VendorFlag(n)) && disabled[herald+n]!=enabled[herald+n],"Vendor after rest");
                if(!flags.Contains(smith))Check(!enabled[11100715] && disabled[11100715],"Smith after rest");
                Check(Collect(entry,flags).Count==0 && !flags.Contains(yes) && !flags.Contains(pickArena+2),"Stale choice or repeat gift");
                Check(Collect(EventAt(11102493),flags).Count==0 && flags.Contains(hubReady),"Rest payout or travel lock");
            }
        }
        WriteLine("VERIFIED 24 Roundtable rest cycles: NPC visibility, no duplicate awards and travel readiness.");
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
        var init = script.Events.Single(e => e.ID == 11102490).Instructions.TakeWhile(i => i.Bank != 1001).ToList();
        foreach (int flag in new[] { graceId, graceWarp, 4680, 4699 })
            Check(init.Any(i => i.Bank == 2003 && i.ID == 66 && Int(i.ArgData, 4) == flag && i.ArgData[8] == 1), "Grace flag " + flag);
        Check(init.Any(i => i.Bank == 2004 && i.ID == 5 && Int(i.ArgData) == graceActor && i.ArgData[4] == 1), "Grace disabled");
        WriteLine("VERIFIED Roundtable grace, synchronized table prompt and level-up gates.");
    }
    static void CheckHub()
    {
        var s = Built(hub);
        var a = MSBE.Read(target + mapPath(hub));
        CheckGrace(s, a);
        var entry = s.Events.Single(x => x.ID == 11102490).Instructions;
        var prompt = s.Events.Single(x => x.ID == 11102491).Instructions;
        var n = entry.Single(i => i.Bank == 2003 && i.ID == 23);
        Check(a.Regions.GetEntries().Any(r => r.EntityID == Int(n.ArgData) && r.GetType().Name == "SpawnPoint"), "No respawn");
        var es = BND4.Read(target + talkPath);
        var reg2 = SFUtil.DecryptERRegulation(target + "regulation.bin");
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
        var stock = Table("ShopLineupParam", reg2).Rows.Where(x => x.ID >= merchant && x.ID < merchant + vendorCount * shopRange).ToList();
        var traders = a.Parts.Enemies.Where(x => x.EntityID >= herald && x.EntityID <= herald + vendorCount).ToList();
        Check(traders.Select(x => x.CharaInitID).Distinct().Count() == 7 && traders.Select(x => x.TalkID).Distinct().Count() == 7, "Unique merchants");
        var center = a.Parts.Assets.Single(x => x.EntityID == graceAsset).Position;
        var arrival = a.Regions.GetEntries().Single(x => x.EntityID == tableSpawn).Position;
        foreach (var x in traders)
        {
            var delta = center - x.Position;
            Check(delta.Length() is >= 8f and <= 9.25f && MathF.Abs(delta.Y) < 0.1f, "Roundtable perimeter");
            Check(System.Numerics.Vector3.Distance(x.Position, arrival) >= 2f, "Blocked hub arrival");
            float angle = x.Rotation.Y * MathF.PI / 180;
            Check((MathF.Sin(angle) * delta.X + MathF.Cos(angle) * delta.Z) / delta.Length() > .99f, "NPC facing away from table");
        }
        foreach (var x in traders)
        foreach (var y in traders.Where(y => y.EntityID > x.EntityID))
            Check(System.Numerics.Vector3.Distance(x.Position, y.Position) >= 3, "Vendor spacing");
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
                Check(states[2].EntryCommands.Count == stageCount + 2 && states[4].Conditions.Count == stageCount + 2 && states[4].Conditions[0].TargetState == 9 && states[9].EntryCommands[0].CommandID == 11 && Int(states[9].EntryCommands[0].Arguments[0], 1) == yes, "Herald choice");
                Check(!states[2].EntryCommands.Any(c => c.Arguments.Any(a => a.SequenceEqual(Number(15000540))))
                    && !states[4].Conditions.Any(c => c.TargetState == 17), "Unexpected Herald level up");
                Check(states[4].Conditions.Last().TargetState == 7 && states[7].Conditions[0].TargetState == 24, "Leave");
                for (int t = 0; t < stageCount; t++)
                {
                    var option = states[2].EntryCommands[t + 1];
                    var args = option.Arguments;
                    Check(option.CommandBank == 5 && option.CommandID == 19 && Int(args[0], 2) == Top(t)
                        && Int(args[1], 1) == t + 2 && Int(args[2], 1) == msg + 30 + t, "Arena menu gate");
                    var choice = states[4].Conditions[t + 1];
                    Check(choice.Evaluator.SequenceEqual(new byte[] { 0xAF, B(0x42 + t), 0x95, 0xA1 }), "Arena menu result");
                    var actionState = states[choice.TargetState.Value];
                    var commands = actionState.EntryCommands;
                    Check(commands.Count == 2 && commands.All(c => c.CommandID == 11 && c.Arguments[1][0] == 0x41)
                        && Int(commands[0].Arguments[0], 1) == pickArena + t && Int(commands[1].Arguments[0], 1) == yes
                        && actionState.Conditions.Single().TargetState == 24, "Arena menu selection");
                }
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
        for (int tier = 0; tier < stageCount; tier++)
        for (int w = 0; w <= 15; w++)
        // -2 cancels, -1 starts the campaign, 0..7 request an arena (including locked ones).
        for (int action = -2; action < stageCount; action++)
        {
            var flags = Enumerable.Range(unlocked, tier + 1).ToHashSet();
            flags.Add(active + tier);
            flags.Add(pickArena + (tier + 1) % stageCount);
            flags.Add(death);
            for (int k = 0; k < w; k++)
                flags.Add(cleared + k);
            foreach (var i in entry.TakeWhile(x => x.Bank != 1001))
            {
                if (i.Bank == 2003 && i.ID == 22)
                    flags.RemoveWhere(x => x >= Int(i.ArgData) && x <= Int(i.ArgData, 4));
                if (i.Bank == 2003 && i.ID == 66)
                {
                    if (i.ArgData[8] == 1)
                        flags.Add(Int(i.ArgData, 4));
                    else
                        flags.Remove(Int(i.ArgData, 4));
                }
            }
            Check(flags.Contains(death), "Result lost before payment");
            flags.Remove(death);
            flags.Add(hubReady);
            Check(flags.Contains(unlocked + tier) && !flags.Contains(death) && !flags.Any(x => x >= active && x < cleared + 15), "Death reset");
            int destination = 0;
            if (action != -2) flags.Add(yes);
            if (action >= 0) flags.Add(pickArena + action);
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
            int selected = action == -1 ? tier : action;
            bool launch = selected >= 0 && selected <= tier;
            Check(flags.Contains(attempt) == launch && flags.Contains(singleArena) == (launch && action >= 0), "Mode");
            Check(!flags.Any(x => x >= pickArena && x < singleArena) && !flags.Contains(yes), "Stale choice");
            Check(Enumerable.Range(unlocked, tier + 1).All(flags.Contains), "Lost progression");
            if (launch)
                Check(flags.Contains(firstTier + selected) && flags.Contains(active + selected), "New run flags");
            Check(destination == (launch ? stages[selected].Base + 997 : 0), "Dialog exit");
        }
        Check(a.Regions.Others.Any(x => x.EntityID == portal), "Balcony");
        foreach (int flag in new[] { gear, smith, spiritsOpen })
        {
            Check(Built(stages[0].Map).Events.Single(x => x.ID == stages[0].Base + 2420).Instructions.Any(i => i.Bank == 2003 && i.ID == 66 && Int(i.ArgData, 4) == flag), "Unlock");
            Check(entry.Any(i => i.Bank == 1003 && i.ID == 101 && Int(i.ArgData, 4) == flag), "Gate");
        }
        CheckMarket(stock);
        WriteLine("VERIFIED 1280 hub paths, death reset, 7 NPCs, 6 shop ranges and spawn point.");
    }

    static void CheckMarket(List<PARAM.Row> stock)
    {
        Check(stockList.Select(o => (o.Type, o.Id)).Distinct().Count() == 427, "Duplicate item");
        for (int v = 0; v < vendorCount; v++)
            Check(stockList.Any(o => o.Vendor == v && o.Release == VendorFlag(v + 1)), "Empty shop on unlock");
        var rare = rareWeapons.Concat(bonusWeapons).SelectMany(a => a).ToHashSet();
        Check(rare.Count == 48 && rare.SetEquals(stockList.Where(o => o.BossWeapon).Select(o => o.Id)), "Boss inventory");
        Check(stockList.Select(o => o.Release).Distinct().Count() == 25, "Stock gates");
        var arms = stockList.Where(o => o.Type == 0 && (o.Id < 24000000 || o.Id >= 33000000 && o.Id < 50000000)).ToList();
        Check(arms.Count == 305 && arms.Any(o => o.Id == 11010000 && o.Vendor == 0 && o.Rank == 1), "Weapon pool and club unlock");
        Check(stockList.All(o => o.Tier > 0 || o.Wave >= new[] { 1, 10, 5, 1, 10, 1 }[o.Vendor]), "Vendor not yet unlocked");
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
                    && second.Price == item.Price + 9 * income[t], "Bonus shop unlock");
                Check(item.Price == income[t] * (w switch { 5 => 36, 10 => 45, _ => 54 }), "Boss price");
            }
            var ins = Built(stages[t].Map).Events.Single(e => e.ID == stages[t].Base + 2420).Instructions;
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
        WriteLine("VERIFIED 427 offers, 25 permanent unlocks and 48 boss weapons with both purchase and drop paths.");
    }
}
