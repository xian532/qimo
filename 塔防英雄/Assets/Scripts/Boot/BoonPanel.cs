using Game.Gameplay;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Boot
{
    public static partial class UiBuilder
    {
        internal static BoonPanel BuildBoons(Transform canvas, Font font, System.Action<int> select)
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

            Label(root,"Title","选择强化",54,-649,390,258,white,left).fontStyle=FontStyle.Bold;
            panel.Guide=Label(root,"Guide","",25,-55,388,900,pale,left);
            panel.Wave=Label(root,"Wave","",32,598,390,360,Highlight,right);
            Slab(root,mid,0,322,1556,2,new Color32(200,204,215,42));
            for(int i=0;i<panel.Cards.Length;i++)
            {
                int slot=i;
                var c=panel.Cards[i]=new BoonPanel.Card();
                var button=CreateButton(root,"Pick"+i,"",font,Color.white,white,out c.Title);
                button.onClick.AddListener(()=>select(slot));
                Place(button,mid,(i-1)*528,0,500,586);
                var card=button.transform;
                c.Face=button.image;
                c.School=Label(card,"School","",26,-115,238,198,white,left);
                c.Level=Label(card,"Level","",24,115,238,198,pale,right);
                c.Ring=Glyph(card,"ring",mid,0,132,132,Color.white);
                c.Icon=Glyph(card,"fire",mid,0,132,79,Color.white);
                Place(c.Title,mid,0,27,448,68);
                c.Title.fontSize=42;
                c.Title.fontStyle=FontStyle.Bold;
                c.Description=Label(card,"Description","",26,0,-52,450,pale);
                c.Description.lineSpacing=1.13f;
                c.Bonus=Label(card,"Bonus","",27,0,-123,450,white);
                c.Evolution=Label(card,"Evolution","",21,0,-168,448,pale);
                c.Action=Detail(card,"face",mid,0,-228,422,68,Color.white);
                c.Action.type=Image.Type.Sliced;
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

    internal sealed class BoonPanel
    {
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
        static readonly string[] Names={
            "燃刃","余烬迸裂","引燃炮弹","重炮装药",
            "引雷剑","跃电箭","雷霆回击","裂地惊雷",
            "震荡壁垒","战鼓齐鸣","破阵一击","守望战旗"
        };
        internal static readonly string[] Icons={
            "fire","sun","cannon","cannon","sword","bow","shield","sun","shield","wave","sword","gate"
        };
        internal static readonly string[] Descriptions={
            "普攻与横扫点燃敌人\n燃烧持续 3 秒",
            "敌人死亡时爆炸\n波及 2.5 米内的其他敌人",
            "炮塔溅射点燃敌人 3 秒\n引爆已燃目标并刷新燃烧",
            "提高所有炮塔的基础伤害\n每次炮击均生效",
            "普攻或横扫命中主目标时\n连锁至 4 米内另外 2 名敌人",
            "箭塔命中敌人时\n连锁至 4 米内另外 2 名敌人",
            "反击命中敌人时\n连锁至 4 米内另外 3 名敌人",
            "按 Q 施放裂地\n对范围内的敌人追加雷伤",
            "完美格挡时释放冲击波\n击中 4 米内的敌人",
            "完美格挡时强化 6 米内的塔\n持续 5 秒",
            "完美格挡后追加反击伤害\n松开右键，按左键反击",
            "英雄存活时\n强化身边 6 米内的防御塔"
        };
        internal static string Bonus(int id,int level)
        {
            switch(id)
            {
                case 0:return $"每秒 {4*level} 点火伤";
                case 1:return $"爆炸伤害 {10*level}";
                case 2:return $"每秒 {4*level} 火伤   ·   引爆 {10*level} 伤害";
                case 3:return $"炮塔基础伤害 +{6*level}";
                case 4:return $"每个目标 {6*level} 点雷伤";
                case 5:return $"每个目标 {5*level} 点雷伤";
                case 6:return $"每个目标 {14*level} 点雷伤";
                case 7:return $"裂地雷伤 +{16*level}";
                case 8:return $"冲击波伤害 {18*level}";
                case 9:return $"防御塔基础伤害 +{5*level}";
                case 10:return $"反击伤害 +{18*level}";
                default:return $"防御塔基础伤害 +{3*level}";
            }
        }
        public static string NameOf(int id)=>Names[id];
        readonly GameObject root;
        internal readonly Card[] Cards=new Card[3];
        internal Text Wave,Count,Inventory,Guide;

        public BoonPanel(GameObject rootObject){root=rootObject;}
        public void Hide()=>root.SetActive(false);
        public static string InventoryText(RunBoons run)
        {
            var list=new System.Text.StringBuilder();
            for(int id=0;id<RunBoons.Count;id++)
            {
                int rank=run.Rank(id);
                if(rank==0)continue;
                if(list.Length>0)list.Append("     ");
                list.Append(Names[id]).Append(" ×").Append(rank);
            }
            return list.ToString();
        }
        public void Show(RunBoons run,int cleared,int total,string preview)
        {
            Guide.text=string.IsNullOrEmpty(preview)?"任选一项，流派可混搭    ·    仅本关生效":preview;
            Guide.color=string.IsNullOrEmpty(preview)?new Color32(194,199,212,255):UiBuilder.Highlight;
            Wave.text=$"第 {cleared} / {total} 波已清空";
            Count.text=$"本关已选   {run.Picks}";
            Inventory.text=run.Picks>0?InventoryText(run):$"点击卡片或按数字键 1 / 2 / 3 选择。相同强化最多叠加 {RunBoons.Cap} 级。";
            for(int slot=0;slot<Cards.Length;slot++)
            {
                int id=run.Offer(slot),rank=run.Rank(id);
                var c=Cards[slot];
                var color=Colors[id/4];
                c.Face.color=Color.Lerp(UiBuilder.Surface,color,.13f);
                c.School.color=c.Icon.color=c.Action.color=c.Bonus.color=color;
                c.Ring.color=Color.Lerp(UiBuilder.Surface,color,.38f);
                c.School.text=Schools[id/4];
                c.Level.text=rank==0?"新强化   Lv.1":$"Lv.{rank}   →   Lv.{rank+1}";
                c.Icon.sprite=UiBuilder.BoonIcon(Icons[id]);
                c.Title.text=Names[id];
                c.Description.text=Descriptions[id];
                c.Bonus.text=Bonus(id,rank+1);
                int school=id/4;
                int count=run.SchoolRank(school);
                c.Evolution.text=count==0?$"本派选 2 次，三级{Towers[school]}可进化":
                    count==1?$"选后解锁   ·   三级{Towers[school]}进化为{Evolutions[school]}":$"已解锁   ·   {Evolutions[school]}";
                c.Evolution.color=count==1?color:new Color32(194,199,212,255);
            }
            root.transform.SetAsLastSibling();
            root.SetActive(true);
        }
    }
}
