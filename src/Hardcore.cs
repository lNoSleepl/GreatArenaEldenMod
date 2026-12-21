using SoulsFormats;
using static System.Console;
using Event = SoulsFormats.EMEVD.Event;
partial class Program
{
    static string HardRoot(bool online) => target + (online ? "../hardcore-coop/" : "../hardcore/");
    const int sign = 8996, mimic = 8997, signEffect = 898000, mimicEffect = 898001;
    const int retreat = 11100550, insured = 11100551, wiped = 11100552, participant = 11100553,
        retired = 11100554, signGiven = 11100555, lastStand = 11100556;
    const int signLot = 8989000, mimicShop = merchant + vendorCount * shopRange - 1;
    static int ExitLot(int t, int w, bool paid) => 8980000 + (paid ? 4000 : 0) + t * 400 + w * 10;
    static void HardGoods()
    {
        reg = SFUtil.DecryptERRegulation(target + "regulation.bin");
        tables.Clear();
        foreach (bool paid in new[] {false,true})
        {
            int effect = paid ? mimicEffect : signEffect;
            var sp = CopyRow("SpEffectParam", 3953, effect);
            sp["effectEndurance"].Value = 3f;
            foreach (string field in new[] {"staminaRecoverChangeSpeed","spCategory","categoryPriority"}) Set(sp,field,0);
            Set(sp,"iconId",-1);
            Set(sp,"vfxId",-1);
            // Signal only. The arena commits consumption on host acceptance.
            var good = CopyRow("EquipParamGoods",900,paid ? mimic : sign);
            Set(good,"refId_default",effect);
            Set(good,"iconId",paid ? 572 : 9);
            Set(good,"sortId",paid ? 502 : 501);
            Set(good,"maxNum",paid ? 99 : 1);
            Set(good,"sellValue",-1);
            Set(good,"isOnlyOne",paid ? 0 : 1);
            foreach (string key in new[]{"isConsume","isDiscard","isDeposit","isDrop","autoReplenishType","quickMatchReplenish","enable_Ladder","enable_friendly","enable_hostile","isUseNoAttackRegion"})
                Set(good,key,0);
        }
        Lot(signLot,sign);
        var shop = CopyRow("ShopLineupParam",100000,mimicShop);
        Set(shop,"equipId",mimic);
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
            void Change(int id,int key,string text)
            {
                var file = archive.Files.Single(x=>x.ID==id);
                var fm = FMG.Read(file.Bytes);
                var row = fm.Entries.SingleOrDefault(e=>e.ID==key);
                if(row==null) fm.Entries.Add(new FMG.Entry(fm,key,text));
                else row.Text=text;
                fm.Entries.Sort((a,b)=>a.ID.CompareTo(b.ID));
                file.Bytes=fm.Write();
            }
            if(kind=="menu")
            {
                foreach(int id in new[]{401001,401002})
                {
                    string old = FMG.Read(archive.Files.Single(x=>x.ID==200).Bytes).Entries.Single(e=>e.ID==id).Text;
                    Change(200,id,"HARDCORE · "+old);
                }
                Change(33,msg+8,ru ? "Последняя открытая арена · 15 волн" : "Highest arena · 15 waves");
                Change(34,msg+3,ru ? "ХАРДКОР  |  Одна жизнь. Тёмный знак возвращает с 30% добычи" : "HARDCORE  |  One life. Dark Sign retains 30% of loot");
                Change(34,msg+50,ru ? "ХАРДКОР  |  Герой погиб. Выйдите из игры для удаления персонажа" : "HARDCORE  |  Character lost. Exit the game to retire this slot");
                Change(34,msg+51,ru ? "Тёмный знак  |  Сохранено 30% добычи в среднем" : "Dark Sign  |  30% of loot retained on average");
                Change(34,msg+52,ru ? "Мимик благодати  |  Сохранено 70% добычи в среднем" : "Grace Mimic  |  70% of loot retained on average");
            }
            else foreach(bool paid in new[]{false,true})
            {
                int id=paid?mimic:sign;
                string title=paid ? (ru?"Мимик благодати":"Grace Mimic") : (ru?"Тёмный знак":"Dark Sign");
                string desc=paid ? (ru?"Возвращает группу к столу. Потеря 30% добычи. Расходуется у хоста.":"Return the party. Lose 30% of loot. Consumes one from the host.")
                    : (ru?"Возвращает группу к столу. Потеря 70% добычи. Многоразовый.":"Return the party. Lose 70% of loot. Reusable.");
                Change(10,id,title);
                Change(20,id,desc);
                Change(24,id,desc+"\n"+(ru?"Только на арене. В группе использует хост. Учитываются завершённые волны.":"Arena only. Host use only. Counts completed waves."));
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
            for(int t=0;t<stageCount;t++) HardArena(root,online,t);
        }
    }
}
