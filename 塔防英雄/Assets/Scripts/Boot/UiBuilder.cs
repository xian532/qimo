using Game.Data;
using Game.UI;
using Game.Presentation;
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
        const string ThemeKey="EmberWatch.UI.Palette";
        static readonly string[] ThemeNames={"石墨金","靛蓝","梅紫"};
        static readonly Color[] Highlights={new Color32(255,200,102,255),new Color32(132,193,255,255),new Color32(255,164,213,255)};
        static readonly Color[] Surfaces={new Color32(31,31,35,255),new Color32(24,32,65,255),new Color32(49,28,53,255)};
        static int theme;
        internal static Color Highlight=>Highlights[theme];
        internal static Color Surface=>Surfaces[theme];
        internal static Color Raised=>Color.Lerp(Surface,Highlight,.19f);
        static readonly System.Collections.Generic.List<System.Action> repaint=new System.Collections.Generic.List<System.Action>();
        static void Paint(Graphic item,System.Func<Color> color)
        {
            void Refresh(){if(item)item.color=color();}
            repaint.Add(Refresh);
            Refresh();
        }

        static void ThemePicker(Transform root,Font font,Vector2 left)
        {
            var caption=CreateText(root,"Palette","配色",22,TextAnchor.MiddleLeft,TextLight,font);
            Place(caption,left,92,244,80,50);
            for(int i=0;i<ThemeNames.Length;i++)
            {
                int slot=i;
                var b=CreateButton(root,"Theme"+i,ThemeNames[i],font,Ink,Color.white,out var label);
                Place(b,left,205+i*146,244,136,54);
                Place(label,Vector2.one*.5f,13,0,103,48);
                var dot=Slab(b.transform,Vector2.one*.5f,-47,0,13,13,Highlights[i]);
                dot.transform.localRotation=Quaternion.Euler(0,0,45);
                Paint(b.image,()=>theme==slot?Highlights[slot]:new Color32(45,45,53,232));
                Paint(dot,()=>theme==slot?Ink:Highlights[slot]);
                Paint(label,()=>theme==slot?Ink:Color.white);
                b.onClick.AddListener(()=>{
                    theme=slot;
                    foreach(var refresh in repaint)refresh();
                    var hero=Game.Core.GameEconomy.Hero;
                    if(hero && hero.Progress!=null && !hero.Progress.IsTemporary)
                        PlayerPrefs.SetInt(ThemeKey,theme);
                });
            }
        }


        private static readonly Color PanelColor = new Color(0.14f, 0.11f, 0.20f, 0.92f);
        private static readonly Color PanelSoft = new Color(0.14f, 0.11f, 0.20f, 0.72f);
        private static readonly Color Accent = new Color(0.91f, 0.51f, 0.23f);
        private static Color Teal => Highlight;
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
            repaint.Clear();
            theme=Mathf.Clamp(PlayerPrefs.GetInt(ThemeKey,0),0,ThemeNames.Length-1);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;

            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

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
            if(color==Highlight)Paint(text,()=>Highlight);else text.color = color;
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
            if(background==Highlight)Paint(image,()=>Highlight);
            else if(background==Raised)Paint(image,()=>Raised);
            else image.color = background;
            TrimButton(image);

            var button = go.GetComponent<Button>();
            button.targetGraphic = image;
            var colors=button.colors;
            colors.highlightedColor=new Color(1.22f,1.22f,1.22f);
            colors.colorMultiplier=1.25f;
            colors.normalColor=colors.selectedColor=new Color(.8f,.8f,.8f);
            colors.pressedColor=new Color(.56f,.56f,.56f);
            colors.disabledColor=new Color(.61f,.61f,.61f,.85f);
            colors.fadeDuration=.09f;
            button.colors=colors;
            button.navigation = new Navigation { mode=Navigation.Mode.None };

            labelText = CreateText(go.transform, "Label", label, 22, TextAnchor.MiddleCenter, foreground, font);
            var rect = labelText.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            return button;
        }

        /// <summary>创建一行单行文本输入框（风格沿用现有按钮面板）。</summary>
        private static InputField CreateInput(Transform parent, string name, string placeholder, Font font)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(InputField));
            go.transform.SetParent(parent, false);

            var image = go.GetComponent<Image>();
            image.sprite = WhiteSprite;
            image.color = new Color32(24, 26, 38, 235);

            var input = go.GetComponent<InputField>();
            input.targetGraphic = image;
            input.lineType = InputField.LineType.SingleLine;
            input.characterLimit = Game.Gameplay.SaveSlots.NameLimit;

            var text = CreateText(go.transform, "Text", "", 22, TextAnchor.MiddleLeft, TextLight, font);
            var textRect = text.rectTransform;
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(18f, 0f);
            textRect.offsetMax = new Vector2(-18f, 0f);

            var hint = CreateText(go.transform, "Placeholder", placeholder, 22, TextAnchor.MiddleLeft, TextDim, font);
            var hintRect = hint.rectTransform;
            hintRect.anchorMin = Vector2.zero;
            hintRect.anchorMax = Vector2.one;
            hintRect.offsetMin = new Vector2(18f, 0f);
            hintRect.offsetMax = new Vector2(-18f, 0f);

            input.textComponent = text;
            input.placeholder = hint;
            return input;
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
        static readonly Color Ink=new Color32(15,15,20,248);
        static Color Brass=>Highlight;
        static Color Sea=>Raised;
        static Image Slab(Transform p,Vector2 anchor,float x,float y,float w,float h,Color c)
        {
            var s=CreateImage(p,"Panel",c);Place(s,anchor,x,y,w,h);return s;
        }
        // 图集坐标以左上角为原点，所有图形共用一张纹理。
        static readonly System.Collections.Generic.Dictionary<string,Sprite> ornaments =
            new System.Collections.Generic.Dictionary<string,Sprite>();
        static readonly string[] symbols={"hero","heart","coin","crystal","gate","wave","sword","shield","bow","cannon","frost","heal","sun","fire","star","mountain"};
        static Sprite Ornament(string id)
        {
            if(ornaments.TryGetValue(id,out var value) && value) return value;
            var texture=Resources.Load<Texture2D>("Regalia");
            int i=System.Array.IndexOf(symbols,id);
            int x=i%8*128,y=i/8*128,w=128,h=128;
            Vector4 border=Vector4.zero;
            if(i<0)
            {
                switch(id)
                {
                    case "ring": x=768;y=256;break;
                    case "slash": x=0;y=384;w=512;h=256;break;
                    case "shade": x=512;y=384;w=512;h=256;break;
                    case "wordmark": x=0;y=640;w=1024;h=384;break;
                    case "panel": case "face": case "edge":
                        x=id=="panel"?0:id=="face"?256:512;y=256;w=256;
                        border=new Vector4(24,22,24,22);break;
                    default: throw new System.ArgumentException("Unknown UI ornament "+id);
                }
            }
            value=Sprite.Create(texture,new Rect(x,1024-y-h,w,h),Vector2.one*.5f,100,0,SpriteMeshType.FullRect,border);
            value.name=id;
            return ornaments[id]=value;
        }

        static Image Detail(Transform p,string id,Vector2 a,float x,float y,float w,float h,Color tint)
        {
            var image=CreateImage(p,id,tint);
            image.sprite=Ornament(id);
            if(id=="panel")Paint(image,()=>Surface);
            else if(id=="shade")Paint(image,()=>Color.Lerp(Color.black,Surface,.49f)*tint);
            else if(tint==Highlight)Paint(image,()=>Highlight);
            Place(image,a,x,y,w,h);
            return image;
        }

        static Image Plate(Transform p,Vector2 a,float x,float y,float w,float h,Color tint)
        {
            var image=Detail(p,"panel",a,x,y,w,h,tint);
            image.type=Image.Type.Sliced;
            return image;
        }

        static Image Glyph(Transform p,string id,Vector2 a,float x,float y,float size,Color tint)
            => Detail(p,id,a,x,y,size,size,tint);

        static void TrimButton(Image image)
        {
            image.sprite=Ornament("face");
            image.type=Image.Type.Sliced;
        }

        public static RectTransform BuildActionHud(Transform parent, Font font, out Text prompt, out RectTransform mark)
        {
            var root=CreateRect(parent,"ActionView",Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero);
            var br=Vector2.right;
            prompt=CreateText(root,"Focus","",23,TextAnchor.MiddleRight,Color.white,font);
            Place(prompt,br,-316,73,536,36);
            var line=CreateText(root,"CameraControls","滚轮  远近      V  俯视建塔      Esc  暂停",20,TextAnchor.MiddleRight,new Color32(233,232,242,255),font);
            Place(line,br,-316,40,536,30);
            var center=Vector2.one*.5f;
            mark=CreateRect(root,"LockMarker",center,center,Vector2.zero,Vector2.zero);
            mark.localRotation=Quaternion.Euler(0,0,45);
            // Open corners keep the target's motion visible behind the reticle.
            foreach(int x in new[]{-1,1})
            foreach(int y in new[]{-1,1})
            {
                Slab(mark,center,10*x,14*y,13,6,Ink);
                Slab(mark,center,14*x,10*y,6,13,Ink);
                Slab(mark,center,10*x,14*y,10,3,Color.white);
                Slab(mark,center,14*x,10*y,3,10,Color.white);
            }
            Slab(mark,center,0,0,9,9,Ink);
            Slab(mark,center,0,0,5,5,Color.white);
            mark.gameObject.SetActive(false);
            root.gameObject.SetActive(false);
            return root;
        }

        public static Text BuildRelicPrompt(Transform parent, Font font)
        {
            var strip=Slab(parent,new Vector2(.5f,0),0,126,472,48,new Color32(18,18,25,235));
            strip.name="RelicPrompt";
            var rim=Slab(strip.transform,Vector2.one*.5f,-234,0,4,48,Highlight);
            Paint(rim,()=>Highlight);
            var hint=CreateText(strip.transform,"Label","",22,TextAnchor.MiddleCenter,Highlight,font);
            Place(hint,Vector2.one*.5f,0,0,464,46);
            strip.gameObject.SetActive(false);
            return hint;
        }

        public static HudController BuildHud(Transform canvasRoot, Font font)
        {
            var root=CreateRect(canvasRoot,"HUD",Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero);
            var refs=new HudController.HudRefs();
            var tl=Vector2.up;var tr=Vector2.one;var top=new Vector2(.5f,1);var bottom=new Vector2(.5f,0);
            var bl=Vector2.zero;var br=Vector2.right;var mid=Vector2.one*.5f;
            var gold=new Color32(255,214,143,255);
            var jade=new Color32(180,212,255,255);
            var coral=new Color32(255,98,90,255);
            var dark=new Color32(7,13,24,184);
            var steel=new Color32(26,26,32,222);
            // Feathered shadows preserve contrast against sky, snow and bright attacks.
            void Fade(Vector2 a,float sign)
            {
                var band=Detail(root,"shade",a,0,sign*114,228,Mathf.Max(4096,((RectTransform)canvasRoot).rect.width),new Color(1,1,1,.86f));
                band.rectTransform.localRotation=Quaternion.Euler(0,0,90*sign);
            }
            Fade(top,-1);
            Fade(bottom,1);
            // 同时最多有两枚卵囊，或一根祭柱。使用屏幕坐标，避免被首领的身体遮住。
            for (int i = 0; i < refs.Objectives.Length; i++)
            {
                var tag = Slab(root, mid, 0, 0, 76, 41, new Color32(17,16,22,237)).rectTransform;
                tag.name = "BreakTarget" + i;
                var label = CreateText(tag, "Name", "", 22, TextAnchor.MiddleCenter, gold, font);
                Place(label, mid, 0, 4, 74, 30);
                var fill = CreateBar(tag, "Integrity", mid, new Vector2(66,5), new Color32(97,76,60,255), gold);
                Place(fill.transform.parent.parent, mid, 0, -13, 66, 5);
                fill.rectTransform.offsetMin = fill.rectTransform.offsetMax = Vector2.zero;
                for (int side = -1; side <= 1; side += 2)
                    Slab(tag, mid, side * 5, -26, 14, 4, gold).rectTransform.localRotation = Quaternion.Euler(0,0,side * 36);
                refs.Objectives[i] = new HudController.ObjectiveTag { Root = tag, Label = label, Health = fill };
                tag.gameObject.SetActive(false);
            }
            Text Label(string name,string value,Vector2 a,float x,float y,float width,int size,Color tint)
            {
                var t=CreateText(root,name,value,size,TextAnchor.MiddleCenter,tint,font);
                Place(t,a,x,y,width,38);return t;
            }
            Button Key(string name,string value,Vector2 a,float x,float y,float w,float h,Color color,out Text label)
            {
                var b=CreateButton(root,name,value,font,color,Color.white,out label);
                label.fontSize=21;
                Place(b,a,x,y,w,h);return b;
            }
            Image Meter(string name,Vector2 a,float x,float y,float width,float height,Color tint)
            {
                var f=CreateBar(root,name,a,new Vector2(width,height),dark,tint);
                Place(f.transform.parent.parent,a,x,y,width,height);
                f.rectTransform.offsetMin=f.rectTransform.offsetMax=Vector2.zero;
                return f;
            }
            void Shade(Text t)
            {
                var s=t.gameObject.AddComponent<Outline>();
                s.effectColor=new Color32(3,12,16,218);
                s.effectDistance=new Vector2(1.5f,-1.5f);
            }

            Glyph(root,"hero",tl,65,-63,51,Color.white);
            refs.HeroHealthText=Label("HeroHealthText","",tl,257,-48,300,24,Color.white);
            refs.HeroHealthText.alignment=TextAnchor.MiddleLeft;
            refs.HeroHealthText.fontStyle=FontStyle.Bold;
            refs.HeroHealthFill=Meter("HeroHealth",tl,265,-76,318,13,coral);
            refs.GateIcon=Glyph(root,"gate",tl,65,-113,34,jade);
            refs.GuardIcon=Glyph(root,"shield",tl,65,-113,34,jade);
            refs.BaseHealthText=Label("BaseHealthText","",tl,260,-106,308,21,Color.white);
            refs.BaseHealthText.alignment=TextAnchor.MiddleLeft;
            refs.BaseHealthFill=Meter("BaseHealth",tl,220,-127,228,6,jade);

            refs.GoldIcon=Glyph(root,"coin",tr,-287,-55,41,gold);
            refs.CrystalIcon=Glyph(root,"crystal",tr,-129,-55,42,jade);
            refs.ResourceDivider=Slab(root,tr,-180,-55,2,24,new Color(1,1,1,.28f));
            refs.GoldText=Label("GoldText","",tr,-216,-55,88,27,Color.white);
            refs.CrystalText=Label("CrystalText","",tr,-60,-55,88,27,Color.white);
            refs.GoldText.alignment=refs.CrystalText.alignment=TextAnchor.MiddleLeft;
            refs.GoldText.fontStyle=refs.CrystalText.fontStyle=FontStyle.Bold;
            refs.TrialStats=Label("TrialStats","",tr,-222,-55,348,23,Color.white);
            refs.TrialStats.alignment=TextAnchor.MiddleRight;
            refs.TrialStats.gameObject.SetActive(false);

            refs.WaveText=Label("WaveText","",top,0,-46,620,28,Color.white);
            refs.WaveText.fontStyle=FontStyle.Bold;
            refs.WaveProgressFill=Meter("WaveProgress",top,0,-74,490,9,jade);
            refs.PreviewText=Label("PreviewText","",top,0,-101,580,22,Color.white);
            Shade(refs.PreviewText);
            refs.PreviewText.horizontalOverflow=HorizontalWrapMode.Wrap;
            refs.PreviewText.resizeTextForBestFit=true;
            refs.PreviewText.resizeTextMinSize=16;refs.PreviewText.resizeTextMaxSize=22;
            refs.CastMeter=Meter("StrikeTiming",top,0,-124,490,8,jade);
            refs.CastMeter.transform.parent.parent.gameObject.SetActive(false);

            refs.Book=Key("Book","K   成长",bl,105,147,126,44,new Color32(64,63,72,245),out _);
            refs.XP=Label("Experience","",bl,277,147,198,21,Color.white);
            refs.XP.alignment=TextAnchor.MiddleLeft;
            refs.Guard=Label("Block","右键  格挡",bl,465,147,210,21,jade);
            refs.Guard.alignment=TextAnchor.MiddleRight;
            refs.Reward=Label("Reward","",bl,202,195,320,25,jade);
            refs.Reward.alignment=TextAnchor.MiddleLeft;
            Shade(refs.Reward);
            var rhythm=Slab(root,bl,460,196,220,44,new Color32(17,16,22,225)).rectTransform;
            rhythm.name="MeleeTiming";
            refs.MeleePanel=rhythm.gameObject;
            refs.MeleeIcon=Glyph(rhythm,"sword",mid,-84,2,29,gold);
            refs.MeleeText=CreateText(rhythm,"Strike","",22,TextAnchor.MiddleCenter,gold,font);
            Place(refs.MeleeText,mid,0,3,128,31);
            for(int i=0;i<3;i++)
                refs.MeleeSteps[i]=Slab(rhythm,mid,61+13*i,3,8,14,gold);
            refs.MeleeTimer=CreateBar(rhythm,"Timing",mid,new Vector2(195,4),new Color32(83,77,71,255),gold);
            Place(refs.MeleeTimer.transform.parent.parent,mid,0,-15,195,4);
            refs.MeleeTimer.rectTransform.offsetMin=refs.MeleeTimer.rectTransform.offsetMax=Vector2.zero;
            refs.MeleePanel.SetActive(false);
            refs.State=Label("SoulState","",top,0,-187,820,27,jade);
            Shade(refs.State);
            string[] arts={"fire","frost","sun","heal"};
            for(int i=0;i<Game.Gameplay.HeroProgress.Count;i++)
            {
                int slot=i;
                float x=105+i*134;
                var b=Key("Cast"+i,"",bl,x,75,126,84,steel,out refs.Captions[i]);
                var caption=refs.Captions[i];
                caption.fontSize=20;
                Place(caption,mid,28,-14,66,28);
                refs.ArtIcons[i]=Glyph(b.transform,arts[i],mid,-30,2,49,ArtColors[i]);
                var ring=refs.Bars[i]=Glyph(b.transform,"ring",mid,-30,2,61,ArtColors[i]);
                ring.type=Image.Type.Filled;
                ring.fillMethod=Image.FillMethod.Radial360;
                ring.fillOrigin=(int)Image.Origin360.Top;
                ring.fillClockwise=true;
                ring.enabled=false;
                refs.ArtKeys[i]=CreateText(b.transform,"Key",Game.Gameplay.HeroProgress.Keys[i].ToString(),23,TextAnchor.MiddleCenter,ArtColors[i],font);
                refs.ArtKeys[i].fontStyle=FontStyle.Bold;
                Place(refs.ArtKeys[i],mid,28,15,66,30);
                b.onClick.AddListener(()=>Game.Core.GameEconomy.Hero.TryCast(slot));
                refs.Spells[i]=b;
            }

            var tools=CreateRect(root,"BuildTools",Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero);
            Button Tower(string id,string key,string icon,string name,string cost,int index,Color tint)
            {
                var b=Key(id,key+"  "+name,br,-419+index*152,75,144,84,steel,out var label);
                b.transform.SetParent(tools,false);
                Place(label,mid,21,14,88,32);
                Glyph(b.transform,icon,mid,-42,0,49,tint);
                var price=CreateText(b.transform,"Cost",cost,20,TextAnchor.MiddleCenter,gold,font);
                Place(price,mid,31,-16,56,28);
                Glyph(b.transform,"coin",mid,-4,-16,20,gold);
                var stripe=refs.ChoiceLines[index]=Slab(b.transform,mid,0,-39,128,5,Highlight);
                Paint(stripe,()=>Highlight);
                stripe.enabled=false;
                return b;
            }
            refs.BuildArrowButton=Tower("BuildArrow","1","bow","箭塔","100",0,jade);
            refs.BuildCannonButton=Tower("BuildCannon","2","cannon","炮塔","160",1,gold);
            refs.BuildFrostButton=Tower("BuildFrost","3","frost","冰塔","140",2,ArtColors[1]);
            refs.UpgradeButton=Key("Upgrade","升级塔",br,-571,75,144,84,steel,out refs.UpgradeButtonText);
            refs.UpgradeButton.transform.SetParent(tools,false);
            refs.UpgradeButtonText.fontSize=20;

            Label("ActionStatus","",bottom,0,54,480,21,Color.white);
            refs.InteractionHint=Label("InteractionHint","",bottom,0,197,800,21,Color.white);
            Shade(refs.InteractionHint);
            var hud=root.gameObject.AddComponent<HudController>();
            hud.Bind(refs);
            return hud;
        }


        public static StartScreen BuildStartScreen(Transform canvasRoot, Font font, LevelConfig[] levels)
        {
            var root=CreateRect(canvasRoot,"StartScreen",Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero);
            var refs=new StartScreen.StartScreenRefs();
            var left=new Vector2(0,.5f);
            var center=Vector2.one*.5f;
            var ivory=new Color32(255,249,235,255);
            var accent=Highlight;
            var fog=new Color32(194,207,219,255);
            var shade=Detail(root,"shade",left,802,0,1604,0,Color.white);
            shade.rectTransform.anchorMin=Vector2.zero;
            shade.rectTransform.anchorMax=Vector2.up;
            var dark=Slab(root,left,0,0,0,0,new Color32(16,18,34,37));
            dark.rectTransform.anchorMax=Vector2.one;
            dark.rectTransform.anchorMin=Vector2.zero;
            Detail(root,"wordmark",left,394,283,618,232,ivory);
            var seal=Slab(root,left,713,324,50,50,accent);
            Paint(seal,()=>Highlight);
            seal.transform.localRotation=Quaternion.Euler(0,0,-6);
            Glyph(seal.transform,"fire",center,0,0,42,Ink);
            var mark=CreateText(root,"Campaign","E  M  B  E  R      W  A  T  C  H",23,TextAnchor.MiddleLeft,ivory,font);
            Place(mark,left,321,167,420,48);
            Slab(root,left,550,167,189,2,new Color32(252,222,207,103));
            var feature=CreateText(root,"RunGuide","波后强化三选一    ·    三种流派自由混搭",24,TextAnchor.MiddleLeft,accent,font);
            Place(feature,left,394,108,562,44);
            refs.SubtitleText=CreateText(root,"Subtitle","暮 谷 战 役",23,TextAnchor.MiddleLeft,fog,font);
            Place(refs.SubtitleText,left,241,51,250,48);
            var bossColumn=CreateText(root,"BossColumn","关卡首领",21,TextAnchor.MiddleLeft,fog,font);
            Place(bossColumn,left,419,51,148,48);
            var best=CreateText(root,"Records","最佳战绩",21,TextAnchor.MiddleRight,fog,font);
            Place(best,left,532,51,184,48);
            refs.LevelButtons=new Button[3];refs.LevelLabels=new Text[3];refs.LevelStars=new Text[3];
            for(int i=0;i<3;i++)
            {
                LevelConfig level=levels!=null && i<levels.Length ? levels[i] : null;
                string label=level ? level.DisplayName : "关卡 "+(i+1);
                var b=refs.LevelButtons[i]=CreateButton(root,"Level"+(i+1),label,font,Ink,TextLight,out refs.LevelLabels[i]);
                Place(b,left,373,-21-i*82,566,80);
                var rank=CreateText(b.transform,"Chapter","0"+(i+1),24,TextAnchor.MiddleLeft,fog,font);
                Place(rank,center,-224,0,62,44);
                refs.LevelLabels[i].fontSize=32;
                refs.LevelLabels[i].alignment=TextAnchor.MiddleLeft;
                Place(refs.LevelLabels[i],center,-107,0,150,58);
                var enemy=CreateText(b.transform,"Boss",BossRoster.EncounterLabel(level),22,TextAnchor.MiddleLeft,
                    new Color32(237,199,141,255),font);
                Place(enemy,center,46,0,148,50);
                refs.LevelStars[i]=CreateText(b.transform,"Best","未通关",23,TextAnchor.MiddleRight,ivory,font);
                Place(refs.LevelStars[i],center,191,0,120,48);
                var stripe=Slab(b.transform,center,-280,0,6,56,accent);
                stripe.name="Selected";Paint(stripe,()=>Highlight);
            }
            refs.StartButton=CreateButton(root,"Start","出  战",font,accent,Ink,out var launch);
            refs.StartButton.image.sprite=Ornament("slash");
            refs.StartButton.image.type=Image.Type.Simple;
            Place(refs.StartButton,left,371,-313,562,92);
            launch.fontSize=37;launch.fontStyle=FontStyle.Bold;
            Place(launch,center,-164,0,208,64);
            var enter=CreateText(refs.StartButton.transform,"Shortcut","ENTER   →",23,TextAnchor.MiddleRight,Ink,font);
            Place(enter,center,151,0,142,42);
            refs.HelpButton=CreateButton(root,"Help","设置与教学",font,new Color32(42,42,49,221),ivory,out var help);
            refs.TrialButton=CreateButton(root,"Trial","首领试炼",font,new Color32(42,42,49,221),ivory,out var trial);
            Place(refs.HelpButton,left,220,-432,258,70);
            Place(refs.TrialButton,left,515,-432,258,70);
            refs.SaveButton=CreateButton(root,"Save","存档",font,new Color32(47,87,101,245),ivory,out var saveLabel);
            Place(refs.SaveButton,left,810,-432,258,70);
            Glyph(refs.HelpButton.transform,"shield",center,-83,0,36,fog);
            Glyph(refs.TrialButton.transform,"hero",center,-83,0,40,accent);
            foreach(var t in new[]{help,trial}){t.fontSize=26;Place(t,center,23,0,166,55);}



            var helpPanel=CreateRect(root,"HelpPanel",Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero);
            var mid=new Vector2(.5f,.5f);
            var curtain=Slab(helpPanel,mid,0,0,6000,4000,new Color32(4,12,24,172));
            curtain.raycastTarget=true;
            Plate(helpPanel,mid,0,0,1250,690,Color.white);
            ThemePicker(helpPanel,font,mid);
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
                "K    升级英雄、技能、装备，查看本关强化",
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
            Guide("TrialRules","试炼无装备与本关强化，倒地即结束。",-285,-265,21,Brass);
            Guide("Boons","波后按 1 / 2 / 3 选强化，重开清空",224,-265,20,Brass);
            Guide("SaveState","存档：自动保存英雄成长与关卡战绩",-285,-310,20,Teal);
            Guide("SettingsState","配色设置会立即保存，下次启动继续使用",224,-310,20,Teal);
            refs.SettingsButton=CreateButton(helpPanel,"OpenSettings","设置  →",font,Brass,Ink,out _);
            Place(refs.SettingsButton,mid,190,-265,210,56);

            var settingsPanel=CreateRect(root,"SettingsPanel",Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero);
            var settingsCurtain=Slab(settingsPanel,mid,0,0,6000,4000,new Color32(4,12,24,190));
            settingsCurtain.raycastTarget=true;
            Plate(settingsPanel,mid,0,0,1320,760,Color.white);
            // 仙侠卷轴风设置页只保留音频、配色和教学辅助，不再嵌入存档管理。
            Slab(settingsPanel,mid,0,8,900,455,new Color32(28,40,52,246));
            Slab(settingsPanel,mid,0,232,900,3,new Color32(107,184,188,210));
            var audioMark=Glyph(settingsPanel,"wave",mid,-380,192,34,new Color32(122,202,202,255));
            var brand=CreateText(settingsPanel,"Brand","EMBERWATCH  /  SYSTEM",16,TextAnchor.MiddleLeft,TextDim,font);
            Place(brand,mid,-595,320,340,26);
            var settingsTitle=CreateText(settingsPanel,"SettingsTitle","设置",43,TextAnchor.MiddleCenter,new Color32(122,202,202,255),font);
            Place(settingsTitle,mid,0,322,700,64);
            var settingsHint=CreateText(settingsPanel,"SettingsHint","音量调整会立即生效并自动保存",20,TextAnchor.MiddleCenter,TextDim,font);
            Place(settingsHint,mid,0,275,1200,40);
            Slab(settingsPanel,mid,0,242,1220,2,new Color32(62,85,93,255));
            Slab(settingsPanel,mid,0,20,2,455,new Color32(62,85,93,255));

            // ---------------- 设置内容 ----------------
            var volumeCaption=CreateText(settingsPanel,"VolumeCaption","音量",26,TextAnchor.MiddleLeft,Teal,font);
            volumeCaption.fontSize=30;
            Place(volumeCaption,mid,-525,192,220,44);
            void VolumeButton(string name,string label,float x,float y,System.Func<float> read,System.Action<float> write,Text display)
            {
                var b=CreateButton(settingsPanel,name,label,font,Sea,TextLight,out var bt);
                Place(b,mid,x,y,58,54); bt.fontSize=22;
                b.onClick.AddListener(()=>{ write(Mathf.Clamp01(read()+ (label=="＋" ? .1f : -.1f))); display.text=$"{(read()*100f):0}%"; });
            }
            var musicLabel=CreateText(settingsPanel,"MusicLabel","音乐音量",26,TextAnchor.MiddleLeft,TextLight,font);
            Place(musicLabel,mid,-525,132,220,48);
            var musicValue=CreateText(settingsPanel,"MusicValue","100%",24,TextAnchor.MiddleCenter,Brass,font);
            Place(musicValue,mid,-280,132,100,48);
            var sfxLabel=CreateText(settingsPanel,"SfxLabel","音效音量",26,TextAnchor.MiddleLeft,TextLight,font);
            Place(sfxLabel,mid,-525,62,220,48);
            var sfxValue=CreateText(settingsPanel,"SfxValue","100%",24,TextAnchor.MiddleCenter,Brass,font);
            Place(sfxValue,mid,-280,62,100,48);
            float MusicRead()=>AudioManager.Active?AudioManager.Active.MusicVolume:PlayerPrefs.GetFloat("EmberWatch.Audio.Music.v1",1f);
            float SfxRead()=>AudioManager.Active?AudioManager.Active.SfxVolume:PlayerPrefs.GetFloat("EmberWatch.Audio.Sfx.v1",1f);
            void MusicWrite(float v){if(AudioManager.Active)AudioManager.Active.SetMusicVolume(v);else{PlayerPrefs.SetFloat("EmberWatch.Audio.Music.v1",v);PlayerPrefs.Save();}}
            void SfxWrite(float v){if(AudioManager.Active)AudioManager.Active.SetSfxVolume(v);else{PlayerPrefs.SetFloat("EmberWatch.Audio.Sfx.v1",v);PlayerPrefs.Save();}}
            VolumeButton("MusicDown","－",-390,132,MusicRead,MusicWrite,musicValue);
            VolumeButton("MusicUp","＋",-170,132,MusicRead,MusicWrite,musicValue);
            VolumeButton("SfxDown","－",-390,62,SfxRead,SfxWrite,sfxValue);
            VolumeButton("SfxUp","＋",-170,62,SfxRead,SfxWrite,sfxValue);
            musicValue.text=$"{(MusicRead()*100f):0}%";
            sfxValue.text=$"{(SfxRead()*100f):0}%";
            var saveState=CreateText(settingsPanel,"SaveState","设置会自动保存\n新手引导状态和音量下次启动仍会保留",21,TextAnchor.MiddleCenter,Teal,font);
            Place(saveState,mid,-330,-40,560,80);
            var resetTutorial=CreateButton(settingsPanel,"ResetTutorial","重新显示新手引导",font,Ink,TextLight,out _);
            Place(resetTutorial,mid,-330,-115,300,56);
            resetTutorial.onClick.AddListener(()=>{PlayerPrefs.SetInt("EmberWatch.Tutorial.Seen.v1",0);PlayerPrefs.Save();});
            var slotNote=CreateText(settingsPanel,"SlotNote","存档管理已移到主菜单的「存档」入口",19,TextAnchor.MiddleCenter,TextDim,font);
            Place(slotNote,mid,-330,-172,560,36);

            var savePanel=CreateRect(root,"SavePanel",Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero);
            var saveCurtain=Slab(savePanel,mid,0,0,6000,4000,new Color32(5,18,28,190));
            saveCurtain.raycastTarget=true;
            Plate(savePanel,mid,0,0,1420,820,Color.white);
            Slab(savePanel,mid,0,340,1340,3,new Color32(209,91,76,230));
            var saveTitle=CreateText(savePanel,"SaveTitle","存档卷册",43,TextAnchor.MiddleCenter,new Color32(228,238,232,255),font);
            Place(saveTitle,mid,0,370,700,64);
            var saveSub=CreateText(savePanel,"SaveSub","选择、创建和管理远征记录",20,TextAnchor.MiddleCenter,new Color32(165,197,202,255),font);
            Place(saveSub,mid,0,320,700,38);
            var slotCaption=CreateText(savePanel,"SlotCaption","远征存档",28,TextAnchor.MiddleLeft,new Color32(122,202,202,255),font);
            Place(slotCaption,mid,-560,270,240,44);
            var slotCount=CreateText(savePanel,"SlotCount","最多 "+Game.Gameplay.SaveSlots.Capacity+" 个",20,TextAnchor.MiddleRight,TextDim,font);
            Place(slotCount,mid,510,270,240,44);

            var slotRefs=new SaveSlotPanel.Refs{Rows=new SaveSlotPanel.Row[Game.Gameplay.SaveSlots.Capacity]};
            for(int i=0;i<slotRefs.Rows.Length;i++)
            {
                int number=i+1;
                float y=150f-i*58f;
                var row=new SaveSlotPanel.Row();
                var rowRoot=CreateRect(savePanel,"Slot"+number,mid,mid,Vector2.zero,Vector2.zero);
                Place(rowRoot,mid,0,y,1100,52);
                row.Root=rowRoot.gameObject;
                Slab(rowRoot,mid,0,0,1100,50,new Color32(24,43,54,232));
                var badge=Slab(rowRoot,mid,-490,0,62,30,new Color32(209,91,76,255));
                var badgeText=CreateText(badge.transform,"Label","当前",20,TextAnchor.MiddleCenter,Ink,font);
                Place(badgeText,mid,0,0,62,30);
                row.Badge=badge.gameObject;
                row.Name=CreateText(rowRoot,"Name","",22,TextAnchor.MiddleLeft,TextLight,font);
                Place(row.Name,mid,-350,10,240,26);
                row.Info=CreateText(rowRoot,"Info","",18,TextAnchor.MiddleLeft,TextDim,font);
                Place(row.Info,mid,-300,-12,300,24);
                row.Info.lineSpacing=1.1f;
                row.Switch=CreateButton(rowRoot,"Switch","切换",font,Sea,TextLight,out row.SwitchLabel);
                Place(row.Switch,mid,250,0,100,38); row.SwitchLabel.fontSize=16;
                row.Overwrite=CreateButton(rowRoot,"Overwrite","覆盖",font,Sea,TextLight,out row.OverwriteLabel);
                Place(row.Overwrite,mid,365,0,100,38); row.OverwriteLabel.fontSize=16;
                row.Delete=CreateButton(rowRoot,"Delete","删除",font,Danger,Color.white,out row.DeleteLabel);
                Place(row.Delete,mid,480,0,84,38); row.DeleteLabel.fontSize=16;
                slotRefs.Rows[i]=row;
            }

            slotRefs.NameInput=CreateInput(savePanel,"SlotNameInput","输入存档名称（可留空）",font);
            Place(slotRefs.NameInput,mid,-170,-285,420,46);
            slotRefs.CreateButton=CreateButton(savePanel,"CreateSlot","新建存档",font,new Color32(209,91,76,255),Color.white,out var createLabel);
            Place(slotRefs.CreateButton,mid,180,-285,180,46); createLabel.fontSize=18;
            slotRefs.Status=CreateText(savePanel,"SlotStatus","",20,TextAnchor.MiddleCenter,TextDim,font);
            Place(slotRefs.Status,mid,0,-335,1000,34);
            var slotPanel=savePanel.gameObject.AddComponent<SaveSlotPanel>();
            slotPanel.Bind(slotRefs);
            refs.SlotPanel=slotPanel;

            refs.SettingsPanel=settingsPanel.gameObject;
            refs.SettingsCloseButton=CreateButton(settingsPanel,"CloseSettings","返回教学",font,new Color32(122,202,202,255),Ink,out _);
            Place(refs.SettingsCloseButton,mid,0,-330,260,54);
            refs.SavePanel=savePanel.gameObject;
            refs.SaveCloseButton=CreateButton(savePanel,"CloseSave","返回主菜单",font,new Color32(122,202,202,255),Ink,out _);
            Place(refs.SaveCloseButton,mid,0,-390,260,54);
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
        static RectTransform ModalRoot(Transform parent,string name)
        {
            var root=CreateRect(parent,name,Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero);
            var bg=CreateImage(root,"Background",new Color32(4,12,17,192));
            bg.raycastTarget=true;
            bg.rectTransform.anchorMin=Vector2.zero;
            bg.rectTransform.anchorMax=Vector2.one;
            bg.rectTransform.offsetMin=bg.rectTransform.offsetMax=Vector2.zero;
            return root;
        }

        static Image ModalCrest(Transform root,string id,float y)
        {
            var mid=Vector2.one*.5f;
            return Glyph(root,id,mid,0,y,104,Brass);
        }

        public static EndScreen BuildEndScreen(Transform canvasRoot, Font font)
        {
            var root=ModalRoot(canvasRoot,"EndScreen");
            var mid=Vector2.one*.5f;
            Plate(root,mid,0,0,1152,858,Color.white);
            var refs=new EndScreen.EndScreenRefs();
            Text Line(string id,int size,int y,Color tone)
            {
                var text=CreateText(root,id,"",size,TextAnchor.MiddleCenter,tone,font);
                Place(text,mid,0,y,1020,size*1.6f);
                return text;
            }
            refs.Crest=ModalCrest(root,"shield",331);
            refs.Chapter=Line("Chapter",25,242,Brass);
            refs.ResultText=Line("Result",68,164,TextLight);
            refs.ResultText.fontStyle=FontStyle.Bold;
            refs.StarText=Line("TrialAward",36,75,Brass);
            for(int i=0;i<refs.Stars.Length;i++)
                refs.Stars[i]=Glyph(root,"star",mid,(i-1)*83,76,i==1?72:54,Brass);

            var rule=new Color32(178,206,221,58);
            Slab(root,mid,0,11,1008,2,rule);
            Slab(root,mid,0,-155,1008,2,rule);
            for(int i=0;i<refs.Values.Length;i++)
            {
                refs.Labels[i]=Line("StatName"+i,23,-39,new Color32(181,209,205,255));
                refs.Values[i]=Line("StatValue"+i,36,-95,new Color32(250,249,246,255));
            }
            refs.Detail=Line("Detail",25,-192,Teal);
            refs.Boons=Line("Boons",22,-237,TextLight);
            refs.RestartButton=CreateButton(root,"Restart","再来一局",font,Sea,TextLight,out var retry);
            refs.MenuButton=CreateButton(root,"Menu","返回主菜单",font,Ink,TextLight,out var menu);
            refs.NextButton=CreateButton(root,"Next","进军下一关",font,Brass,Ink,out refs.NextLabel);
            retry.fontSize=menu.fontSize=refs.NextLabel.fontSize=27;
            Place(refs.RestartButton,mid,-348,-315,290,82);
            Place(refs.MenuButton,mid,-34,-315,290,82);
            Place(refs.NextButton,mid,314,-315,358,82);
            var screen=root.gameObject.AddComponent<EndScreen>();
            screen.Bind(refs);
            screen.gameObject.SetActive(false);
            return screen;
        }

        public static GameObject BuildPauseScreen(Transform canvasRoot,Font font,out Button resumeButton,out Button restartButton)
        {
            var root=ModalRoot(canvasRoot,"PauseScreen");
            var mid=Vector2.one*.5f;
            Plate(root,mid,0,0,684,756,Color.white);
            ModalCrest(root,"fire",264);
            var title=CreateText(root,"Title","战斗暂停",57,TextAnchor.MiddleCenter,new Color32(250,249,246,255),font);
            Place(title,mid,0,140,570,91);
            title.fontStyle=FontStyle.Bold;
            resumeButton=CreateButton(root,"Resume","继续战斗",font,Brass,Ink,out var resume);
            restartButton=CreateButton(root,"Restart","重新开始",font,Sea,TextLight,out var restart);
            var back=CreateButton(root,"Return","返回主菜单",font,Ink,TextLight,out var menu);
            resume.fontSize=restart.fontSize=menu.fontSize=30;
            Place(resumeButton,mid,0,15,462,84);
            Place(restartButton,mid,0,-91,462,84);
            Place(back,mid,0,-197,462,84);
            var hint=CreateText(root,"Shortcut","按 Esc 继续战斗",22,TextAnchor.MiddleCenter,Brass,font);
            Place(hint,mid,0,-305,460,45);
            root.gameObject.SetActive(false);
            return root.gameObject;
        }

    }
}
