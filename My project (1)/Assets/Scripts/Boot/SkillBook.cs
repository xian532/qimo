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
            var root=Slab(rect,middle,0,0,1180,720,new Color32(16,30,43,255)).transform;
            var book=new SkillBook(veil.gameObject,confirm);
            Text Label(string message,int size,float x,float y,float w,Color color,TextAnchor align=TextAnchor.MiddleLeft)
            {
                var t=CreateText(root,"Label",message,size,align,color,font);
                Place(t,middle,x,y,w,42);
                return t;
            }
            Button Action(string id,string title,float x,float y,float width,UnityEngine.Events.UnityAction run,Color tint)
            {
                var b=CreateButton(root,id,title,font,tint,TextLight,out var caption);
                caption.fontSize=21;
                Place(b,middle,x,y,width,53);
                b.onClick.AddListener(run);
                return b;
            }
            Slab(root,middle,0,358,1180,4,Brass);
            Label("守望者  /  技能库",36,-322,299,440,Brass).fontStyle=FontStyle.Bold;
            book.Wallet=Label("",25,142,299,350,TextLight,TextAnchor.MiddleRight);
            Action("CloseBook","返回战场   K",447,299,190,close,Sea);
            var slate=new Color32(30,49,65,255);
            Slab(root,middle,0,189,1084,116,slate);
            Slab(root,middle,-539,189,6,116,Brass);
            book.HeroLine=Label("",26,-111,212,804,TextLight);
            Label("每级增加 20 点生命上限和 2 点普攻伤害",20,-118,166,790,Brass);
            book.Promote=Action("Promote","",388,189,256,book.PromoteHero,Sea);
            string[] detail={"震击周围敌人，引爆 7 米内的地刺","冰封周围敌人，降低 70% 移速","轰击 10 米内最近的敌人及其周围","立即恢复自身生命，满血不消耗冷却"};
            for(int i=0;i<HeroProgress.Count;i++)
            {
                int slot=i;
                float x=i%2==0?-277:277;
                float y=i<2?17:-178;
                Color color=ArtColors[i];
                Slab(root,middle,x,y,530,176,slate);
                Slab(root,middle,x-262,y,6,176,color);
                var gem=Slab(root,middle,x-215,y+42,39,39,color);
                gem.transform.localRotation=Quaternion.Euler(0,0,45);
                Label(HeroProgress.Keys[i].ToString(),24,x-215,y+42,60,Ink,TextAnchor.MiddleCenter).fontStyle=FontStyle.Bold;
                book.Title[i]=Label("",26,x-65,y+42,212,color);
                book.Buy[i]=Action("Train"+i,"",x+131,y+42,224,()=>book.Train(slot),Sea);
                Label(detail[i],21,x+3,y-12,480,TextLight);
                book.Detail[i]=Label("",19,x+3,y-53,480,color);
            }
            book.Footer=Label("",20,-183,-313,718,TextDim);
            book.Exchange=Action("Exchange","2 晶石换 15 经验",393,-313,298,book.Convert,Sea);
            book.Hide();
            return book;
        }
    }

    internal sealed class SkillBook
    {
        readonly Canvas panel;
        readonly GraphicRaycaster clicks;
        int lastXP=-1,lastCrystals=-1, lastLevel=-1, lastRanks=-1;
        const string Help="战斗暂停中    /    K 或 Esc 返回战场    /    进度自动保存";
        readonly System.Action confirm;
        HeroController hero;
        public Text Wallet,HeroLine,Footer;
        public Button Promote,Exchange;
        public Text[] Title=new Text[HeroProgress.Count],Detail=new Text[HeroProgress.Count];
        public Button[] Buy=new Button[HeroProgress.Count];
        public bool Visible=>panel.enabled;
        public SkillBook(GameObject panel,System.Action confirm)
        {
            this.panel=panel.AddComponent<Canvas>();
            clicks=panel.AddComponent<GraphicRaycaster>();
            this.confirm=confirm;
        }
        public void Show(HeroController owner)
        {
            hero=owner;
            var p=hero.Progress;
            int ranks=0;
            for(int i=0;i<HeroProgress.Count;i++) ranks=ranks*4+p.Rank(i);
            if(p.XP!=lastXP || GameEconomy.Crystals!=lastCrystals || p.Level!=lastLevel || ranks!=lastRanks)
            {
                Refresh(Help);
                lastXP=p.XP; lastCrystals=GameEconomy.Crystals;
                lastLevel=p.Level; lastRanks=ranks;
            }
            else Footer.text=Help;
            panel.enabled=true;
            clicks.enabled=true;
        }
        public void Hide()
        {
            clicks.enabled=false;
            panel.enabled=false;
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
            lastXP=-1;
            confirm();
            Refresh(message+"    /    已保存    ·    K 返回");
        }

        static void Offer(Button button,string verb,int cost,int balance)
        {
            button.interactable=cost>0 && balance>=cost;
            button.image.color=button.interactable?new Color32(24,115,113,255):new Color32(56,69,84,255);
            button.GetComponentInChildren<Text>().text=cost<0?"已满级":$"{verb}   {cost} 经验";
        }

        void Refresh(string message)
        {
            var p=hero.Progress;
            Wallet.text=$"经验  {p.XP}      晶石  {GameEconomy.Crystals}";
            HeroLine.text=$"英雄   Lv.{p.Level}        生命上限   {hero.MaxHealth}        普攻   {hero.AttackPower:0}";
            Footer.text=message;
            Offer(Promote,"升级英雄",p.LevelCost,p.XP);
            Exchange.interactable=GameEconomy.Crystals>=2;
            for(int i=0;i<HeroProgress.Count;i++)
            {
                int rank=p.Rank(i);
                Title[i].text=HeroProgress.Names[i]+(rank==0?"   未学":"   Lv."+rank);
                Offer(Buy[i],rank==0?"学习":"强化",p.Cost(i),p.XP);
                var art=HeroProgress.Stats(hero.Config,i,rank+1);
                string power=i==0?Mathf.RoundToInt(art.Power*1.6f).ToString():art.Power.ToString("0");
                string info=i==3?$"恢复 {power}":$"伤害 {power}   范围 {art.Radius:0.#} 米";
                if(i==1)info+=$"   持续 {art.Duration} 秒";
                string prefix=rank==0?"初阶":rank==HeroProgress.MaxRank?"当前":"下级";
                Detail[i].text=$"{prefix}   {info}   冷却 {art.Cooldown:0.#} 秒";
            }
        }
    }
}