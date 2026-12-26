using Game.Data;
using Game.UI;
using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

namespace Game.Boot
{
    // 场景保存控件和布局。运行时只接入事件与实时数据。
    [DisallowMultipleComponent, RequireComponent(typeof(Canvas))]
    public sealed class SceneCanvas : MonoBehaviour
    {
        public HudController hud;
        public StartScreen menu;
        public EndScreen result;
        public GameObject pause, tools;
        public Button resume, restart, back;
        public Text relic, focus;
        public RectTransform action, marker;
        [SerializeField] internal SkillBook book;
        [SerializeField] internal BoonPanel draft;
        public HudController.HudRefs combat;
        public StartScreen.StartScreenRefs main;
        public EndScreen.EndScreenRefs end;
        public SaveSlotPanel.Refs saves;
        public Button[] palettes=new Button[3];
        public Button settingsExit, savesExit, guide, reset;
        public Text resetCaption;
        public Slider music, effects;
        public Text musicValue, effectsValue;
        public List<Graphic> accents=new List<Graphic>();
        public List<Image> frames=new List<Image>(), highlights=new List<Image>(), shades=new List<Image>();
        public List<Color> shadeTints=new List<Color>();

        public static SceneCanvas Create(LevelConfig[] levels,Font font)
        {
            var root=UiBuilder.CreateCanvas("Canvas",0);
            var ui=root.gameObject.AddComponent<SceneCanvas>();
            var t=root.transform;
            ui.hud=UiBuilder.BuildHud(t,font);
            ui.relic=UiBuilder.BuildRelicPrompt(ui.hud.transform,font);
            ui.hud.gameObject.AddComponent<Canvas>();
            ui.hud.gameObject.AddComponent<GraphicRaycaster>();
            ui.action=UiBuilder.BuildActionHud(ui.hud.transform,font,out ui.focus,out ui.marker);
            ui.tools=ui.hud.transform.Find("BuildTools").gameObject;
            ui.book=UiBuilder.BuildBook(t,font);
            ui.draft=UiBuilder.BuildBoons(t,font);
            ui.menu=UiBuilder.BuildStartScreen(t,font,levels);
            ui.result=UiBuilder.BuildEndScreen(t,font);
            ui.pause=UiBuilder.BuildPauseScreen(t,font,out ui.resume,out ui.restart);
            ui.back=ui.pause.transform.Find("Return").GetComponent<Button>();
            ui.ShowPage(0);
            return ui;
        }

        internal void Connect(UnityEngine.Events.UnityAction close,System.Action confirm,System.Action<int> choose)
        {
            ShowPage(0);
            combat.HeroHealthText.text=string.Empty;
            for(int i=0;i<book.Buy.Length;i++)book.BuyCaptions[i].text=string.Empty;
            book.PromoteCaption.text=string.Empty;
            UiBuilder.ConnectSettings(this);
            hud.Bind(combat);
            for(int i=0;i<combat.Spells.Length;i++)
            {
                int slot=i;
                combat.Spells[i].onClick.AddListener(()=>Game.Core.GameEconomy.Hero.TryCast(slot));
            }
            book.Connect(close,confirm);
            book.Hide();
            draft.Connect(choose);
            main.SlotPanel.Bind(saves);
            menu.Bind(main);
            result.Bind(end);
        }

        // 预览页只切换可见性，运行时始终从主菜单开始。
        public Transform ShowPage(int page)
        {
            var pages=new[]{menu.gameObject,main.HelpPanel,main.SettingsPanel,main.SavePanel,
                hud.gameObject,book.Skills.gameObject,book.Gear.gameObject,book.Boons.gameObject,
                draft.Root,result.gameObject,pause};
            for(int i=0;i<pages.Length;i++) pages[i].SetActive(i==page || (i==0 && page<=3));
            bool growth=page>=5 && page<=7;
            book.Root.SetActive(growth);
            book.Root.GetComponent<Canvas>().enabled=true;
            book.Portrait.SetActive(page!=7);
            book.HeroLine.gameObject.SetActive(page!=7);
            book.Bonus.gameObject.SetActive(page!=7);
            book.Promote.gameObject.SetActive(page!=7);
            action.gameObject.SetActive(false);
            return pages[page].transform;
        }

#if UNITY_EDITOR
        // 仅在用户点击预览时填入示例。使用已保存的图标，场景重开后仍能编辑。
        public void PreviewFusionDraft()
        {
            var run=new Game.Gameplay.RunBoons(14);
            foreach(int school in new[]{0,1,2,0})
            {
                run.Draw();
                run.Pick(school);
            }
            run.Draw();
            int index=draft.Root.transform.GetSiblingIndex();
            draft.Show(run,5,6,"首领来袭    ·    金冠先锋同行");
            draft.Root.transform.SetSiblingIndex(index);
            foreach(var card in draft.Cards)
            {
                var asset=UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/WatchUI/"+card.Icon.sprite.name+".asset");
                if(asset)card.Icon.sprite=asset;
            }
        }

        public void SetPreviewValues()
        {
            hud.Bind(combat);
            combat.HeroHealthText.text="守望者    200 / 200";
            combat.WaveText.text="第 1 / 6 波";
            combat.GoldText.text="350";
            combat.CrystalText.text="8";
            book.Wallet.text="经验  120     晶石  8";
            book.HeroLine.text="守望者  Lv.1\n生命上限  200\n普攻  16    反击  56";
            book.PromoteCaption.text="升级英雄";
            for(int i=0;i<book.Buy.Length;i++)
            {
                book.BuyCaptions[i].text="强化";
                book.Rank[i].text="Lv.1";
            }
            foreach(var label in book.ForgeTitles)label.text="强化";
            foreach(var row in book.Rows)row.Root.gameObject.SetActive(false);
            foreach(var row in saves.Rows)
            {
                row.Badge.SetActive(false);
                row.Name.text="存档 "+(System.Array.IndexOf(saves.Rows,row)+1);
                row.Info.text="等级 1 · 经验 0 · 通关 0 关";
            }
            var run=new Game.Gameplay.RunBoons();
            run.Draw();
            draft.Show(run,1,6,"");
            result.Bind(end);
            result.Show(true,48,0,384,"余烬前哨","下一关",true,260,5,3,"");
            for(int i=0;i<main.LevelButtons.Length;i++)
                main.LevelButtons[i].transform.Find("Selected").gameObject.SetActive(i==0);
            ShowPage(0);
        }
#endif
    }
}
