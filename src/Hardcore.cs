using SoulsFormats;
using static System.Console;
using Event = SoulsFormats.EMEVD.Event;
partial class Program
{
    static string HardRoot(bool online) => target + (online ? "../hardcore-coop/" : "../hardcore/");
    const int memoryOfGrace = 115, legacySign = 8996, shard = 8997, memoryEffect = 898000, shardEffect = 898001;
    const int retreat = 11100550, insured = 11100551, wiped = 11100552, participant = 11100553,
        retired = 11100554, legacySignGiven = 11100555, lastStand = 11100556;
    const int memoryExitLot = 8989000, shardShop = merchant + vendorCount * shopRange - 1;
    static int ExitLot(int t, int w, bool paid) => 8980000 + (paid ? 4000 : 0) + t * 400 + w * 10;
    const int pumpkinBase=440000, pumpkinHelm=8844000, pumpkinLife=898002;
    const int pumpkinLot=8989100, pumpkinClaim=11100557;
    static void AddPumpkinHelm()
    {
        // Use the passive HP multiplier of the Crimson Amber Medallion.
        var life=CopyRow("SpEffectParam",310000,pumpkinLife);
        life["maxHpRate"].Value=1.20f;
        var helm=CopyRow("EquipParamProtector",pumpkinBase,pumpkinHelm);
        Check(Convert.ToInt32(helm["residentSpEffectId2"].Value)==-1,"Pumpkin passive slot occupied");
        Set(helm,"residentSpEffectId2",pumpkinLife);
        Set(helm,"sortId",510051);
        BindTrophy(helm);
        // The native item lot keeps the claim on each recipient, not the host.
        Lot(pumpkinLot,pumpkinHelm,1,3);
        Set(Tab("ItemLotParam_map").Rows.Single(r=>r.ID==pumpkinLot),"getItemFlagId",pumpkinClaim);
    }
    static void HardGoods()
    {
        reg = SFUtil.DecryptERRegulation(target + "regulation.bin");
        tables.Clear();
        AddPumpkinHelm();
        AddRelics();
        foreach (bool paid in new[] {false,true})
        {
            int effect = paid ? shardEffect : memoryEffect;
            var sp = CopyRow("SpEffectParam", 3953, effect);
            sp["effectEndurance"].Value = 3f;
            foreach (string field in new[] {"staminaRecoverChangeSpeed","spCategory","categoryPriority"}) Set(sp,field,0);
            Set(sp,"iconId",-1);
            Set(sp,"vfxId",-1);
            // Signal only. The arena commits consumption on host acceptance.
            var good = paid ? CopyRow("EquipParamGoods",900,shard)
                : Tab("EquipParamGoods").Rows.Single(r=>r.ID==memoryOfGrace);
            if(!paid)
            {
                // Preserve the native key item and its inventory slot. Replace its
                // homeward action and all-runes prompt with the arena signal.
                var use=Tab("EquipParamGoods").Rows.Single(r=>r.ID==900);
                foreach(string field in new[]{"opmeMenuType","yesNoDialogMessageId","goodsUseAnim",
                    "enable_multi","useLimitSpEffectType","quickMatchUseRestriction","disableUseAtColiseum",
                    "isUseMultiPlayPreparation","sfxVariationId","fireSfxId","effectSfxId"})
                    good[field].Value=use[field].Value;
            }
            Set(good,"refId_default",effect);
            Set(good,"iconId",paid ? 572 : 9);
            if(paid) Set(good,"sortId",502);
            Set(good,"maxNum",paid ? 99 : 1);
            Set(good,"sellValue",-1);
            Set(good,"isOnlyOne",paid ? 0 : 1);
            foreach (string key in new[]{"isConsume","isDiscard","isDeposit","isDrop","autoReplenishType","quickMatchReplenish","enable_Ladder","enable_friendly","enable_hostile","isUseNoAttackRegion"})
                Set(good,key,0);
        }
        // Keep an inert row only until older characters reach the Roundtable.
        var obsolete=CopyRow("EquipParamGoods",memoryOfGrace,legacySign);
        foreach(string field in new[]{"enable_multi","enable_live","enable_gray","isEquip"}) Set(obsolete,field,0);
        Set(obsolete,"refId_default",-1);
        Lot(memoryExitLot,memoryOfGrace);
        var shop = CopyRow("ShopLineupParam",100000,shardShop);
        Set(shop,"equipId",shard);
        Set(shop,"value",500);
        Set(shop,"equipType",3);
        Set(shop,"sellQuantity",-1);
        Set(shop,"eventFlag_forStock",0);
        Set(shop,"eventFlag_forRelease",gear);
        Set(shop,"setNum",1);
        Set(shop,"costType",0);
        for (int t=0;t<stageCount;t++)
        for (int w=1;w<15;w++)
        foreach (bool paid in new[] {false,true})
        {
            int key = ExitLot(t,w,paid), keep = paid ? 7 : 3;
            // Floor + one fractional roll, so even one rune or stone keeps its expected value.
            void Stack(int item,int number)
            {
                int n = number * keep;
                if (n >= 10) Lot(key++,item,n/10);
                if (n%10 != 0) Lot(key++,item,1,1,n%10 * 100);
            }
            Stack(runes[t],Amount(w));
            Stack(10100+t,w/5);
            for (int b=5;b<=w;b+=5)
            {
                Lot(key++,Rare(t,b),1,2,Chance(b)*keep/10);
                Lot(key++,Bonus(t,b),1,2,bonusOdds*keep/10);
            }
            Check(key < ExitLot(t,w,paid)+10,"Exit lot collision");
        }
        SaveReg(HardRoot(false));
    }
    static void HardText(string root,bool ru,string suffix)
    {
        string folder = root + "msg/" + (ru ? "rusru/" : "engus/");
        foreach (string kind in new[]{"menu","item"})
        {
            string path = folder + kind + suffix + ".msgbnd.dcx";
            var archive = BND4.Read(path);
            var edits=new Dictionary<int,FMG>();
            void Change(int id,int key,string text)
            {
                if(!edits.TryGetValue(id,out var fm))
                    edits[id]=fm=FMG.Read(archive.Files.Single(x=>x.ID==id).Bytes);
                var row = fm.Entries.SingleOrDefault(e=>e.ID==key);
                if(row==null) fm.Entries.Add(new FMG.Entry(fm,key,text));
                else row.Text=text;

            }
            if(kind=="item")
            {
                RelicText(ru,Change);
                Change(12,pumpkinHelm,ru?"Шлем Тыквоголового безумца":"Mad Pumpkin Helm");
                Change(22,pumpkinHelm,ru?"Увеличивает максимум ОЗ на 20%.":"Raises maximum HP by 20%.");
                Change(26,pumpkinHelm,ru
                    ?"Тяжёлый железный шлем Тыквоголового безумца, поверженного во Дворе Лоретты.\n\nГлухой звон железа заглушает шум битвы.\n\nПока шлем надет, максимум ОЗ увеличен на 20%."
                    :"Heavy iron helm of the Mad Pumpkin Head defeated in Loretta's Courtyard.\n\nThe dull ringing of iron drowns out the din of battle.\n\nRaises maximum HP by 20% while worn.");
            }
            if(kind=="menu")
            {
                foreach(int id in new[]{401001,401002})
                {
                    string old = FMG.Read(archive.Files.Single(x=>x.ID==200).Bytes).Entries.Single(e=>e.ID==id).Text;
                    Change(200,id,"HARDCORE · "+old);
                }
                Change(33,msg+8,ru ? "Последняя открытая арена · 15 волн" : "Highest arena · 15 waves");
                Change(34,msg+3,ru ? "ХАРДКОР  |  Одна жизнь. Воспоминание о благодати сохраняет в среднем 30% добычи" : "HARDCORE  |  One life. Memory of Grace retains 30% of loot");
                Change(34,msg+50,ru ? "ХАРДКОР  |  Герой погиб. Возвращение в главное меню…" : "HARDCORE  |  Character lost. Returning to the title screen…");
                Change(34,msg+51,ru ? "Воспоминание о благодати  |  Сохранено 30% добычи в среднем" : "Memory of Grace  |  30% of loot retained on average");
                Change(34,msg+53,ru ? "Перо последнего вздоха  |  Защита на 3 секунды" : "Feather of the Last Breath  |  Protected for 3 seconds");
                Change(34,msg+52,ru ? "Осколок святости  |  Сохранено 70% добычи в среднем" : "Shard of Sanctity  |  70% of loot retained on average");
            }
            else foreach(bool paid in new[]{false,true})
            {
                int id=paid?shard:memoryOfGrace;
                string title=paid ? (ru?"Осколок святости":"Shard of Sanctity") : (ru?"Воспоминание о благодати":"Memory of Grace");
                int keep=paid?70:30;
                string desc=ru ? $"Вернуться к Круглому столу, сохранив в среднем {keep}% добычи"
                    : $"Return to Roundtable Hold, keeping {keep}% of loot on average";
                string cost=paid ? (ru?"При отступлении расходуется один осколок.":"Consumes one shard.")
                    : (ru?"Можно использовать многократно.":"Reusable.");
                string detail=ru
                    ? $"Возвращает с арены в Крепость Круглого стола. {cost}\n\nСохраняет в среднем {keep}% награды за завершённые волны. Уже полученные руны и предметы остаются у вас.\n\nВ группе только хост может вернуть всех к столу."
                    : $"Return from the arena to Roundtable Hold. {cost}\n\nKeep {keep}% of rewards for completed waves on average. Runes and items already held are safe.\n\nOnly the host can return the entire party.";
                Change(10,id,title);
                Change(20,id,desc);
                Change(24,id,detail);
            }
            foreach(var (id,fm) in edits)
            {
                fm.Entries.Sort((a,b)=>a.ID.CompareTo(b.ID));
                archive.Files.Single(x=>x.ID==id).Bytes=fm.Write();
            }
            archive.Write(path);
        }
    }
    static string TitleWarning(bool online,bool ru) => online
        ? (ru ? "ХАРДКОР · После гибели всей группы персонаж будет утерян" : "HARDCORE · Your character will be lost if the whole party dies")
        : (ru ? "ХАРДКОР · После смерти персонаж будет утерян" : "HARDCORE · Your character will be lost upon death");

