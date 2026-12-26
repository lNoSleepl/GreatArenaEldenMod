using SoulsFormats;
partial class Program
{
    const int inquisitor=11100984, churchFight=11102671, churchKit=29030, churchStats=88009030;
    const int inquisitionText=msg+940, darkKatana=9110000, bloodDarkKatana=9120000;
    const int exchangeBase=11102672;
    static int inquisitionWon=>FlagRegistry.Start("story.inquisition");
    static int darkExchanged=>inquisitionWon+1;
    static int DarkLot(int n,bool blood)=>8995100+(blood?120:0)+n*10;
    record Inquisitor(string Ru,string En,int Hp,int Weapon,int Armor,int Head);
    static readonly Inquisitor[] church=[
        new("Судья Альдрен","Judge Aldren",2300,3060003,270000,270000),
        new("Копейщик Северан","Spearman Severan",1750,16040002,340000,340000),
        new("Сестра Авелия","Sister Avelia",1350,19020002,900000,740000)
    ];

    static void InquisitionStats()
    {
        for(int i=0;i<church.Length;i++)
        {
            var c=church[i];
            var kit=CopyRow("CharaInitParam",hallKit,churchKit+i);
            Set(kit,"soulLv",i==0?65:55);
            Set(kit,"equip_Wep_Right",c.Weapon);
            Set(kit,"equip_Helm",c.Head);
            Set(kit,"equip_Armer",c.Armor+100);
            Set(kit,"equip_Gaunt",c.Armor+200);
            Set(kit,"equip_Leg",c.Armor+300);
            Set(kit,"npcPlayerSex",i==2?0:1);
            Set(kit,"npcPlayerFaceGenId",i==2?23220:23180);
            Set(kit,"baseVit",i==0?30:24);
            Set(kit,"baseWil",20);
            Set(kit,"baseEnd",25);
            Set(kit,"baseStr",i==0?28:18);
            Set(kit,"baseDex",i==0?16:22);
            Set(kit,"baseFai",22);
            Set(kit,"baseLuc",10);
            var npc=CopyRow("NpcParam",hallStats,churchStats+i);
            Set(npc,"spEffectID4",-1);
            Set(npc,"nameId",inquisitionText+2+i);
            Set(npc,"hp",c.Hp);
        }

        // Keep the Spirit's reinforcement curve, including all eleven per-level bonuses.
        foreach(bool blood in new[]{false,true})
        {
            int id=blood?bloodDarkKatana:darkKatana;
            var sword=CopyRow("EquipParamWeapon",blood?bloodiedKatana:doomedKatana,id);
            Set(sword,"spEffectBehaviorId2",-1);
            foreach(string key in new[]{"correctAgility","correctMagic"})
                Set(sword,key,Convert.ToInt32(sword[key].Value)+15);
            for(int n=0;n<=10;n++)
            {
                Set(sword,n==0?"originEquipWep":"originEquipWep"+n,id);
                Lot(DarkLot(n,blood),id+n,1,2);
            }
        }
    }

    static void InquisitionActors(MSBE map)
    {
        for(int i=0;i<church.Length;i++)
        {
            var actor=(MSBE.Part.Enemy)map.Parts.Enemies.Single(x=>x.EntityID==twisted+i).DeepCopy();
            actor.EntityID=(uint)(inquisitor+i);
            actor.InstanceID=9750+i;
            actor.Name="c0000_"+actor.InstanceID;
            Check(!map.Parts.GetEntries().Any(x=>x.EntityID==actor.EntityID || x.Name==actor.Name),"Inquisition collision");
            var front=map.Parts.Enemies.Single(x=>x.EntityID==twisted).Position;
            if(i>0)actor.Position=System.Numerics.Vector3.Lerp(front,actor.Position,.65f);
            else actor.Position=map.Parts.Enemies.Where(x=>x.EntityID==twisted+1 || x.EntityID==twisted+2)
                .Select(x=>x.Position*.5f).Aggregate((a,b)=>a+b);
            actor.NPCParamID=churchStats+i;
            actor.CharaInitID=churchKit+i;
            map.Parts.Enemies.Add(actor);
        }
    }

    static void InquisitionFight()
    {
        for(int i=0;i<3;i++)
        {
            HallShow(inquisitor+i);
            I(2004,15,inquisitor+i,B(1));
        }
        IfFlag(hallActive);
        Msg(inquisitionText+1);
        Wait(4f);
        for(short i=0;i<3;i++)
        {
            I(2003,11,(sbyte)1,inquisitor+i,i,inquisitionText+2+i);
            I(2004,15,inquisitor+i,B(0));
        }
        for(int i=0;i<3;i++)
        {
            if(i>0)Wait(2f);
            HallAttack(inquisitor+i);
        }
        ToGuest(6);
        for(int i=0;i<3;i++)I(4,0,(sbyte)1,inquisitor+i,B(1),(sbyte)0,1f);
        I(0,0,(sbyte)0,B(1),(sbyte)1);
        Net(hallDead);
        Label(6);
        IfFlag(hallDead);
        for(short i=0;i<3;i++)I(2003,11,(sbyte)0,inquisitor+i,i,inquisitionText+2+i);
        Stop();
    }

    static void InquisitionText(int id,bool ru,Action<int,string> add)
    {
        if(id==33)add(inquisitionText,ru?"Твоё присутствие оскорбляет меня.":"Your presence offends me.");
        if(id==34)
        {
            add(inquisitionText+1,ru?"Мы пришли за тобой, тёмный.":"We have come for you, dark one.");
            add(inquisitionText+5,ru?"Катана впитала свет Инквизиции":"The katana has absorbed the light of the Inquisition");
        }
        if(id==18)for(int i=0;i<church.Length;i++)
            add(inquisitionText+2+i,ru?church[i].Ru:church[i].En);
        if(id==11)
        {
            add(darkKatana,ru?"Катана тёмного":"Katana of the Dark One");
            add(bloodDarkKatana,ru?"Окровавленная катана тёмного":"Bloodied Katana of the Dark One");
        }
        if(id==21)
        {
            add(darkKatana,Text("bloodiedInfo",ru));
            add(bloodDarkKatana,Text("bloodiedInfo",ru));
        }
        if(id==25)
        {
            add(darkKatana,ru?"Свет Инквизиции угас в глубине стали. Теперь клинок носит имя своего хозяина."
                :"The Inquisition's light faded within the steel. The blade now bears its master's name.");
            add(bloodDarkKatana,ru?"Кровь Глашатая не высыхает на этой стали. Даже свет Инквизиции не смог смыть её."
                :"The Herald's blood never dries on this steel. Even the light of the Inquisition could not wash it away.");
        }
    }
}
