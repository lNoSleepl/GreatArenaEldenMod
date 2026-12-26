using SoulsFormats;
using static System.Console;
partial class Program
{
    static void CheckPartyLoss(EMEVD.Event check)
    {
        // Simulate the hub handoff, including a dead host rescued by surviving allies.
        var code=check.Instructions;
        for(int initial=0;initial<=3;initial++)
        for(int current=0;current<=3;current++)
        for(int mask=0;mask<256;mask++)
        {
            bool guest=(mask&1)!=0;
            var flags=new HashSet<int>();
            int[] keys={attempt,participant,lastStand,finalClear,retreat,wiped,duel};
            for(int n=0;n<keys.Length;n++) if((mask&(2<<n))!=0)flags.Add(keys[n]);
            for(int n=1;n<=initial;n++)flags.Add(initialGuests+n);
            bool expected=!flags.Contains(duel) && flags.Contains(participant) && flags.Contains(lastStand) &&
                !flags.Contains(finalClear) && !flags.Contains(retreat) &&
                (flags.Contains(wiped) || (!guest && current>=initial && flags.Contains(attempt)));
            int LabelIndex(int id)=>code.FindIndex(i=>i.Bank==1014 && i.ID==id);
            for(int j=0;j<code.Count;j++)
            {
                var i=code[j]; var a=i.ArgData;
                if(i.Bank==1000 && i.ID==4)break;
                if(i.Bank==1000 && i.ID==103) j=LabelIndex(a[0]);
                if(i.Bank==1003 && i.ID==1 && flags.Contains(Int(a,4))==(a[1]==1))j+=a[0];
                if(i.Bank==1003 && i.ID==9 && current<a[2])j+=a[0];
                if(i.Bank==1003 && i.ID==105 && guest) j=LabelIndex(a[0]);
                if(i.Bank==1003 && i.ID==101 && flags.Contains(Int(a,4))==(a[1]==1))j=LabelIndex(a[0]);
                if(i.Bank==1003 && i.ID==2 && flags.Contains(Int(a,4))==(a[1]==1))break;
                if(i.Bank==3 && i.ID==0 && flags.Contains(Int(a,4))!=(a[1]==1))break;
                if(i.Bank==2003 && i.ID is 66 or 69 && a[8]==1)flags.Add(Int(a,4));
            }
            Check(flags.Contains(retired)==expected,"Unexpected party retirement "+mask);
            if(expected)
                for(int n=0;n<DeathCode.Stamp.Length*8;n++)
                    Check(flags.Contains(DeathCode.First+n)==((DeathCode.Stamp[n/8]&(1<<(n%8)))!=0),"Slot marker");
        }
        WriteLine("VERIFIED 4096 party handoff paths including prologue, disconnects and slot markers.");
    }
    static void VerifyHardcore()
    {
        int scenarios=0;
        foreach(bool online in new[]{false,true})
        {
            string root=HardRoot(online);
            TitleMenus(online,true);
            var h=EMEVD.Read(root+evPath(hub));
            CheckAfterRest(h,MSBE.Read(root+mapPath(hub)));
            if(online) {
                CheckPartyLoss(h.Events.Single(x=>x.ID==hardWatch));
                CheckGuestWaves(h,true);
                CheckPersonalRewards(h,true);
                CheckPriest(root,true);
            }
            var settlement=h.Events.Single(x=>x.ID==settleRun);
            var archive=SFUtil.DecryptERRegulation(root+"regulation.bin");
            if(online) CheckPurification(h,archive);
            CheckRuneTrials(root,archive,online,true);
            CheckControls(archive);
            CheckDeathFade(archive,true);
            CheckLevelCost(archive);
            CheckFireGoods(archive);
            CheckFireEvent(h);
            if(online) { CheckShadowItems(archive); CheckShadowOwner(h,shadowHoldEvent); }
            VerifyStory(root,archive);
            var lots=Table("ItemLotParam_map",archive).Rows.ToDictionary(x=>x.ID);
            var story=online?h.Events.Single(e=>e.ID==personalSettlement):settlement;
            CheckPhysick(story,lots);
            var goods=Table("EquipParamGoods",archive);
            int V(PARAM.Row r,string field)=>Convert.ToInt32(r[field].Value);
            var armor=Table("EquipParamProtector",archive);
            CheckRelics(archive,lots,story,online);
            var original=armor.Rows.Single(x=>x.ID==pumpkinBase);
            var helm=armor.Rows.Single(x=>x.ID==pumpkinHelm);
            var life=Table("SpEffectParam",archive).Rows.Single(x=>x.ID==pumpkinLife);
            Check(V(helm,"residentSpEffectId")==V(original,"residentSpEffectId") && V(original,"residentSpEffectId2")==-1
                && V(helm,"residentSpEffectId2")==pumpkinLife && Convert.ToSingle(life["maxHpRate"].Value)==1f+pumpkin.HpPercent/100f
                && Convert.ToSingle(life["effectEndurance"].Value)==-1f,"Pumpkin Helm HP");
            Check(V(lots[pumpkinLot],"lotItemId01")==pumpkinHelm && V(lots[pumpkinLot],"lotItemCategory01")==3
                && V(lots[pumpkinLot],"lotItemNum01")==1 && V(lots[pumpkinLot],"lotItemBasePoint01")==1000
                && lots.Values.Single(x=>V(x,"getItemFlagId")==pumpkinClaim).ID==pumpkinLot,"Pumpkin lot");
            Check(story.Instructions.Count(i=>i.Bank==2003 && i.ID==4 && Int(i.ArgData)==pumpkinLot)==1,"Trophy recipients");
            var shop=Table("ShopLineupParam",archive).Rows.Single(x=>x.ID==shardShop);
            Check(V(shop,"equipId")==shard && V(shop,"value")==Content.Hard.ShardPrice && V(shop,"eventFlag_forRelease")==gear,"HC shop");
            foreach(bool paid in new[]{false,true})
            {
                var g=goods.Rows.Single(x=>x.ID==(paid?shard:memoryOfGrace));
                Check(V(g,"refId_default")== (paid?shardEffect:memoryEffect) && V(g,"isConsume")==0 && V(g,"enable_multi")==1,"HC item");
            }
            var memory=goods.Rows.Single(g=>g.ID==memoryOfGrace);
            Check(V(memory,"yesNoDialogMessageId")==-1 && V(memory,"opmeMenuType")==0 &&
                V(memory,"isOnlyOne")==1 && V(memory,"maxNum")==1,"Native memory action");
            Check(V(goods.Rows.Single(g=>g.ID==legacySign),"refId_default")==-1 &&
                V(lots[memoryExitLot],"lotItemId01")==memoryOfGrace,"Legacy item disabled");
            Check(h.Events.Single(e=>e.ID==lossWatch).Instructions.Single(i=>i.Bank==2003 && i.ID==24)
                .ArgData.Skip(4).Take(4).SequenceEqual(BitConverter.GetBytes(legacySign)),"Old item migration");
            foreach(string lang in new[]{"engus","rusru"})
            foreach(string suffix in new[]{"","_dlc01","_dlc02"})
            {
                var bundle=BND4.Read(root+"msg/"+lang+"/item"+suffix+".msgbnd.dcx");
                var cache=new Dictionary<int,FMG>();
                string Text(int file,int key)
                {
                    if(!cache.TryGetValue(file,out var fmg))
                        cache[file]=fmg=FMG.Read(bundle.Files.Single(f=>f.ID==file).Bytes);
                    return fmg.Entries.Single(e=>e.ID==key).Text;
                }
                RelicText(lang=="rusru",(file,key,value)=>Check(Text(file,key)==value,"Relic text "+key));
                Check(Text(12,pumpkinHelm)==(lang=="rusru"?pumpkin.Name.Ru:pumpkin.Name.En)
                    && Text(22,pumpkinHelm).Contains(pumpkin.HpPercent+"%") && Text(26,pumpkinHelm).Contains(pumpkin.HpPercent+"%"),"Trophy text");
                Check(Text(10,memoryOfGrace)==(lang=="rusru"?"Воспоминание о благодати":"Memory of Grace")
                    && Text(10,shard)==(lang=="rusru"?"Осколок святости":"Shard of Sanctity"),"Retreat names");
                foreach(int file in new[]{20,24})
                    Check(Text(file,memoryOfGrace).Contains($"{Content.Keep(false)}%") && Text(file,shard).Contains($"{Content.Keep(true)}%"),"Retreat descriptions");
            }
            WriteLine("VERIFIED Memory of Grace, legacy removal, Shard of Sanctity and localized descriptions.");
            Check(h.Events.Single(x=>x.ID==launchArena).Instructions.Any(i=>i.Bank==2003 && i.ID is 66 or 69 && Int(i.ArgData,4)==singleArena && i.ArgData[8]==1),"Hardcore route");
            foreach(var (t,d) in Battles())
            {
                var arena=EMEVD.Read(root+evPath(d.Map));
                CheckFireEvent(arena,d);
                if(online){
                    var arenaMap=MSBE.Read(root+mapPath(d.Map));
                    CheckArrival(arena,arenaMap,t,d,true);
                    if(t>0) CheckBearer(arena,arenaMap,d);
                }
                CheckRelicEvents(arena,d.Base);
                if(online) {CheckShadowOwner(arena,d.Base+2492);CheckStoryRun(arena,d);}
                var fight=arena.Events.Single(e=>e.ID==d.Base + ArenaOffset.Battle);
                if (!online && d.Id == "limgrave_colosseum")
                {
                    var opening = arena.Events.Single(e=>e.ID==d.Base + ArenaOffset.Position + 1);
                    var roster = Enumerable.Range(0,3).SelectMany(p=>Selected(d,1,p)).Distinct().ToArray();
                    var enabled = opening.Instructions.Where(i=>i.Bank==2004 && i.ID==5 && i.ArgData[4]==1);
                    Check(enabled.Select(i=>Int(i.ArgData)).SequenceEqual(roster), "HC Colosseum solo spawn");
                    var code = fight.Instructions;
                    int done = code.FindIndex(i=>i.Bank==2003 && i.ID==66 && Int(i.ArgData,4)==cleared && i.ArgData[8]==1);
                    int next = code.FindIndex(i=>i.Bank==2003 && i.ID==66 && Int(i.ArgData,4)==spawnSignal+1 && i.ArgData[8]==1);
                    Check(done>0 && next>done, "HC Colosseum wave two signal");
                    var deaths = code.Take(done).Where(i=>i.Bank==4 && i.ID==0 && Int(i.ArgData,4)!=10000);
                    Check(deaths.Select(i=>Int(i.ArgData,4)).SequenceEqual(roster), "HC Colosseum solo kill gate");
                }
                Check(fight.Instructions.Where(i=>i.Bank==2003 && i.ID==14).Select(i=>Int(i.ArgData,4)).SequenceEqual(new[]{homePlayer}),"Hardcore inter-arena warp");
                var deathEvent=arena.Events.Single(e=>e.ID==d.Base + ArenaOffset.Watch);
                Check(deathEvent.Instructions.Any(i=>i.Bank==2003 && i.ID is 66 or 69 && Int(i.ArgData,4)==(online?lastStand:retired)),"HC defeat watcher");
                Check(!online || !deathEvent.Instructions.Any(i=>i.Bank==2003 && i.ID is 66 or 69 && Int(i.ArgData,4)==retired),"Individual party death");
                foreach(var e in arena.Events.Where(e=>e.ID>=d.Base + ArenaOffset.Watch && e.ID<=d.Base + ArenaOffset.Return).Append(settlement).Append(h.Events.Single(x=>x.ID==hardWatch)))
                foreach(var i in e.Instructions)
                    Check(coopLengths.Value.TryGetValue((i.Bank,i.ID),out var sizes) && sizes.Contains(i.ArgData.Length),$"HC layout {i.Bank}[{i.ID}]");
                foreach(bool paid in new[]{false,true})
                {
                    var escape=arena.Events.Single(e=>e.ID==d.Base+(paid?2423:2422));
                    Check(escape.Instructions.Count(i=>i.Bank==2003 && i.ID==24)==(paid?1:0) &&
                        (!online || escape.Instructions.Any(i=>i.Bank==1003 && i.ID==6)),"Host consumption");
                    for(int w=0;w<=15;w++)
                    {
                        var flags=new HashSet<int>{attempt,firstTier+t,60000,singleArena};
                        if(d.AshTier>0)flags.Add(ashRun);
                        if(w>0){flags.Add(lastTier+t);flags.Add(lastWave+w-1);}
                        if(w==15){flags.Add(finalClear);flags.Add(lastStand);}
                        else {flags.Add(retreat);if(paid) flags.Add(insured);}
                        if(online && w<15)
                        {
                            var run=new HashSet<int>(flags){active+t,partyReady};
                            run.Remove(retreat);
                            run.Remove(insured);
                            var expectedExit=w==0?Array.Empty<int>():new[]{ExitLot(t,w,paid)};
                            foreach(int blocked in new[]{arrivalCancelled,wiped,retired,death,lastStand})
                                Check(Collect(escape,new HashSet<int>(run){blocked}).Count==0,"Invalid retreat");
                            Check(Collect(escape,run).SequenceEqual(expectedExit) && run.Contains(retreat) &&
                                run.Contains(exitAwarded) && run.Contains(insured)==paid,"Award before party warp");
                            Check(Collect(escape,run).Count==0 && Collect(settlement,run).Count==0 &&
                                !run.Contains(exitAwarded) && !run.Contains(retreat),"Repeated exit payment");
                            var warp=arena.Events.Single(e=>e.ID==d.Base + ArenaOffset.Return).Instructions;
                            Check(warp.Any(i=>i.Bank==2003 && i.ID==22 && Int(i.ArgData)==personalTicket &&
                                Int(i.ArgData,4)==personalTicket+3),"No story settlement on retreat");
                            Check(warp[0].Bank==2000 && warp[0].ID==2 && warp[0].ArgData[0]==0 &&
                                warp.Any(i=>i.Bank==3 && i.ID==0 && Int(i.ArgData,4)==exitAwarded) &&
                                warp.Any(i=>i.Bank==2003 && i.ID==14 && Int(i.ArgData,4)==homePlayer),"Local party return");
                        }
                        foreach(int fatal in new[]{wiped,retired,death})
                            Check(Collect(settlement,new HashSet<int>(flags){fatal}).Count==0,"Loss reward");
                        var expected=w==15?(online?new[]{PartialLot(t,w)}:new[]{PartialLot(t,w),TrophyLot(t,d.AshTier>0)}):w==0?Array.Empty<int>():new[]{ExitLot(t,w,paid)};
                        if(w==15 && !online)
                            Check(Collect(settlement,new HashSet<int>(flags){seedEligible}).SequenceEqual(expected.Prepend(FirstRuneLot(t)).Prepend(extra)),"First clear seed and runes");
                        Check(Collect(settlement,flags).SequenceEqual(expected) && Collect(settlement,flags).Count==0 && !flags.Contains(retreat),"Exit payout");
                        if(w>0 && w<15)
                        {
                            int key=ExitLot(t,w,paid);
                            var bundle=lots.Values.Where(r=>r.ID>=key && r.ID<key+10).ToList();
                            int Weight(int id)=>bundle.Where(r=>V(r,"lotItemId01")==id).Sum(r=>V(r,"lotItemNum01")*V(r,"lotItemBasePoint01"));
                            int rate=Content.Keep(paid);
                            Check(Weight(runes[t])==Amount(w)*rate*10 && Weight(loot.Tiers[t].Stone)==w/5*rate*10,"Exit materials");
                            for(int b=5;b<=w;b+=5)
                                Check(Weight(Rare(t,b))*50==Chance(b)*rate && Weight(Bonus(t,b))*50==bonusOdds*rate,"Exit drop odds");
                            Check(bundle.All(r=>V(r,"lotItemBasePoint01")+V(r,"lotItemBasePoint02")==
                                (V(r,"lotItemCategory01")==2?2000:1000)),"Exit weight totals");
                        }
                        scenarios++;
                    }
                }
            }
        }
        WriteLine($"VERIFIED {scenarios} hardcore scenarios: death, full clear, early exits, drop weights and replay.");
    }
}
