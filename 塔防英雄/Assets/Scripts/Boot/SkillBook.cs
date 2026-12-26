using Game.Core;
using Game.Gameplay;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Boot
{
    public static partial class UiBuilder
    {
        internal static readonly Color[] ArtColors={
            new Color32(255,174,77,255), new Color32(91,211,249,255),
            new Color32(255,127,99,255), new Color32(99,229,181,255)
        };

        internal static SkillBook BuildBook(Transform canvas,Font font)
        {
            var middle=Vector2.one*.5f;
            var veil=CreateImage(canvas,"SkillBook",new Color(.01f,.04f,.08f,.74f));
            veil.raycastTarget=true;
            var rect=veil.rectTransform;
            rect.anchorMin=Vector2.zero;
            rect.anchorMax=Vector2.one;
            rect.offsetMin=rect.offsetMax=Vector2.zero;
            Landscape(rect);
            var root=Plate(rect,middle,0,0,1650,986,Color.white).transform;
            var book=new SkillBook(veil.gameObject);
            var ivory=new Color32(255,235,193,255);
            var mint=Highlight;
            var muted=new Color32(223,207,191,255);

            var slate=Raised;

            Text Label(string message,int size,float x,float y,float w,Color color,TextAnchor align=TextAnchor.MiddleLeft)
            {
                var t=CreateText(root,"Label",message,size,align,color,font);
                Place(t,middle,x,y,w,size*1.6f);
                return t;
            }
            Button Action(string id,string title,float x,float y,float width,out Text caption)
            {
                var b=CreateButton(root,id,title,font,slate,ivory,out caption);
                caption.fontSize=25;
                Place(b,middle,x,y,width,70);
                return b;
            }
            const TextAnchor right=TextAnchor.MiddleRight;
            const TextAnchor center=TextAnchor.MiddleCenter;
            var heading=Label("成长",68,-647,385,178,new Color32(255,216,141,255));
            heading.fontStyle=FontStyle.Bold;
            heading.gameObject.AddComponent<GildedTitle>();
            book.SkillsTab=Action("SkillsTab","技能库",-497,385,164,out book.SkillsTitle);
            book.GearTab=Action("GearTab","装备锻造",-312,385,178,out book.GearTitle);
            book.BoonsTab=Action("BoonsTab","本关强化",-120,385,178,out book.BoonsTitle);
            book.Wallet=Label("",28,243,385,464,mint,right);
            book.Wallet.resizeTextForBestFit=true;
            book.Wallet.resizeTextMinSize=20;
            book.Wallet.resizeTextMaxSize=28;
            book.Wallet.horizontalOverflow=HorizontalWrapMode.Wrap;
            book.Close=Action("CloseBook","返回战场    K",630,385,244,out _);
            Slab(root,middle,0,310,1504,2,new Color32(178,200,217,42));

            var portrait=Art(root,"row",-536,-13,442,642);
            book.Portrait=portrait.gameObject;
            book.HeroIcon=Art(portrait.transform,"knight",0,144,395,314);
            book.HeroLine=Label("",28,-536,-109,404,ivory,center);
            book.HeroLine.lineSpacing=1.1f;
            book.Bonus=Label("",21,-536,-203,416,muted,center);
            book.Promote=Action("Promote","",-536,-272,355,out book.PromoteCaption);

            book.Footer=Label("",23,-195,-391,975,muted);
            book.Exchange=Action("Exchange","2 晶石换 15 经验",560,-391,350,out _);
            var frame=root;
            root=book.Skills=CreateRect(frame,"Skills",Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero);
            string[] detail={"震击周围敌人\n引爆 7 米内的地刺","周围敌人减速 70%\n石卫护甲减半","轰击 10 米内最近的敌人\n并波及目标周围","立即恢复自身生命\n满血时不消耗冷却"};
            for(int i=0;i<HeroProgress.Count;i++)
            {
                float y=216-i*162;
                Color color=ArtColors[i];
                Art(root,"row",227,y,1056,153);
                Art(root,"art"+i,-211,y,135,135);
                Label(HeroProgress.Keys[i]+"   "+HeroProgress.Names[i],34,26,y+32,300,ivory).fontStyle=FontStyle.Bold;
                book.Rank[i]=Label("",23,167,y+32,110,color);
                Label(detail[i],21,31,y-29,310,muted);
                book.Detail[i]=Label("",20,349,y,305,color);
                book.Buy[i]=Action("Train"+i,"",604,y,252,out book.BuyCaptions[i]);
            }
            root=book.Gear=CreateRect(frame,"Gear",Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero);
            string[] emblems={"stat4","stat5","gem"};
            string[] notes={"普攻、横扫与反击均受益","存活时强化也能增加当前生命","完美格挡后，反击额外增伤"};
            for(int i=0;i<HeroProgress.GearNames.Length;i++)
            {
                float y=195-i*210;
                Art(root,"row",227,y,1056,194);
                Art(root,emblems[i],-198,y,115,115);
                Label(HeroProgress.GearNames[i],36,100,y+47,424,ivory).fontStyle=FontStyle.Bold;
                for(int tier=0;tier<HeroProgress.GearCap;tier++)
                    book.Marks[i*HeroProgress.GearCap+tier]=Slab(root,middle,-62+tier*98,y+4,88,9,muted);
                Label(notes[i],22,98,y-43,420,muted);
                book.GearLine[i]=Label("",24,486,y+45,443,ivory,center);
                book.ForgeButtons[i]=Action("Forge"+i,"",486,y-41,368,out book.ForgeTitles[i]);
            }
            root=book.Boons=CreateRect(frame,"Boons",Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero);
            for(int i=0;i<3;i++)
            {
                float x=(i-1)*508;
                var color=BoonPanel.Colors[i];
                var strip=Detail(root,"face",middle,x,218,487,126,Surface);
                strip.type=Image.Type.Sliced;
                Skin(strip,"row");
                book.Paths[i]=Label("",25,x,244,460,color,center);
                book.Paths[i].fontStyle=FontStyle.Bold;
                Label(BoonPanel.EvolutionDetails[i],21,x,193,460,ivory,center);
            }
            book.Empty=CreateRect(root,"Empty",Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero);
            root=book.Empty;
            string[] styles={"点燃敌人，炮火引爆","剑击与飞箭引出连锁闪电","完美格挡，强化身边的塔"};
            string[] symbols={"art0","art1","stat5"};
            for(int i=0;i<3;i++)
            {
                float x=(i-1)*508;
                var color=BoonPanel.Colors[i];
                Art(root,symbols[i],x,19,127,127);
                Label(BoonPanel.Schools[i],34,x,-80,456,color,center).fontStyle=FontStyle.Bold;
                Label(styles[i],24,x,-142,456,ivory,center);
            }
            Label("第一波后开始选强化    ·    同一流派选 2 次，对应的三级塔自动进化",25,0,-274,1400,muted,center);
            for(int i=0;i<book.Rows.Length;i++)
            {
                float y=91-i*97;
                var row=book.Rows[i]=new SkillBook.RunRow();
                var strip=Detail(book.Boons,"face",middle,0,y,1504,88,Surface);
                Skin(strip,"row");
                root=row.Root=strip.transform;
                row.Icon=Glyph(root,"fire",middle,-695,0,60,ivory);
                row.Title=Label("",27,-515,0,256,ivory);
                row.Condition=Label("",21,-111,0,500,ivory);
                row.Value=Label("",23,330,0,377,ivory,center);
                row.Count=Label("",22,620,0,192,muted,right);
            }
            book.Hide();
            return book;
        }
    }

    [System.Serializable]
    internal sealed class SkillBook
    {
        [SerializeField] Canvas panel;
        internal GameObject Root=>panel.gameObject;
        public Button Close;
        [SerializeField] GraphicRaycaster clicks;
        int lastXP=-1,lastCrystals=-1,lastLevel=-1;
        Game.Data.HeroConfig lastConfig;
        int[] lastRanks;
        const string Help="战斗已暂停    ·    进度自动保存    ·    Esc 返回";
        System.Action confirm;
        HeroController hero;
        public GameObject Portrait;
        public Text Wallet,HeroLine,Bonus,Footer,PromoteCaption;
        public Image HeroIcon;
        public Text[] Paths=new Text[3];
        public Text[] BuyCaptions=new Text[HeroProgress.Count];
        public Button Promote,Exchange;
        public Transform Skills,Gear,Boons,Empty;
        public Button SkillsTab,GearTab,BoonsTab;
        public Text SkillsTitle,GearTitle,BoonsTitle;
        [System.Serializable]
        internal sealed class RunRow
        {
            public Transform Root;
            public Image Icon;
            public Text Title,Condition,Value,Count;
        }
        // 每关六波，最后一波直接结算。
        [SerializeField] internal RunRow[] Rows=new RunRow[5];
        public Button[] ForgeButtons=new Button[HeroProgress.GearNames.Length];
        public Text[] GearLine=new Text[HeroProgress.GearNames.Length],ForgeTitles=new Text[HeroProgress.GearNames.Length];
        public Image[] Marks=new Image[HeroProgress.GearNames.Length*HeroProgress.GearCap];
        static readonly string[] Attributes={"普攻","生命上限","反击额外伤害"};
        public Text[] Rank=new Text[HeroProgress.Count],Detail=new Text[HeroProgress.Count];
        public Button[] Buy=new Button[HeroProgress.Count];
        public bool Visible=>panel && panel.isActiveAndEnabled;
        public bool Available=>panel && clicks;
        public SkillBook(GameObject panel)
        {
            this.panel=panel.AddComponent<Canvas>();
            clicks=panel.AddComponent<GraphicRaycaster>();
        }
        internal void Connect(UnityEngine.Events.UnityAction close,System.Action confirm)
        {
            this.confirm=confirm;
            lastLevel=lastCrystals=lastXP=-1;
            lastRanks=new int[HeroProgress.Count];
            Close.onClick.AddListener(close);
            Promote.onClick.AddListener(PromoteHero);
            Exchange.onClick.AddListener(Convert);
            SkillsTab.onClick.AddListener(()=>SelectPage(Skills));
            GearTab.onClick.AddListener(()=>SelectPage(Gear));
            BoonsTab.onClick.AddListener(()=>
            {
                if(Boons.gameObject.activeSelf)runPage++;
                SelectPage(Boons);
            });
            for(int i=0;i<Buy.Length;i++){int index=i;Buy[i].onClick.AddListener(()=>Train(index));}
            for(int i=0;i<ForgeButtons.Length;i++){int index=i;ForgeButtons[i].onClick.AddListener(()=>Forge(index));}
        }
        public void Show(HeroController owner)
        {
            if (!Available) return;
            if (!panel.gameObject.activeSelf) panel.gameObject.SetActive(true);
            hero=owner;
            lastLevel=lastXP=-1; // 同步本关强化后的技能范围、冷却与价格。
            SelectPage(Skills);
            panel.enabled=true;
            clicks.enabled=true;
        }
        public void SelectPage(Transform page)
        {
            void Tab(Transform target,Button tab,Text label)
            {
                bool active=target==page;
                target.gameObject.SetActive(active);
                UiBuilder.Skin(tab.image,active?"ember":"slate");
                label.color=active?new Color32(63,24,9,255):UiBuilder.Highlight;
            }
            Tab(Skills,SkillsTab,SkillsTitle);
            Tab(Gear,GearTab,GearTitle);
            Tab(Boons,BoonsTab,BoonsTitle);
            Portrait.SetActive(page!=Boons);
            HeroLine.gameObject.SetActive(page!=Boons);
            Bonus.gameObject.SetActive(page!=Boons);
            Promote.gameObject.SetActive(page!=Boons);
            if(page==Boons)RefreshRun();
            else {runPage=0;BoonsTitle.text="本关强化";}
            string summary=hero.Boons.Active!=Fusion.None ? BoonPanel.FusionText(hero.Boons.Active,hero.Boons.Picks<=5) :
                $"已选 {hero.Boons.Picks} 次   ·   混搭流派可发现隐藏融合   ·   重开或换关后清空";
            Refresh(page==Boons?summary:
                page==Gear?"三件装备同时生效    ·    每件可强化三级    ·    首领试炼除外":Help);
        }
        int runPage;
        void RefreshRun()
        {
            Empty.gameObject.SetActive(hero.Boons.Picks==0);
            for(int i=0;i<Paths.Length;i++)
            {
                int rank=hero.Boons.SchoolRank(i);
                string state=rank>=2?"已解锁":$"{rank} / 2";
                Paths[i].text=$"{BoonPanel.Schools[i]}   {state}    ·    {BoonPanel.Evolutions[i]}";
            }
            int count=0;
            for(int id=0;id<RunBoons.Count;id++)if(hero.Boons.Rank(id)>0)count++;
            int pages=Mathf.Max(1,(count+Rows.Length-1)/Rows.Length);
            runPage%=pages;
            BoonsTitle.text=pages>1?$"强化 {runPage+1}/{pages} →":"本关强化";
            int n=0,skip=runPage*Rows.Length;
            for(int id=0;id<RunBoons.Count && n<Rows.Length;id++)
            {
                int level=hero.Boons.Rank(id);
                if(level==0)continue;
                if(skip>0){skip--;continue;}
                var row=Rows[n++];
                row.Root.gameObject.SetActive(true);
                ref readonly var item=ref BoonCatalog.Get(id);
                int tier=(int)item.Quality;
                var color=BoonPanel.QualityColors[tier];
                row.Root.GetComponent<Image>().color=Color.Lerp(Color.white,color,.15f);
                row.Icon.sprite=UiBuilder.BoonIcon(item.Icon);
                row.Icon.color=BoonPanel.Colors[item.School];
                row.Title.color=row.Value.color=color;
                row.Title.text=$"{BoonPanel.Qualities[tier]}  {item.Name}  Lv.{level}";
                row.Condition.text=item.Description;
                row.Value.text=item.Bonus(level);
                row.Count.text=$"{BoonPanel.Schools[item.School]}\n触发 {hero.RunHits(id)} 次";
            }
            for(;n<Rows.Length;n++)Rows[n].Root.gameObject.SetActive(false);
        }
        public void Forge(int slot)
        {
            if(Visible && Gear.gameObject.activeSelf && hero.TryForge(slot))
                Success(HeroProgress.GearNames[slot]+" 已强化至 "+hero.Progress.GearRank(slot)+" 级");
        }
        public void Hide()
        {
            if (clicks) clicks.enabled=false;
            if (panel) panel.enabled=false;
        }
        public void WarmUp(HeroController owner)
        {
            Show(owner);
            Canvas.ForceUpdateCanvases();
            Hide();
        }
        public void Convert()
        {
            if(Visible && GameEconomy.Build.ConvertCrystals(hero)) Success("获得 15 经验");
        }
        public void PromoteHero()
        {
            if(Visible && hero.TryLevelUp()) Success("英雄升至 "+hero.Progress.Level+" 级，生命和攻击已提高");
        }
        public void Train(int i)
        {
            if(Visible && hero.Progress.Train(i)) Success(HeroProgress.Names[i]+" 已升至 "+hero.Progress.Rank(i)+" 级");
        }
        void Success(string message)
        {
            confirm();
            Refresh(message+"    ·    已保存");
        }

        static void Offer(Button button,Text caption,string verb,int cost,int balance,bool priceChanged)
        {
            button.interactable=cost>0 && balance>=cost;
            UiBuilder.Skin(button.image,button.interactable?"gold":"iron");
            caption.color=cost<0?UiBuilder.Highlight:button.interactable?new Color32(13,26,36,255):new Color32(192,207,222,255);
            if(priceChanged) caption.text=cost<0?"已满级":$"{verb}   {cost} 经验";
        }

        void Refresh(string message)
        {
            var p=hero.Progress;
            int crystals=GameEconomy.Crystals;
            bool xpChanged=p.XP!=lastXP;
            bool configChanged=lastLevel<0 || hero.Config!=lastConfig;
            bool levelChanged=p.Level!=lastLevel;
            Footer.text=message;
            if(xpChanged || crystals!=lastCrystals)
                Wallet.text=$"经验  {p.XP}      晶石  {crystals}";
            if(crystals!=lastCrystals) Exchange.interactable=crystals>=2;
            if(Gear.gameObject.activeSelf)
            {
                for(int i=0;i<GearLine.Length;i++)
                {
                    int rank=p.GearRank(i);
                    for(int t=0;t<HeroProgress.GearCap;t++)
                        Marks[i*HeroProgress.GearCap+t].color=t<rank?UiBuilder.Highlight:new Color32(93,97,110,255);
                    string next=rank==HeroProgress.GearCap?"":$"   →   +{p.GearBonus(i)+HeroProgress.GearSteps[i]}";
                    GearLine[i].text=$"{Attributes[i]}   +{p.GearBonus(i)}{next}";
                    Offer(ForgeButtons[i],ForgeTitles[i],"强化",p.GearCost(i),p.XP,true);
                }
            }
            HeroLine.text=$"守望者  Lv.{p.Level}\n生命上限  {hero.MaxHealth}\n普攻  {hero.AttackPower:0}     反击  {hero.CounterDamage}";
            Bonus.text=p.LevelCost<0?"英雄已满级":$"下一级    生命上限 +{HeroProgress.HealthStep}     普攻 +{HeroProgress.AttackStep}";
            if(levelChanged || xpChanged)
                Offer(Promote,PromoteCaption,"升级英雄",p.LevelCost,p.XP,levelChanged);
            // 经验变化只影响能否购买。技能数值与文案仅随配置或技能等级改变。
            for(int i=0;i<HeroProgress.Count;i++)
            {
                int rank=p.Rank(i);
                bool changed=configChanged || rank!=lastRanks[i];
                if(changed || xpChanged)
                    Offer(Buy[i],BuyCaptions[i],rank==0?"学习":"强化",p.Cost(i),p.XP,changed);
                if(!changed) continue;
                lastRanks[i]=rank;
                Rank[i].text=rank==0?"未学":"Lv."+rank;
                var art=hero.SkillStats(i,rank+1);
                string power=i==0?Mathf.RoundToInt(art.Power*1.6f).ToString():art.Power.ToString("0");
                string info=i==3?$"恢复 {power}":$"伤害 {power}   范围 {art.Radius:0.#} 米";
                string duration=i==1?$"持续 {art.Duration} 秒     ":"";
                string prefix=rank==0?"初阶":rank==HeroProgress.MaxRank?"当前":"下级";
                Detail[i].text=$"{prefix}   {info}\n{duration}冷却 {art.Cooldown:0.#} 秒";
            }
            lastConfig=hero.Config;
            lastXP=p.XP;
            lastCrystals=crystals;
            lastLevel=p.Level;
        }
    }
}