    static void TitleMenus(bool online,bool verify)
    {
        string root=HardRoot(online);
        foreach(bool ru in new[]{true,false})
        foreach(string suffix in new[]{"","_dlc01","_dlc02"})
        {
            string rel=(ru?"rusru/":"engus/")+"menu"+suffix+".msgbnd.dcx";
            string folder=root+"../titles/"+(online?"hardcore-coop/":"hardcore/");
            string normal=folder+"normal/"+rel;
            string first=folder+"first/"+rel;
            FMG.Entry Prompt(FMG fm)=>fm.Entries.Single(e=>e.ID==101000);
            FMG ReadPrompt(string path)=>FMG.Read(BND4.Read(path).Files.Single(f=>f.ID==203).Bytes);
            if(!verify)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(normal));
                Directory.CreateDirectory(Path.GetDirectoryName(first));
                File.Copy(root+"msg/"+rel,normal,true);
                var b=BND4.Read(normal);
                var f=b.Files.Single(f=>f.ID==203);
                var fm=FMG.Read(f.Bytes);
                var row=Prompt(fm);
                row.Text=TitleWarning(online,ru)+"\n"+row.Text;
                f.Bytes=fm.Write();
                b.Write(first);
            }
            var original=Prompt(ReadPrompt(normal)).Text;
            Check(!string.IsNullOrWhiteSpace(original) && !original.Contains(TitleWarning(online,ru))
                && Prompt(ReadPrompt(first)).Text==TitleWarning(online,ru)+"\n"+original,"First launch title "+rel);
        }
    }
    static void BuildHardcore()
    {
        foreach (bool online in new[]{false,true})
        {
            string src=online?party:target, root=HardRoot(online);
            foreach(string p in Directory.EnumerateFiles(src,"*.dcx",SearchOption.AllDirectories))
            {
                string rel=Path.GetRelativePath(src,p);
                Directory.CreateDirectory(Path.GetDirectoryName(root+rel));
                if(online && rel.StartsWith("msg")) File.Copy(HardRoot(false)+rel,root+rel,true);
                else File.Copy(p,root+rel,true);
            }
            if(!online)
            {
                HardGoods();
                foreach(string suffix in new[]{"","_dlc01","_dlc02"})
                foreach(bool ru in new[]{true,false}) HardText(root,ru,suffix);
            }
            else File.Copy(HardRoot(false)+"regulation.bin",root+"regulation.bin",true);
            TitleMenus(online,false);
            HardHub(root,online);
            foreach(var (t,d) in Battles()) HardArena(root,online,t,d);
        }
    }
}
