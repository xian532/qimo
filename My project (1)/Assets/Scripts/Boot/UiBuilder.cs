using Game.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game.Boot
{
    /// <summary>
    /// 运行期 UI 装配器：用代码搭出开始界面 / HUD / 结束界面 / 暂停面板。
    /// 全部基于 Canvas + RectTransform + EventSystem（指导书 UI 模块硬性要求），
    /// 使用内置 uGUI Text，避免依赖 TMP Essentials 的额外导入步骤。
    /// </summary>
    // @trace UI-001, UI-002, UI-003, PLAT-001
    public static partial class UiBuilder
    {
        // 配色取自策划案 9.2 色彩板
        private static readonly Color PanelColor = new Color(0.14f, 0.11f, 0.20f, 0.92f);
        private static readonly Color PanelSoft = new Color(0.14f, 0.11f, 0.20f, 0.72f);
        private static readonly Color Accent = new Color(0.91f, 0.51f, 0.23f);
        private static readonly Color Teal = new Color(0.25f, 0.85f, 0.78f);
        private static readonly Color Danger = new Color(0.85f, 0.26f, 0.18f);
        private static readonly Color TextLight = new Color(0.90f, 0.92f, 0.96f);
        private static readonly Color TextDim = new Color(0.66f, 0.69f, 0.76f);

        private static Sprite _whiteSprite;

        private static Sprite WhiteSprite
        {
            get
            {
                if (_whiteSprite == null)
                {
                    var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                    tex.SetPixel(0, 0, Color.white);
                    tex.Apply();
                    _whiteSprite = Sprite.Create(tex, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f), 1f);
                    _whiteSprite.name = "EW_White";
                }
                return _whiteSprite;
            }
        }

        /// <summary>取一个可显示中文的系统字体；失败时回退到引擎内置字体。</summary>
        public static Font ResolveFont()
        {
            var font = Font.CreateDynamicFontFromOSFont(
                new[] { "Microsoft YaHei", "微软雅黑", "SimHei", "SimSun", "Arial" }, 22);
            if (font != null) return font;

            var legacy = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (legacy != null) return legacy;
            return Resources.GetBuiltinResource<Font>("Arial.ttf");
        }

        /// <summary>创建主画布：1920×1080 参考分辨率等比缩放（策划案 PLAT-001）。</summary>
        public static Canvas CreateCanvas(string name, int sortingOrder)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;

            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.35f;

            go.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        /// <summary>确保场景里有 EventSystem（没有就建一个）。</summary>
        public static EventSystem EnsureEventSystem()
        {
            var existing = Object.FindObjectOfType<EventSystem>();
            if (existing != null) return existing;

            var go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();
            go.AddComponent<StandaloneInputModule>();
            return go.GetComponent<EventSystem>();
        }

        // ------------------------------------------------------------------
        // 基础控件
        // ------------------------------------------------------------------

        private static RectTransform CreateRect(Transform parent, string name,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
            return rect;
        }

        private static Image CreateImage(Transform parent, string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.sprite = WhiteSprite;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static Text CreateText(Transform parent, string name, string content, int fontSize,
            TextAnchor anchor, Color color, Font font)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var text = go.GetComponent<Text>();
            text.font = font;
            text.text = content;
            text.fontSize = fontSize;
            text.alignment = anchor;
            text.color = color;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        private static Button CreateButton(Transform parent, string name, string label, Font font,
            Color background, Color foreground, out Text labelText)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);

            var image = go.GetComponent<Image>();
            image.sprite = WhiteSprite;
            image.color = background;

            var button = go.GetComponent<Button>();
            button.targetGraphic = image;
            button.navigation = new Navigation { mode=Navigation.Mode.None };

            labelText = CreateText(go.transform, "Label", label, 22, TextAnchor.MiddleCenter, foreground, font);
            var rect = labelText.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            return button;
        }

        /// <summary>创建一条左下角锚定的血条，返回填充图片（fillAmount 可直接驱动）。</summary>
        private static Image CreateBar(Transform parent, string name, Vector2 anchor, Vector2 size,
            Color background, Color fill)
        {
            var root = CreateRect(parent, name, anchor, anchor, Vector2.zero, size);
            var bg = CreateImage(root, "Background", background);
            bg.rectTransform.anchorMin = Vector2.zero;
            bg.rectTransform.anchorMax = Vector2.one;
            bg.rectTransform.offsetMin = Vector2.zero;
            bg.rectTransform.offsetMax = Vector2.zero;

            var fillImage = CreateImage(bg.transform, "Fill", fill);
            fillImage.type = Image.Type.Filled;
            fillImage.fillMethod = Image.FillMethod.Horizontal;
            fillImage.fillOrigin = (int)Image.OriginHorizontal.Left;
            fillImage.fillAmount = 1f;
            fillImage.rectTransform.anchorMin = Vector2.zero;
            fillImage.rectTransform.anchorMax = Vector2.one;
            fillImage.rectTransform.offsetMin = new Vector2(2f, 2f);
            fillImage.rectTransform.offsetMax = new Vector2(-2f, -2f);
            return fillImage;
        }

        // ------------------------------------------------------------------
        // HUD
        // ------------------------------------------------------------------

        /// <summary>搭建战斗 HUD：英雄血条、基地血条、双资源、波次、技能、建造面板。</summary>
        static void Place(Component c,Vector2 anchor,float x,float y,float w,float h)
        {
            var r=c.GetComponent<RectTransform>();
            r.anchorMin=r.anchorMax=anchor;
            r.sizeDelta=new Vector2(w,h);
            r.anchoredPosition=new Vector2(x,y);
        }
        static readonly Color Ink=new Color32(17,29,42,237);
        static readonly Color Brass=new Color32(255,198,103,255);
        static readonly Color Sea=new Color32(31,77,85,246);
        static Image Slab(Transform p,Vector2 anchor,float x,float y,float w,float h,Color c)
        {
            var s=CreateImage(p,"Panel",c);Place(s,anchor,x,y,w,h);return s;
        }
        public static RectTransform BuildActionHud(Transform parent, Font font, out Text prompt, out RectTransform mark)
        {
            var root = CreateRect(parent,"ActionView",Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero);
            var br = Vector2.right;
            Slab(root,br,-272,61,496,76,Ink);
            Slab(root,br,-27,61,6,76,Brass);
            prompt = CreateText(root,"Focus","",22,TextAnchor.MiddleCenter,Brass,font);
            Place(prompt,br,-272,76,478,34);
            var line = CreateText(root,"CameraControls","滚轮  远近      V  俯视建塔      Esc  暂停",18,TextAnchor.MiddleCenter,TextLight,font);
            Place(line,br,-272,44,478,30);
            var center = new Vector2(.5f,.5f);
            mark = CreateRect(root,"LockMarker",center,center,Vector2.zero,Vector2.zero);
            mark.localRotation = Quaternion.Euler(0,0,45);
            Slab(mark,center,0,0,18,18,Ink);
            Slab(mark,center,0,0,14,14,Brass);
            Slab(mark,center,0,0,8,8,Ink);
            Slab(mark,center,0,0,4,4,Color.white);
            mark.gameObject.SetActive(false);
            root.gameObject.SetActive(false);
            return root;
        }

        public static HudController BuildHud(Transform canvasRoot, Font font)
        {
            var root=CreateRect(canvasRoot,"HUD",Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero);
            var refs=new HudController.HudRefs();
            var tl=Vector2.up;var tr=Vector2.one;var top=new Vector2(.5f,1);var bottom=new Vector2(.5f,0);
            Text Label(string name,string value,Vector2 a,float x,float y,float width,int size,Color tint)
            {
                var t=CreateText(root,name,value,size,TextAnchor.MiddleCenter,tint,font);
                Place(t,a,x,y,width,38);return t;
            }
            Button Key(string name,string value,Vector2 a,float x,float y,float w,Color color,out Text label)
            {
                var b=CreateButton(root,name,value,font,color,TextLight,out label);
                label.fontSize=21;
                Place(b,a,x,y,w,48);return b;
            }
            Image Meter(string name,Vector2 a,float x,float y,float width,float height,Color tint)
            {
                var f=CreateBar(root,name,a,new Vector2(width,height),new Color(.03f,.06f,.09f,.97f),tint);
                Place(f.transform.parent.parent,a,x,y,width,height);
                return f;
            }
            Slab(root,tl,206,-69,364,98,Ink);
            Slab(root,tl,27,-69,6,98,Brass);
            refs.HeroHealthFill=Meter("HeroHealth",tl,208,-46,324,31,new Color32(178,57,41,255));
            refs.HeroHealthText=Label("HeroHealthText","",tl,208,-46,324,19,Color.white);
            refs.BaseHealthFill=Meter("BaseHealth",tl,208,-89,324,31,new Color32(19,125,131,255));
            refs.BaseHealthText=Label("BaseHealthText","",tl,208,-89,324,19,Color.white);
            Slab(root,tr,-190,-50,332,60,Ink);
            refs.GoldText=Label("GoldText","",tr,-264,-50,158,24,Brass);
            refs.CrystalText=Label("CrystalText","",tr,-107,-50,144,24,Teal);
            Slab(root,top,0,-60,474,80,Ink);
            refs.WaveText=Label("WaveText","",top,0,-41,440,23,Brass);
            refs.PreviewText=Label("PreviewText","",top,0,-76,452,19,TextLight);
            refs.PreviewText.horizontalOverflow=HorizontalWrapMode.Wrap;
            refs.PreviewText.resizeTextForBestFit=true;
            refs.PreviewText.resizeTextMinSize=12;refs.PreviewText.resizeTextMaxSize=19;
            refs.WaveProgressFill=Meter("WaveProgress",top,0,-103,474,8,Brass);
            refs.CastMeter=Meter("StrikeTiming",top,0,-116,474,12,Teal);
            refs.CastMeter.transform.parent.parent.gameObject.SetActive(false);
            refs.TrialStats=Label("TrialStats","",tr,-190,-50,316,20,Brass);
            refs.TrialStats.gameObject.SetActive(false);
            Slab(root,Vector2.zero,282,87,516,128,Ink);
            refs.Book=Key("Book","K   技能库",Vector2.zero,105,119,140,Sea,out _);
            refs.XP=Label("Experience","",Vector2.zero,260,119,165,20,Brass);
            refs.Guard=Label("Block","右键  格挡",Vector2.zero,434,119,195,20,Teal);
            refs.Reward=Label("Reward","",Vector2.zero,264,178,300,25,Brass);
            refs.Reward.gameObject.AddComponent<Shadow>();
            refs.State=Label("SoulState","",top,0,-164,820,31,Teal);
            refs.State.gameObject.AddComponent<Shadow>();
            for(int i=0;i<Game.Gameplay.HeroProgress.Count;i++)
            {
                int slot=i;
                float x=94+i*126;
                var b=Key("Cast"+i,"",Vector2.zero,x,66,118,Sea,out refs.Captions[i]);
                refs.Captions[i].fontSize=19;
                b.onClick.AddListener(()=>Game.Core.GameEconomy.Hero.TryCast(slot));
                refs.Spells[i]=b;
                refs.Bars[i]=Meter("Ready"+i,Vector2.zero,x,40,118,8,ArtColors[i]);
            }
            var br=Vector2.right;
            var tools = CreateRect(root,"BuildTools",Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero);
            Slab(tools,br,-342,61,636,76,Ink);
            refs.BuildArrowButton=Key("BuildArrow","1   箭塔 100",br,-575,61,140,Sea,out _);
            refs.BuildCannonButton=Key("BuildCannon","2   炮塔 160",br,-427,61,140,Sea,out _);
            refs.BuildFrostButton=Key("BuildFrost","3   冰塔 140",br,-279,61,140,Sea,out _);
            refs.UpgradeButton=Key("Upgrade","升级塔",br,-120,61,162,Ink,out refs.UpgradeButtonText);
            refs.UpgradeButtonText.fontSize=18;
            foreach (var button in new[] { refs.BuildArrowButton, refs.BuildCannonButton, refs.BuildFrostButton, refs.UpgradeButton })
                button.transform.SetParent(tools,false);
            var status=Label("ActionStatus","",bottom,-60,59,404,19,Color.white);
            status.gameObject.AddComponent<Shadow>();
            refs.InteractionHint=Label("InteractionHint","",bottom,0,197,800,22,Color.white);
            refs.InteractionHint.gameObject.AddComponent<Shadow>();
            var hud = root.gameObject.AddComponent<HudController>();
            hud.Bind(refs);
            return hud;
        }

        // ------------------------------------------------------------------
        // 开始界面
        // ------------------------------------------------------------------

        public static StartScreen BuildStartScreen(Transform canvasRoot, Font font, string[] levelNames)
        {
            var root = CreateRect(canvasRoot, "StartScreen", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            var refs = new StartScreen.StartScreenRefs();
            var left=new Vector2(0,.5f);
            Slab(root,left,303,0,606,2300,new Color32(11,24,37,238));
            Slab(root,left,607,0,2,2300,new Color32(218,162,86,145));
            var mark=CreateText(root,"Campaign","E M B E R    /    W A T C H",21,TextAnchor.MiddleCenter,Brass,font);
            Place(mark,left,302,346,470,44);
            refs.TitleText=CreateText(root,"Title","余烬守望",88,TextAnchor.MiddleCenter,new Color32(255,240,208,255),font);
            refs.TitleText.fontStyle=FontStyle.Bold;
            Place(refs.TitleText,left,302,255,560,124);
            refs.SubtitleText=CreateText(root,"Subtitle","暮 谷 战 役     /     选 择 防 线",21,TextAnchor.MiddleCenter,Teal,font);
            Place(refs.SubtitleText,left,302,150,490,42);
            refs.LevelButtons=new Button[3];refs.LevelLabels=new Text[3];
            for(int i=0;i<3;i++)
            {
                string label=levelNames!=null && i<levelNames.Length?levelNames[i]:"关卡 "+(i+1);
                refs.LevelButtons[i]=CreateButton(root,"Level"+(i+1),"0"+(i+1)+"      "+label,font,Ink,TextLight,out refs.LevelLabels[i]);
                Place(refs.LevelButtons[i],left,302,58-i*81,410,67);
                refs.LevelLabels[i].fontSize=26;
            }
            refs.StartButton=CreateButton(root,"Start","出 战     /     ENTER",font,Brass,Ink,out _);
            Place(refs.StartButton,left,302,-244,410,76);
            refs.HelpButton=CreateButton(root,"Help","操作说明",font,Sea,TextLight,out _);
            Place(refs.HelpButton,left,194,-340,194,55);
            refs.TrialButton=CreateButton(root,"Trial","首领试炼",font,new Color32(119,50,39,255),Brass,out _);
            Place(refs.TrialButton,left,410,-340,194,55);
            var note=CreateText(root,"TrialNote","试炼可直接挑战余烬领主，战役进度不变",18,TextAnchor.MiddleCenter,TextLight,font);
            Place(note,left,302,-397,510,35);
            var helpPanel=CreateRect(root,"HelpPanel",Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero);
            var mid=new Vector2(.5f,.5f);
            var curtain=Slab(helpPanel,mid,0,0,6000,4000,new Color32(4,12,24,172));
            curtain.raycastTarget=true;
            Slab(helpPanel,mid,0,0,1216,650,new Color32(14,28,41,255));
            Slab(helpPanel,mid,0,324,1216,4,Brass);
            Slab(helpPanel,mid,-18,-6,2,380,new Color32(62,85,93,255));
            void Guide(string name,string content,float x,float y,int size,Color color)
            {
                var label=CreateText(helpPanel,name,content,size,TextAnchor.MiddleLeft,color,font);
                Place(label,mid,x,y,535,45);
            }
            Guide("GuideTitle","操作说明",-285,248,43,Brass);
            Guide("HeroControls","01    英雄与镜头",-285,165,28,Teal);
            Guide("DefenseControls","02    技能与布防",305,165,28,Teal);
            string[] combat={
                "WASD    移动      V    切换俯视与越肩",
                "鼠标转向，滚轮调整距离，中键或 Tab 锁敌",
                "锁敌后 A / D 绕行，S 后退，F 切敌",
                "按住左键连击，第三击横扫",
                "按住右键减伤 80%，免疫击退",
                "金圈亮起时按右键，松开后 1.6 秒内左键反击",
                "空格突进，可穿过敌人"
            };
            string[] defense={
                "K    用击杀经验升级英雄、学习或强化技能",
                "Q 裂地      Z 霜环      X 落日      T 回春",
                "R 放地刺，最多三组，Q 引爆七米内的地刺",
                "1 / 2 / 3 选塔，点加号建造，C 取消",
                "点塔后按 U 升级，G 提前开波获得金币",
                "E 拾取晶片或激活共鸣水晶",
                "战役倒地后可移动灵体，复活后无敌两秒"
            };
            for(int i=0;i<combat.Length;i++)
            {
                Guide("Combat"+i,combat[i],-285,101-i*49,22,i==5?Brass:TextLight);
                Guide("Defense"+i,defense[i],305,101-i*49,22,TextLight);
            }
            Guide("TrialRules","首领试炼使用固定等级与技能，倒地即结束。",-285,-265,21,Brass);
            refs.HelpPanel=helpPanel.gameObject;
            refs.HelpCloseButton=CreateButton(helpPanel,"Close","返回    /    Esc",font,Sea,TextLight,out _);
            Place(refs.HelpCloseButton,mid,429,-265,240,56);

            refs.VersionText = CreateText(root, "Version", "", 18, TextAnchor.LowerRight, TextDim, font);
            refs.VersionText.rectTransform.anchorMin = new Vector2(1f, 0f);
            refs.VersionText.rectTransform.anchorMax = new Vector2(1f, 0f);
            refs.VersionText.rectTransform.sizeDelta = new Vector2(700f, 24f);
            refs.VersionText.rectTransform.anchoredPosition = new Vector2(-360f, 18f);

            var screen = root.gameObject.AddComponent<StartScreen>();
            screen.Bind(refs);
            return screen;
        }

        // ------------------------------------------------------------------
        // 结束界面 / 暂停面板
        // ------------------------------------------------------------------

        public static EndScreen BuildEndScreen(Transform canvasRoot, Font font)
        {
            var root = CreateRect(canvasRoot, "EndScreen", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            var bg = CreateImage(root, "Background", new Color(0.05f, 0.04f, 0.07f, 0.88f));
            bg.rectTransform.anchorMin = Vector2.zero;
            bg.rectTransform.anchorMax = Vector2.one;
            bg.rectTransform.offsetMin = Vector2.zero;
            bg.rectTransform.offsetMax = Vector2.zero;

            var refs = new EndScreen.EndScreenRefs();

            refs.ResultText = CreateText(root, "Result", "关卡完成", 60, TextAnchor.UpperCenter, Accent, font);
            refs.ResultText.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            refs.ResultText.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            refs.ResultText.rectTransform.sizeDelta = new Vector2(700f, 80f);
            refs.ResultText.rectTransform.anchoredPosition = new Vector2(0f, -160f);

            refs.StarText = CreateText(root, "Stars", "★★★", 54, TextAnchor.UpperCenter, Accent, font);
            refs.StarText.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            refs.StarText.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            refs.StarText.rectTransform.sizeDelta = new Vector2(700f, 70f);
            refs.StarText.rectTransform.anchoredPosition = new Vector2(0f, -250f);

            refs.StatsText = CreateText(root, "Stats", "", 28, TextAnchor.UpperCenter, TextLight, font);
            refs.StatsText.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            refs.StatsText.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            refs.StatsText.rectTransform.sizeDelta = new Vector2(700f, 140f);
            refs.StatsText.rectTransform.anchoredPosition = new Vector2(0f, -330f);

            refs.RestartButton = CreateButton(root, "Restart", "再来一局", font, Accent, new Color(0.06f, 0.05f, 0.09f), out _);
            var restartRect = refs.RestartButton.GetComponent<RectTransform>();
            restartRect.anchorMin = new Vector2(0.5f, 0.5f);
            restartRect.anchorMax = new Vector2(0.5f, 0.5f);
            restartRect.sizeDelta = new Vector2(260f, 54f);
            restartRect.anchoredPosition = new Vector2(-150f, -60f);

            refs.MenuButton = CreateButton(root, "Menu", "返回主菜单", font,
                new Color(0.30f, 0.32f, 0.40f, 0.95f), TextLight, out _);
            var menuRect = refs.MenuButton.GetComponent<RectTransform>();
            menuRect.anchorMin = new Vector2(0.5f, 0.5f);
            menuRect.anchorMax = new Vector2(0.5f, 0.5f);
            menuRect.sizeDelta = new Vector2(260f, 54f);
            menuRect.anchoredPosition = new Vector2(150f, -60f);

            var mid=new Vector2(.5f,.5f);
            var card=Slab(root,mid,0,0,688,566,Ink);
            card.transform.SetSiblingIndex(1);
            Slab(root,mid,0,282,688,5,Brass);
            Place(refs.ResultText,mid,0,168,600,90);
            Place(refs.StarText,mid,0,78,620,80);
            Place(refs.StatsText,mid,0,-55,600,140);
            Place(restartRect,mid,-150,-201,268,60);
            Place(menuRect,mid,150,-201,268,60);
            var screen = root.gameObject.AddComponent<EndScreen>();
            screen.Bind(refs);
            screen.gameObject.SetActive(false);
            return screen;
        }

        /// <summary>暂停面板：返回继续按钮与重开按钮。</summary>
        public static GameObject BuildPauseScreen(Transform canvasRoot, Font font, out Button resumeButton, out Button restartButton)
        {
            var root = CreateRect(canvasRoot, "PauseScreen", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            var bg = CreateImage(root, "Background", new Color(0.05f, 0.04f, 0.07f, 0.75f));
            bg.raycastTarget=true;
            bg.rectTransform.anchorMin = Vector2.zero;
            bg.rectTransform.anchorMax = Vector2.one;
            bg.rectTransform.offsetMin = Vector2.zero;
            bg.rectTransform.offsetMax = Vector2.zero;

            var title = CreateText(root, "Title", "已暂停", 56, TextAnchor.UpperCenter, TextLight, font);
            title.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            title.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            title.rectTransform.sizeDelta = new Vector2(600f, 70f);
            title.rectTransform.anchoredPosition = new Vector2(0f, -160f);

            resumeButton = CreateButton(root, "Resume", "继续战斗", font, Accent, new Color(0.06f, 0.05f, 0.09f), out _);
            var resumeRect = resumeButton.GetComponent<RectTransform>();
            resumeRect.anchorMin = new Vector2(0.5f, 0.5f);
            resumeRect.anchorMax = new Vector2(0.5f, 0.5f);
            resumeRect.sizeDelta = new Vector2(260f, 54f);
            resumeRect.anchoredPosition = new Vector2(0f, -20f);

            restartButton = CreateButton(root, "Restart", "重新开始", font,
                new Color(0.30f, 0.32f, 0.40f, 0.95f), TextLight, out _);
            var restartRect = restartButton.GetComponent<RectTransform>();
            restartRect.anchorMin = new Vector2(0.5f, 0.5f);
            restartRect.anchorMax = new Vector2(0.5f, 0.5f);
            restartRect.sizeDelta = new Vector2(260f, 54f);
            restartRect.anchoredPosition = new Vector2(0f, -90f);

            var back=CreateButton(root,"Return","返回主菜单",font,Sea,TextLight,out _);
            Place(back,new Vector2(.5f,.5f),0,-160,260,54);
            root.gameObject.SetActive(false);
            return root.gameObject;
        }
    }
}