using Game.Gameplay;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Boot
{
    public static partial class UiBuilder
    {
        internal static BoonPanel BuildBoons(Transform canvas, Font font)
        {
            var mid=Vector2.one*.5f;
            var veil=CreateImage(canvas,"BoonPanel",new Color32(7,10,16,197));
            veil.raycastTarget=true;
            veil.rectTransform.anchorMin=Vector2.zero;
            veil.rectTransform.anchorMax=Vector2.one;
            veil.rectTransform.offsetMin=veil.rectTransform.offsetMax=Vector2.zero;
            var root=Plate(veil.transform,mid,0,0,1680,954,Color.white).transform;
            var panel=new BoonPanel(veil.gameObject);
            var white=new Color32(250,248,241,255);
            var pale=new Color32(194,199,212,255);
            const TextAnchor left=TextAnchor.MiddleLeft, right=TextAnchor.MiddleRight;
            Text Label(Transform parent,string name,string text,int size,float x,float y,float width,
                Color color,TextAnchor align=TextAnchor.MiddleCenter)
            {
                var label=CreateText(parent,name,text,size,align,color,font);
                Place(label,mid,x,y,width,size*1.6f);
                return label;
            }

            Label(root,"Title","选择强化",54,-635,390,258,Highlight,left).fontStyle=FontStyle.Bold;
            panel.Guide=Label(root,"Guide","",25,-55,388,900,pale,left);
            panel.Wave=Label(root,"Wave","",32,598,390,360,Highlight,right);
            Slab(root,mid,0,322,1556,2,new Color32(200,204,215,42));
            for(int i=0;i<panel.Cards.Length;i++)
            {
                var c=panel.Cards[i]=new BoonPanel.Card();
                var button=CreateButton(root,"Pick"+i,"",font,Color.white,white,out c.Title);
                Place(button,mid,(i-1)*528,0,500,586);
                var card=button.transform;
                c.Face=button.image;
                c.School=Label(card,"School","",26,-115,238,198,white,left);
                c.Level=Label(card,"Level","",24,115,238,198,pale,right);
                c.Ring=Art(card,"tablet",0,132,137,144);
                c.Icon=Glyph(card,"fire",mid,0,132,79,Color.white);
                Place(c.Title,mid,0,27,448,68);
                c.Title.fontSize=42;
                c.Title.fontStyle=FontStyle.Bold;
                c.Description=Label(card,"Description","",26,0,-52,450,pale);
                c.Description.lineSpacing=1.13f;
                c.Bonus=Label(card,"Bonus","",27,0,-123,450,white);
                c.Evolution=Label(card,"Evolution","",21,0,-168,448,pale);
                c.Action=Detail(card,"face",mid,0,-228,422,68,Color.white);
                Skin(c.Action,"gold");
                Label(card,"Key",$"[ {i+1} ]    选择",26,0,-228,422,Ink).fontStyle=FontStyle.Bold;
            }
            Slab(root,mid,0,-322,1556,2,new Color32(200,204,215,42));
            panel.Count=Label(root,"Count","",26,-681,-393,194,Highlight,left);
            panel.Inventory=Label(root,"Inventory","",24,110,-393,1336,pale,left);
            panel.Inventory.resizeTextForBestFit=true;
            panel.Inventory.resizeTextMinSize=18;
            panel.Inventory.resizeTextMaxSize=24;
            panel.Inventory.horizontalOverflow=HorizontalWrapMode.Wrap;
            panel.Inventory.rectTransform.sizeDelta=new Vector2(1336,90);
            panel.Hide();
            return panel;
        }

        internal static Sprite BoonIcon(string id)=>Ornament(id);
    }

    [System.Serializable]
    internal sealed class BoonPanel
    {
        [System.Serializable]
        internal sealed class Card
        {
            public Image Face,Icon,Ring,Action;
            public Text Title,School,Level,Description,Bonus,Evolution;
        }

        internal static readonly string[] Schools={"烈焰爆破","雷霆连锁","反击统帅"};
        internal static readonly string[] Evolutions={"熔火炮塔","风暴箭塔","寒霜哨塔"};
        internal static readonly string[] Towers={"炮塔","箭塔","冰塔"};
        internal static readonly string[] EvolutionDetails={"炮弹溅射半径 +0.75 米","每第三箭额外连锁 1 人，造成 12 雷伤","命中点 3 米内群体减速 40%，持续 1.5 秒"};
        internal static readonly Color[] Colors={
            new Color32(255,157,91,255),new Color32(111,213,255,255),new Color32(255,213,123,255)
        };
        internal static readonly string[] Qualities={"普通","稀有","史诗","传说"};
        internal static readonly Color[] QualityColors={
            new Color32(223,224,231,255),new Color32(110,205,255,255),
            new Color32(223,158,255,255),new Color32(255,195,69,255)
        };
        static readonly (Fusion id,string title,string effect)[] Fusions={
            (Fusion.Triad,"三相共鸣","全塔攻速 +10%"),
            (Fusion.ThunderShell,"雷火轰鸣","炮击连锁 2 人，各 10 雷伤"),
            (Fusion.ColdFire,"寒焰蚀骨","全塔对减速目标伤害 +5"),
            (Fusion.StormGuard,"霜电之矢","箭塔减速 25%，持续 1.5 秒")
        };

        internal static string FusionText(Fusion active,bool details)
        {
            string text="";
            foreach(var f in Fusions)
            {
                if((active&f.id)==0)continue;
                if(text.Length>0)text+="    /    ";
                text+=f.title;
                if(details)text+="  "+f.effect;
            }
            return text;
        }

        [SerializeField] GameObject root;
        public GameObject Root=>root;
        internal void Connect(System.Action<int> select)
        {
            for(int i=0;i<Cards.Length;i++)
            {
                int slot=i;
                Cards[i].Face.GetComponent<Button>().onClick.AddListener(()=>select(slot));
            }
        }
        [SerializeField] internal Card[] Cards=new Card[3];
        public Text Wave,Count,Inventory,Guide;

        public BoonPanel(GameObject rootObject){root=rootObject;}
        public void Hide()=>root.SetActive(false);
        public static string InventoryText(RunBoons run)
        {
            if(run.Picks>5)
                return $"{run.Picks} 次    ·    {Schools[0]} {run.SchoolRank(0)}    /    {Schools[1]} {run.SchoolRank(1)}    /    {Schools[2]} {run.SchoolRank(2)}"+
                    (run.Active==Fusion.None?"":"    ·    "+FusionText(run.Active,false));
            var list=new System.Text.StringBuilder();
            for(int id=0;id<RunBoons.Count;id++)
            {
                int rank=run.Rank(id);
                if(rank==0)continue;
                if(list.Length>0)list.Append("     ");
                list.Append(BoonCatalog.Get(id).Name).Append(" ×").Append(rank);
            }
            if(run.Active!=Fusion.None)list.Append("     融合 · ").Append(FusionText(run.Active,false));
            return list.ToString();
        }
        public void Show(RunBoons run,int cleared,int total,string preview,WaveManager waves=null)
        {
            Guide.text=string.IsNullOrEmpty(preview)?"任选一项，仅本关生效    ·    混搭流派可发现隐藏融合":preview;
            Guide.color=string.IsNullOrEmpty(preview)?new Color32(194,199,212,255):UiBuilder.Highlight;
            Wave.text=waves && waves.Endless ? $"无尽  ·  守住 {cleared} 波" : $"第 {cleared} / {total} 波已清空";
            Count.text=$"本关已选   {run.Picks}";
            Inventory.text=run.Picks>0?InventoryText(run):$"点击或按 1 / 2 / 3 选择     ·     {RunBoons.Count} 种强化，单项最高 {RunBoons.Cap} 级     ·     普通 / 稀有 / 史诗 / 传说";
            if(cleared>0 && (cleared<total || (waves && waves.Endless)))
                Inventory.text+="\n"+(waves ? waves.PressureAt(cleared) : WavePressure.At(cleared)).Preview;
            for(int slot=0;slot<Cards.Length;slot++)
            {
                int id=run.Offer(slot);
                var c=Cards[slot];
                c.Face.gameObject.SetActive(id>=0);
                if(id<0)continue;
                int rank=run.Rank(id);
                ref readonly var item=ref BoonCatalog.Get(id);
                int school=item.School,tier=(int)item.Quality;
                var color=QualityColors[tier];
                c.Face.color=Color.Lerp(Color.white,color,.28f);
                c.School.color=c.Icon.color=Colors[school];
                c.Level.color=c.Title.color=c.Bonus.color=color;
                c.Ring.color=Color.Lerp(Color.white,color,.55f);
                c.School.text=Schools[school];
                c.Level.text=Qualities[tier]+(rank==0?"   Lv.1":$"   Lv.{rank} → {rank+1}");
                c.Icon.sprite=UiBuilder.BoonIcon(item.Icon);
                c.Title.text=item.Name;
                c.Description.text=item.Description;
                c.Bonus.text=item.Bonus(rank+1);
                int count=run.SchoolRank(school);
                bool secret=run.PreviewFusion(school)!=Fusion.None;
                c.Evolution.text=secret ? (count==1?$"隐藏融合 ？  +  {Evolutions[school]}":"选后发现隐藏融合 ？") :
                    count==0?$"本派选 2 次，三级{Towers[school]}可进化":
                    count==1?$"选后解锁   ·   三级{Towers[school]}进化为{Evolutions[school]}":$"已解锁   ·   {Evolutions[school]}";
                c.Evolution.color=secret?UiBuilder.Highlight:count==1?Colors[school]:new Color32(194,199,212,255);
            }
            root.transform.SetAsLastSibling();
            root.SetActive(true);
        }
    }
}
