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

        internal static SkillBook BuildBook(Transform canvas,Font font,UnityEngine.Events.UnityAction close,System.Action confirm)
        {
            var middle=Vector2.one*.5f;
            var veil=CreateImage(canvas,"SkillBook",new Color(.01f,.04f,.08f,.74f));
            veil.raycastTarget=true;
            var rect=veil.rectTransform;
            rect.anchorMin=Vector2.zero;
            rect.anchorMax=Vector2.one;
            rect.offsetMin=rect.offsetMax=Vector2.zero;
            var root=Plate(rect,middle,0,0,1616,946,Color.white).transform;
            var book=new SkillBook(veil.gameObject,confirm);
            var ivory=new Color32(251,248,240,255);
            var mint=Highlight;
            var muted=new Color32(171,189,205,255);
            var ink=new Color32(13,26,36,255);
            var slate=Raised;

            Text Label(string message,int size,float x,float y,float w,Color color,TextAnchor align=TextAnchor.MiddleLeft)
            {
                var t=CreateText(root,"Label",message,size,align,color,font);
                Place(t,middle,x,y,w,size*1.6f);
                return t;
            }
            Button Action(string id,string title,float x,float y,float width,UnityEngine.Events.UnityAction run,out Text caption)
            {
                var b=CreateButton(root,id,title,font,slate,ivory,out caption);
                caption.fontSize=25;
                Place(b,middle,x,y,width,70);
                b.onClick.AddListener(run);
                return b;
            }
            const TextAnchor right=TextAnchor.MiddleRight;
            const TextAnchor center=TextAnchor.MiddleCenter;
            Label("成长",54,-663,385,178,ivory).fontStyle=FontStyle.Bold;
            book.SkillsTab=Action("SkillsTab","技能库",-497,385,164,()=>book.SelectPage(book.Skills),out book.SkillsTitle);
            book.GearTab=Action("GearTab","装备锻造",-312,385,178,()=>book.SelectPage(book.Gear),out book.GearTitle);
            book.BoonsTab=Action("BoonsTab","本关强化",-120,385,178,()=>book.SelectPage(book.Boons),out book.BoonsTitle);
            book.Wallet=Label("",28,243,385,464,mint,right);
            book.Wallet.resizeTextForBestFit=true;
            book.Wallet.resizeTextMinSize=20;
            book.Wallet.resizeTextMaxSize=28;
            book.Wallet.horizontalOverflow=HorizontalWrapMode.Wrap;
            Action("CloseBook","返回战场    K",630,385,244,close,out _);
            Slab(root,middle,0,310,1504,2,new Color32(178,200,217,42));

            book.HeroIcon=Glyph(root,"hero",middle,-708,220,90,mint);
            book.HeroLine=Label("",34,-129,242,1030,ivory);
            book.Bonus=Label("",23,-129,190,1030,muted);
            book.Promote=Action("Promote","",573,220,358,book.PromoteHero,out book.PromoteCaption);

            book.Footer=Label("",23,-237,-401,1030,muted);
            book.Exchange=Action("Exchange","2 晶石换 15 经验",573,-401,358,book.Convert,out _);
            var frame=root;
            root=book.Skills=CreateRect(frame,"Skills",Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero);
            string[] icons={"fire","frost","sun","heal"};
            string[] detail={"震击周围敌人\n引爆 7 米内的地刺","周围敌人减速 70%\n石卫护甲减半","轰击 10 米内最近的敌人\n并波及目标周围","立即恢复自身生命\n满血时不消耗冷却"};
            for(int i=0;i<HeroProgress.Count;i++)
            {
                int slot=i;
                float x=(i-1.5f)*382;
                Color color=ArtColors[i];
                var card=Detail(root,"face",middle,x,-102,358,472,Surface);
                card.type=Image.Type.Sliced;
                Paint(card,()=>Color.Lerp(Surface,color,.12f));
                Glyph(root,icons[i],middle,x+98,51,124,color);
                var key=Detail(root,"face",middle,x-119,77,56,48,color);
                key.type=Image.Type.Sliced;
                Label(HeroProgress.Keys[i].ToString(),26,x-119,77,56,ink,center).fontStyle=FontStyle.Bold;
                Label(HeroProgress.Names[i],40,x,6,294,ivory).fontStyle=FontStyle.Bold;
                book.Rank[i]=Label("",22,x-34,77,88,color);
                Label(detail[i],23,x,-66,294,muted).lineSpacing=1.15f;
                book.Detail[i]=Label("",23,x,-178,294,color);
                book.Detail[i].lineSpacing=1.15f;
                book.Buy[i]=Action("Train"+i,"",x,-273,294,()=>book.Train(slot),out book.BuyCaptions[i]);
            }
            root=book.Gear=CreateRect(frame,"Gear",Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero);
            string[] emblems={"sword","shield","crystal"};
            string[] notes={"普攻、横扫与反击均受益","存活时强化也能增加当前生命","完美格挡后，反击额外增伤"};
            for(int i=0;i<HeroProgress.GearNames.Length;i++)
            {
                int slot=i;
                float x=(i-1)*510;
                var card=Detail(root,"face",middle,x,-102,484,472,Surface);
                card.type=Image.Type.Sliced;
                Paint(card,()=>Color.Lerp(Surface,Highlight,.075f));
                var sigil=Glyph(root,emblems[i],middle,x-154,37,106,mint);
                Paint(sigil,()=>Highlight);
                Label(HeroProgress.GearNames[i],39,x+68,58,324,ivory).fontStyle=FontStyle.Bold;
                for(int tier=0;tier<HeroProgress.GearCap;tier++)
                    book.Marks[i,tier]=Slab(root,middle,x-51+tier*98,-3,88,9,muted);
                Label(notes[i],23,x,-76,414,muted,center);
                book.GearLine[i]=Label("",30,x,-158,432,ivory,center);
                book.ForgeButtons[i]=Action("Forge"+i,"",x,-269,408,()=>book.Forge(slot),out book.ForgeTitles[i]);
            }
            root=book.Boons=CreateRect(frame,"Boons",Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero);
            for(int i=0;i<3;i++)
            {
                float x=(i-1)*508;
                var color=BoonPanel.Colors[i];
                var strip=Detail(root,"face",middle,x,218,487,126,Surface);
                strip.type=Image.Type.Sliced;
                Paint(strip,()=>Color.Lerp(Surface,color,.09f));
                book.Paths[i]=Label("",25,x,244,460,color,center);
                book.Paths[i].fontStyle=FontStyle.Bold;
                Label(BoonPanel.EvolutionDetails[i],21,x,193,460,ivory,center);
            }
            book.Empty=CreateRect(root,"Empty",Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero);
            root=book.Empty;
            string[] styles={"点燃敌人，炮火引爆","剑击与飞箭引出连锁闪电","完美格挡，强化身边的塔"};
            string[] symbols={"fire","bow","shield"};
            for(int i=0;i<3;i++)
            {
                float x=(i-1)*508;
                var color=BoonPanel.Colors[i];
                Glyph(root,symbols[i],middle,x,19,102,color);
                Label(BoonPanel.Schools[i],34,x,-80,456,color,center).fontStyle=FontStyle.Bold;
                Label(styles[i],24,x,-142,456,ivory,center);
            }
            Label("第一波后开始选强化    ·    同一流派选 2 次，对应的三级塔自动进化",25,0,-274,1400,muted,center);
            for(int i=0;i<book.Rows.Length;i++)
            {
                float y=91-i*97;
                var row=book.Rows[i]=new SkillBook.RunRow();
                var strip=Detail(book.Boons,"face",middle,0,y,1504,88,Surface);
                strip.type=Image.Type.Sliced;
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

    internal sealed class SkillBook
    {
        readonly Canvas panel;
        readonly GraphicRaycaster clicks;
        int lastXP=-1,lastCrystals=-1,lastLevel=-1;
        Game.Data.HeroConfig lastConfig;
        readonly int[] lastRanks=new int[HeroProgress.Count];
        const string Help="战斗已暂停    ·    进度自动保存    ·    Esc 返回";
        readonly System.Action confirm;
        HeroController hero;
        public Text Wallet,HeroLine,Bonus,Footer,PromoteCaption;
        public Image HeroIcon;
        public readonly Text[] Paths=new Text[3];
        public readonly Text[] BuyCaptions=new Text[HeroProgress.Count];
        public Button Promote,Exchange;
        public Transform Skills,Gear,Boons,Empty;
        public Button SkillsTab,GearTab,BoonsTab;
        public Text SkillsTitle,GearTitle,BoonsTitle;
        internal sealed class RunRow
        {
            public Transform Root;
            public Image Icon;
            public Text Title,Condition,Value,Count;
        }
        // 每关六波，最后一波直接结算。
        internal readonly RunRow[] Rows=new RunRow[5];
        public readonly Button[] ForgeButtons=new Button[HeroProgress.GearNames.Length];
        public readonly Text[] GearLine=new Text[HeroProgress.GearNames.Length],ForgeTitles=new Text[HeroProgress.GearNames.Length];
        public readonly Image[,] Marks=new Image[HeroProgress.GearNames.Length,HeroProgress.GearCap];
        static readonly string[] Attributes={"普攻","生命上限","反击额外伤害"};
        public Text[] Rank=new Text[HeroProgress.Count],Detail=new Text[HeroProgress.Count];
        public Button[] Buy=new Button[HeroProgress.Count];
        public bool Visible=>panel && panel.isActiveAndEnabled;
        public bool Available=>panel && clicks;
        public SkillBook(GameObject panel,System.Action confirm)
        {
            this.panel=panel.AddComponent<Canvas>();
            clicks=panel.AddComponent<GraphicRaycaster>();
            this.confirm=confirm;
        }
        public void Show(HeroController owner)
        {
            if (!Available) return;
            if (!panel.gameObject.activeSelf) panel.gameObject.SetActive(true);
            hero=owner;
            lastXP=-1; // 重新打开时同步菜单所选配色。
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
                tab.image.color=active?UiBuilder.Highlight:UiBuilder.Raised;
                label.color=active?UiBuilder.Raised:UiBuilder.Highlight;
            }
            Tab(Skills,SkillsTab,SkillsTitle);
            Tab(Gear,GearTab,GearTitle);
            Tab(Boons,BoonsTab,BoonsTitle);
            HeroIcon.gameObject.SetActive(page!=Boons);
            HeroLine.gameObject.SetActive(page!=Boons);
            Bonus.gameObject.SetActive(page!=Boons);
            Promote.gameObject.SetActive(page!=Boons);
            if(page==Boons)RefreshRun();
            Refresh(page==Boons?$"本关已选 {hero.Boons.Picks} 次    ·    可混搭，单项最高三级    ·    重开或换关后清空":
                page==Gear?"三件装备同时生效    ·    每件可强化三级    ·    仅限战役":Help);
        }
        void RefreshRun()
        {
            Empty.gameObject.SetActive(hero.Boons.Picks==0);
            for(int i=0;i<Paths.Length;i++)
            {
                int rank=hero.Boons.SchoolRank(i);
                string state=rank>=2?"已解锁":$"{rank} / 2";
                Paths[i].text=$"{BoonPanel.Schools[i]}   {state}    ·    {BoonPanel.Evolutions[i]}";
            }
            int n=0;
            for(int id=0;id<RunBoons.Count && n<Rows.Length;id++)
            {
                int level=hero.Boons.Rank(id);
                if(level==0)continue;
                var row=Rows[n++];
                row.Root.gameObject.SetActive(true);
                var color=BoonPanel.Colors[id/4];
                row.Root.GetComponent<Image>().color=Color.Lerp(UiBuilder.Surface,color,.1f);
                row.Icon.sprite=UiBuilder.BoonIcon(BoonPanel.Icons[id]);
                row.Icon.color=row.Title.color=row.Value.color=color;
                row.Title.text=$"{BoonPanel.NameOf(id)}   Lv.{level}";
                row.Condition.text=BoonPanel.Descriptions[id];
                row.Value.text=BoonPanel.Bonus(id,level);
                row.Count.text=$"触发  {hero.RunHits(id)} 次";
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
            button.image.color=button.interactable?UiBuilder.Highlight:new Color32(90,90,104,255);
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
                        Marks[i,t].color=t<rank?UiBuilder.Highlight:new Color32(93,97,110,255);
                    string next=rank==HeroProgress.GearCap?"":$"   →   +{p.GearBonus(i)+HeroProgress.GearSteps[i]}";
                    GearLine[i].text=$"{Attributes[i]}   +{p.GearBonus(i)}{next}";
                    Offer(ForgeButtons[i],ForgeTitles[i],"强化",p.GearCost(i),p.XP,true);
                }
            }
            HeroLine.text=$"英雄  Lv.{p.Level}     生命上限  {hero.MaxHealth}     普攻  {hero.AttackPower:0}     反击  {hero.CounterDamage}";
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
                var art=HeroProgress.Stats(hero.Config,i,rank+1);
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
