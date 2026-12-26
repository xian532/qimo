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
        static void AccentTarget(Graphic g)=>g.GetComponentInParent<SceneCanvas>(true).accents.Add(g);

        internal static void ConnectSettings(SceneCanvas ui)
        {
            var refs=ui.main;
            ui.settingsExit.onClick.AddListener(()=>refs.SettingsCloseButton.onClick.Invoke());
            ui.savesExit.onClick.AddListener(()=>refs.SaveCloseButton.onClick.Invoke());
            ui.guide.onClick.AddListener(()=>refs.SettingsCloseButton.onClick.Invoke());
            ui.reset.onClick.AddListener(()=>{
                PlayerPrefs.SetInt("EmberWatch.Tutorial.Seen.v1",0);
                PlayerPrefs.Save();
                ui.resetCaption.text="下次启动显示新手引导";
            });
            float MusicRead()=>AudioManager.Active?AudioManager.Active.MusicVolume:PlayerPrefs.GetFloat("EmberWatch.Audio.Music.v1",1f);
            float SfxRead()=>AudioManager.Active?AudioManager.Active.SfxVolume:PlayerPrefs.GetFloat("EmberWatch.Audio.Sfx.v1",1f);
            void MusicWrite(float v){if(AudioManager.Active)AudioManager.Active.SetMusicVolume(v);else{PlayerPrefs.SetFloat("EmberWatch.Audio.Music.v1",v);PlayerPrefs.Save();}}
            void SfxWrite(float v){if(AudioManager.Active)AudioManager.Active.SetSfxVolume(v);else{PlayerPrefs.SetFloat("EmberWatch.Audio.Sfx.v1",v);PlayerPrefs.Save();}}
            ConnectVolume(ui.music,ui.musicValue,MusicRead,MusicWrite);
            ConnectVolume(ui.effects,ui.effectsValue,SfxRead,SfxWrite);
            void Apply(int index)
            {
                theme=index;
                foreach(var g in ui.accents)if(g)g.color=Highlight;
                foreach(var g in ui.frames)if(g)g.color=theme==0?Color.white:Color.Lerp(Color.white,Highlight,.34f);
                foreach(var g in ui.highlights)if(g)g.color=Color.Lerp(Color.white,Highlight,.22f);
                for(int i=0;i<ui.shades.Count;i++)
                    if(ui.shades[i])ui.shades[i].color=Color.Lerp(Color.black,Surface,.49f)*ui.shadeTints[i];
                for(int i=0;i<ui.palettes.Length;i++)Skin(ui.palettes[i].image,i==index?"lit":"slate");
            }
            Apply(Mathf.Clamp(PlayerPrefs.GetInt(ThemeKey,0),0,ThemeNames.Length-1));
            for(int i=0;i<ui.palettes.Length;i++)
            {
                int slot=i;
                ui.palettes[i].onClick.AddListener(()=>{
                    Apply(slot);
                    var hero=Game.Core.GameEconomy.Hero;
                    if(hero && hero.Progress!=null && !hero.Progress.IsTemporary)
                        PlayerPrefs.SetInt(ThemeKey,theme);
                });
            }
        }

        static void ThemePicker(Transform root,Font font,Vector2 left)
        {
            var caption=CreateText(root,"Palette","◆  配色",34,TextAnchor.MiddleLeft,TextLight,font);
            Place(caption,left,-403,-58,246,50);
            for(int i=0;i<ThemeNames.Length;i++)
            {
                var b=CreateButton(root,"Theme"+i,ThemeNames[i],font,Ink,Color.white,out var label);
                Place(b,left,(i-1)*346,-140,322,78);
                Place(label,Vector2.one*.5f,20,0,190,60);
                var dot=Slab(b.transform,Vector2.one*.5f,-89,0,24,24,Highlights[i]);
                dot.transform.localRotation=Quaternion.Euler(0,0,45);
                label.fontSize=34;
                root.GetComponentInParent<SceneCanvas>(true).palettes[i]=b;
                Skin(b.image,i==theme?"lit":"slate");
                dot.color=Highlights[i];
                label.color=TextLight;
            }
        }

        private static readonly Color PanelColor = new Color(0.14f, 0.11f, 0.20f, 0.92f);
        private static readonly Color PanelSoft = new Color(0.14f, 0.11f, 0.20f, 0.72f);
        private static readonly Color Accent = new Color(0.91f, 0.51f, 0.23f);
        private static Color Teal => Highlight;
        private static readonly Color Danger = new Color(0.85f, 0.26f, 0.18f);
        private static readonly Color TextLight = new Color(1f, .925f, .754f);
        private static readonly Color TextDim = new Color(.84f, .775f, .715f);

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
                new[] { "STZhongsong", "华文中宋", "KaiTi", "Microsoft YaHei", "微软雅黑", "SimHei", "SimSun", "Arial" }, 22);
            if (font != null) return font;

            var legacy = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (legacy != null) return legacy;
            return Resources.GetBuiltinResource<Font>("Arial.ttf");
        }

        /// <summary>创建主画布：1920×1080 参考分辨率等比缩放（策划案 PLAT-001）。</summary>
        public static Canvas CreateCanvas(string name, int sortingOrder)
        {
            var go = new GameObject(name, typeof(RectTransform));
            theme=0;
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
            if(fontSize>=22 && color.grayscale>.45f && name!="Label")
            {
                var depth=go.AddComponent<Shadow>();
                depth.effectDistance=new Vector2(1,-2);
                depth.effectColor=new Color32(27,10,9,211);
            }
            text.text = content;
            text.fontSize = fontSize;
            text.alignment = anchor;
            text.color=color;
            if(color==Highlight)AccentTarget(text);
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
            bool primary=background==Highlight || name=="CreateSlot" || name=="Switch" || name=="Overwrite"
                || name=="CloseSettings" || name=="OpenSettings";
            Skin(image,name.StartsWith("Pick")?"row":primary?(name=="Start" || name=="Next" || name=="CloseSettings"?"ember":"gold"):"iron");
            if(primary)foreground=new Color32(64,24,9,255);
            else if(foreground.grayscale>.7f)foreground=TextLight;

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
            Skin(image,"slate");
            image.color=new Color(.68f,.68f,.75f);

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
                case "fort": return Cut("fort",0,0,704,504,132);
                case "gold": return Cut("gold",720,8,176,75,16);
                case "iron": return Cut("iron",720,122,188,75,16);
                case "ember": return Cut("ember",720,236,384,102,21);
                case "slate": return Cut("slate",720,350,510,93,21);
                case "row": return Cut("row",0,520,572,199,45);
                case "lit": return Cut("lit",0,734,572,200,45);
                case "empty": return Cut("empty",0,948,572,194,45);
                case "art0": return Cut("art0",600,520,212,212,0);
                case "art1": return Cut("art1",826,520,212,212,0);
                case "art2": return Cut("art2",1052,520,212,212,0);
                case "art3": return Cut("art3",1278,520,212,212,0);
                case "music": return Cut("music",600,750,110,110,0);
                case "sfx": return Cut("sfx",728,750,110,110,0);
                case "orb": return Cut("orb",856,750,59,59,0);
                case "exit": return Cut("exit",984,750,116,116,0);
                case "medal": return Cut("medal",1112,750,92,92,0);
                case "gem": return Cut("gem",1240,750,102,102,0);
                case "stat0": return Cut("stat0",600,880,102,102,0);
                case "stat1": return Cut("stat1",714,880,102,102,0);
                case "stat2": return Cut("stat2",828,880,102,102,0);
                case "stat3": return Cut("stat3",942,880,102,102,0);
                case "stat4": return Cut("stat4",1056,880,102,102,0);
                case "stat5": return Cut("stat5",1170,880,102,102,0);
                case "tower": return Cut("tower",1570,800,65,95,0);
                case "scroll": return Cut("scroll",600,1000,227,171,0);
                case "knight": return Cut("knight",0,1170,574,430,0);
                case "rail": return Cut("rail",600,1190,822,44,21);
                case "flame": return Cut("flame",600,1250,572,21,0);
                case "starGold": return Cut("starGold",1460,752,86,85,0);
                case "flourish": return Cut("flourish",840,1010,185,51,0);
                case "tablet": return Cut("tablet",1580,520,189,197,29);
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
            if(id=="panel")
            {
                Skin(image,"fort");
                image.GetComponentInParent<SceneCanvas>(true).frames.Add(image);
            }
            else if(id=="shade")
            {
                var ui=image.GetComponentInParent<SceneCanvas>(true);
                ui.shades.Add(image);
                ui.shadeTints.Add(tint);
                image.color=Color.Lerp(Color.black,Surface,.49f)*tint;
            }
            else if(tint==Highlight)AccentTarget(image);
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

        public static RectTransform BuildActionHud(Transform parent, Font font, out Text prompt, out RectTransform mark)
        {
            var root=CreateRect(parent,"ActionView",Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero);
            var br=Vector2.right;
            var controls=Art(root,"slate",0,0,1,1);
            Place(controls,br,-316,56,595,96);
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
                Slab(mark,center,10*x,14*y,10,3,Brass);
                Slab(mark,center,14*x,10*y,3,10,Brass);
            }
            Slab(mark,center,0,0,9,9,Ink);
            Slab(mark,center,0,0,5,5,Brass);
            mark.gameObject.SetActive(false);
            root.gameObject.SetActive(false);
            return root;
        }

        public static Text BuildRelicPrompt(Transform parent, Font font)
        {
            var strip=Slab(parent,new Vector2(.5f,0),0,126,472,48,new Color32(18,18,25,235));
            Skin(strip,"slate");
            strip.name="RelicPrompt";
            var rim=Slab(strip.transform,Vector2.one*.5f,-234,0,4,48,Highlight);
            AccentTarget(rim);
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
                var tag=Art(root,"iron",0,0,76,41).rectTransform;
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

            foreach(var group in new[]{(tl,229f,-82f,446f,136f),(top,0f,-73f,652f,142f),(tr,-204f,-55f,404f,84f)})
            {
                var plate=Art(root,"slate",0,0,1,1);
                Place(plate,group.Item1,group.Item2,group.Item3,group.Item4,group.Item5);
                plate.color=new Color(1,1,1,.91f);
            }
            Glyph(root,"stat3",tl,65,-63,55,Color.white);
            refs.HeroHealthText=Label("HeroHealthText","",tl,257,-48,300,24,Color.white);
            refs.HeroHealthText.alignment=TextAnchor.MiddleLeft;
            refs.HeroHealthText.fontStyle=FontStyle.Bold;
            refs.HeroHealthFill=Meter("HeroHealth",tl,265,-76,318,13,coral);
            refs.GateIcon=Glyph(root,"gate",tl,65,-113,34,jade);
            refs.GuardIcon=Glyph(root,"shield",tl,65,-113,34,jade);
            refs.BaseHealthText=Label("BaseHealthText","",tl,260,-106,308,21,Color.white);
            refs.BaseHealthText.alignment=TextAnchor.MiddleLeft;
            refs.BaseHealthFill=Meter("BaseHealth",tl,220,-127,228,6,jade);

            refs.GoldIcon=Glyph(root,"medal",tr,-287,-55,47,Color.white);
            refs.CrystalIcon=Glyph(root,"gem",tr,-129,-55,48,Color.white);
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
            Skin(rhythm.GetComponent<Image>(),"slate");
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

            for(int i=0;i<Game.Gameplay.HeroProgress.Count;i++)
            {
                float x=105+i*134;
                var b=Key("Cast"+i,"",bl,x,75,126,84,steel,out refs.Captions[i]);
                var caption=refs.Captions[i];
                caption.fontSize=20;
                Place(caption,mid,28,-14,66,28);
                refs.ArtIcons[i]=Glyph(b.transform,"art"+i,mid,-30,2,57,Color.white);
                var ring=refs.Bars[i]=Glyph(b.transform,"ring",mid,-30,2,61,ArtColors[i]);
                ring.type=Image.Type.Filled;
                ring.fillMethod=Image.FillMethod.Radial360;
                ring.fillOrigin=(int)Image.Origin360.Top;
                ring.fillClockwise=true;
                ring.enabled=false;
                refs.ArtKeys[i]=CreateText(b.transform,"Key",Game.Gameplay.HeroProgress.Keys[i].ToString(),23,TextAnchor.MiddleCenter,ArtColors[i],font);
                refs.ArtKeys[i].fontStyle=FontStyle.Bold;
                Place(refs.ArtKeys[i],mid,28,15,66,30);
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
                AccentTarget(stripe);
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
            canvasRoot.GetComponent<SceneCanvas>().combat=refs;
            return hud;
        }

        public static void BuildDefenseButtons(Transform root,Font font,StartScreen.StartScreenRefs refs)
        {
            Button Mode(string id,string title,string rule,string best,Color tint,int y,out Text record)
            {
                var center=Vector2.one*.5f;
                var button=CreateButton(root,id,title,font,Ink,TextLight,out var caption);
                Place(button,new Vector2(0,.5f),810,y,258,168);
                caption.fontSize=32;
                caption.fontStyle=FontStyle.Bold;
                caption.color=tint;
                Place(caption,center,0,42,224,48);
                var hint=CreateText(button.transform,"Rule",rule,21,TextAnchor.MiddleCenter,Color.white,font);
                Place(hint,center,0,0,224,33);
                record=CreateText(button.transform,"Record",best,22,TextAnchor.MiddleCenter,tint,font);
                Place(record,center,0,-40,224,34);
                return button;
            }
            refs.EndlessButton=Mode("Endless","无尽模式","每六波迎战首领","最佳  0 波",new Color32(153,227,246,255),-65,out refs.EndlessRecord);
            refs.ChallengeButton=Mode("Challenge","挑战模式","最高强度 · 仅一命","未攻克",new Color32(255,169,115,255),-275,out refs.ChallengeRecord);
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
            Detail(root,"wordmark",left,394,283,618,232,new Color32(255,216,139,255));
            var seal=Art(root,"stat5",0,0,1,1);
            Place(seal,left,714,324,60,60);
            seal.transform.localRotation=Quaternion.Euler(0,0,-6);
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
                var stripe=Art(b.transform,"lit",0,0,566,80);
                stripe.name="Selected";
                stripe.transform.SetAsFirstSibling();
                canvasRoot.GetComponent<SceneCanvas>().highlights.Add(stripe);
            }
            refs.StartButton=CreateButton(root,"Start","出  战",font,accent,Ink,out var launch);
            Skin(refs.StartButton.image,"ember");
            Place(refs.StartButton,left,371,-313,562,92);
            launch.fontSize=37;launch.fontStyle=FontStyle.Bold;
            Place(launch,center,0,0,208,64);
            var enter=CreateText(refs.StartButton.transform,"Shortcut","ENTER   →",23,TextAnchor.MiddleRight,Ink,font);
            Place(enter,center,170,0,142,42);
            refs.HelpButton=CreateButton(root,"Help","设置与教学",font,new Color32(42,42,49,221),ivory,out var help);
            refs.TrialButton=CreateButton(root,"Trial","首领试炼",font,new Color32(42,42,49,221),ivory,out var trial);
            Place(refs.HelpButton,left,220,-432,258,70);
            Place(refs.TrialButton,left,515,-432,258,70);
            refs.SaveButton=CreateButton(root,"Save","存档",font,new Color32(47,87,101,245),ivory,out var saveLabel);
            Place(refs.SaveButton,left,810,-432,258,70);
            Art(refs.SaveButton.transform,"scroll",-80,0,63,48);
            Place(saveLabel,center,22,0,150,56);
            saveLabel.fontSize=27;
            Art(refs.HelpButton.transform,"stat5",-83,0,48,48);
            Art(refs.TrialButton.transform,"stat1",-83,0,48,48);
            foreach(var t in new[]{help,trial}){t.fontSize=26;Place(t,center,23,0,166,55);}

            BuildDefenseButtons(root,font,refs);
            var helpPanel=CreateRect(root,"HelpPanel",Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero);
            var mid=new Vector2(.5f,.5f);
            Landscape(helpPanel);
            var curtain=Slab(helpPanel,mid,0,0,6000,4000,new Color32(11,8,24,68));
            curtain.raycastTarget=true;
            Plate(helpPanel,mid,0,0,1300,792,Color.white);

            Slab(helpPanel,mid,-18,-12,2,410,new Color32(150,112,77,200));
            void Guide(string name,string content,float x,float y,int size,Color color)
            {
                var label=CreateText(helpPanel,name,content,size,TextAnchor.MiddleLeft,color,font);
                Place(label,mid,x,y,535,45);
            }
            Heading(helpPanel,CreateText(helpPanel,"GuideTitle","操作说明",54,TextAnchor.MiddleCenter,Brass,font),60,275,220);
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
                Guide("Combat"+i,combat[i],-285,109-i*43,22,i==5?Brass:TextLight);
                Guide("Defense"+i,defense[i],305,109-i*43,22,TextLight);
            }
            Guide("TrialRules","试炼无装备与本关强化，倒地即结束。",-285,-211,21,Brass);
            Guide("Boons","波后按 1 / 2 / 3 选强化，重开清空",305,-211,20,Brass);
            Guide("SaveState","存档：自动保存英雄成长与关卡战绩",-285,-310,20,Teal);

            refs.SettingsButton=CreateButton(helpPanel,"OpenSettings","设置  →",font,Brass,Ink,out _);
            Place(refs.SettingsButton,mid,174,-300,210,66);

            var settingsPanel=CreateRect(root,"SettingsPanel",Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero);
            Landscape(settingsPanel);
            var settingsCurtain=Slab(settingsPanel,mid,0,0,6000,4000,new Color32(19,12,34,66));
            settingsCurtain.raycastTarget=true;
            Plate(settingsPanel,mid,0,0,1290,906,Color.white);
            Heading(settingsPanel,CreateText(settingsPanel,"SettingsTitle","设置",63,TextAnchor.MiddleCenter,Brass,font),73,361,186);
            var caption=CreateText(settingsPanel,"Audio","◆  音频",34,TextAnchor.MiddleLeft,TextLight,font);
            Place(caption,mid,-403,265,246,50);
            var ui=canvasRoot.GetComponent<SceneCanvas>();
            ui.music=Volume(settingsPanel,font,"music","音乐音量",168,out ui.musicValue);
            ui.effects=Volume(settingsPanel,font,"sfx","音效音量",42,out ui.effectsValue);
            ThemePicker(settingsPanel,font,mid);
            var resetTutorial=CreateButton(settingsPanel,"ResetTutorial","重新显示新手引导",font,Ink,TextLight,out var resetLabel);
            Place(resetTutorial,mid,260,-238,495,76);
            resetLabel.fontSize=30;
            var guide=CreateButton(settingsPanel,"Controls","操作说明",font,Ink,TextLight,out var guideLabel);
            Place(guide,mid,-260,-238,495,76);
            guideLabel.fontSize=30;
            ui.guide=guide;
            ui.reset=resetTutorial;
            ui.resetCaption=resetLabel;
            var note=CreateText(settingsPanel,"SaveState","◆  音量与配色自动保存",25,TextAnchor.MiddleLeft,TextDim,font);
            Place(note,mid,-222,-351,510,44);

            var savePanel=CreateRect(root,"SavePanel",Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero);
            Landscape(savePanel);
            var saveCurtain=Slab(savePanel,mid,0,0,6000,4000,new Color32(10,8,26,58));
            saveCurtain.raycastTarget=true;
            Plate(savePanel,mid,0,0,1430,992,Color.white);
            Heading(savePanel,CreateText(savePanel,"SaveTitle","存档卷册",60,TextAnchor.MiddleCenter,Brass,font),72,410,251);
            var sub=CreateText(savePanel,"SaveSub","选择、创建和管理远征记录",26,TextAnchor.MiddleCenter,TextLight,font);
            Place(sub,mid,0,344,750,42);
            var slotRefs=new SaveSlotPanel.Refs{Rows=new SaveSlotPanel.Row[Game.Gameplay.SaveSlots.Capacity]};
            for(int i=0;i<slotRefs.Rows.Length;i++)
            {
                int number=i+1;
                float y=262f-i*102f;
                var row=new SaveSlotPanel.Row();
                var rowRoot=CreateRect(savePanel,"Slot"+number,mid,mid,Vector2.zero,Vector2.zero);
                Place(rowRoot,mid,0,y,1210,96);
                row.Root=rowRoot.gameObject;
                row.Frame=Art(rowRoot,"row",0,0,1210,96);
                row.Current=Ornament("lit");
                row.Empty=Ornament("empty");
                row.Normal=Ornament("row");
                row.Emblem=Art(rowRoot,"scroll",-523,0,110,84);
                var badge=Art(rowRoot,"gold",36,15,86,36);
                var badgeText=CreateText(badge.transform,"Label","当前",20,TextAnchor.MiddleCenter,Ink,font);
                Place(badgeText,mid,0,0,62,30);
                row.Badge=badge.gameObject;
                row.Name=CreateText(rowRoot,"Name","",27,TextAnchor.MiddleLeft,TextLight,font);
                Place(row.Name,mid,-238,19,432,34);
                row.Info=CreateText(rowRoot,"Info","",21,TextAnchor.MiddleLeft,TextDim,font);
                Place(row.Info,mid,-166,-18,576,30);
                row.Info.horizontalOverflow=HorizontalWrapMode.Wrap;
                row.Info.resizeTextForBestFit=true;
                row.Info.resizeTextMinSize=15;
                row.Info.resizeTextMaxSize=21;
                row.Info.lineSpacing=1.1f;
                row.Switch=CreateButton(rowRoot,"Switch","切换",font,Sea,TextLight,out row.SwitchLabel);
                Place(row.Switch,mid,202,0,140,58); row.SwitchLabel.fontSize=23;
                row.Overwrite=CreateButton(rowRoot,"Overwrite","覆盖",font,Sea,TextLight,out row.OverwriteLabel);
                Place(row.Overwrite,mid,362,0,142,58); row.OverwriteLabel.fontSize=23;
                row.Delete=CreateButton(rowRoot,"Delete","删除",font,Danger,Color.white,out row.DeleteLabel);
                Place(row.Delete,mid,517,0,130,58); row.DeleteLabel.fontSize=23;
                slotRefs.Rows[i]=row;
            }

            slotRefs.NameInput=CreateInput(savePanel,"SlotNameInput","输入存档名称（可留空）",font);
            Place(slotRefs.NameInput,mid,-320,-354,490,62);
            slotRefs.CreateButton=CreateButton(savePanel,"CreateSlot","新建存档",font,new Color32(209,91,76,255),Color.white,out var createLabel);
            Place(slotRefs.CreateButton,mid,65,-354,223,62); createLabel.fontSize=25;
            slotRefs.Status=CreateText(savePanel,"SlotStatus","",20,TextAnchor.MiddleCenter,TextDim,font);
            Place(slotRefs.Status,mid,0,-422,1000,34);
            var slotPanel=savePanel.gameObject.AddComponent<SaveSlotPanel>();
            ui.saves=slotRefs;
            refs.SlotPanel=slotPanel;

            refs.SettingsPanel=settingsPanel.gameObject;
            refs.SettingsCloseButton=CreateButton(settingsPanel,"CloseSettings","返回教学",font,Brass,Ink,out var returnLabel);
            returnLabel.fontSize=34;
            Place(refs.SettingsCloseButton,mid,325,-352,335,80);
            refs.SavePanel=savePanel.gameObject;
            refs.SaveCloseButton=CreateButton(savePanel,"CloseSave","返回主菜单",font,Ink,TextLight,out var saveBack);
            saveBack.fontSize=27;
            Place(refs.SaveCloseButton,mid,430,-354,260,62);
            ui.settingsExit=CloseSeal(refs.SettingsCloseButton,602,406);
            ui.savesExit=CloseSeal(refs.SaveCloseButton,664,445);
            refs.HelpPanel=helpPanel.gameObject;
            refs.HelpCloseButton=CreateButton(helpPanel,"Close","返回    /    Esc",font,Sea,TextLight,out _);
            Place(refs.HelpCloseButton,mid,429,-300,240,66);

            refs.VersionText = CreateText(root, "Version", "", 18, TextAnchor.LowerRight, TextDim, font);
            refs.VersionText.rectTransform.anchorMin = new Vector2(1f, 0f);
            refs.VersionText.rectTransform.anchorMax = new Vector2(1f, 0f);
            refs.VersionText.rectTransform.sizeDelta = new Vector2(700f, 24f);
            refs.VersionText.rectTransform.anchoredPosition = new Vector2(-360f, 18f);

            var screen = root.gameObject.AddComponent<StartScreen>();
            ui.main=refs;
            return screen;
        }

        // ------------------------------------------------------------------
        static RectTransform ModalRoot(Transform parent,string name)
        {
            var root=CreateRect(parent,name,Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero);
            if(name=="EndScreen")Landscape(root);
            var bg=CreateImage(root,"Background",new Color32(4,12,17,192));
            if(name=="EndScreen")bg.color=new Color32(20,9,31,64);
            bg.raycastTarget=true;
            bg.rectTransform.anchorMin=Vector2.zero;
            bg.rectTransform.anchorMax=Vector2.one;
            bg.rectTransform.offsetMin=bg.rectTransform.offsetMax=Vector2.zero;
            return root;
        }

        public static EndScreen BuildEndScreen(Transform canvasRoot, Font font)
        {
            var root=ModalRoot(canvasRoot,"EndScreen");
            var mid=Vector2.one*.5f;
            var refs=new EndScreen.EndScreenRefs();
            Text Line(string id,int size,int y,Color tone)
            {
                var text=CreateText(root,id,"",size,TextAnchor.MiddleCenter,tone,font);
                Place(text,mid,0,y,1020,size*1.6f);
                return text;
            }
            refs.ResultText=Line("Result",102,398,TextLight);
            Heading(root,refs.ResultText,102,398,319);
            refs.Chapter=Line("Chapter",32,302,TextLight);
            refs.StarText=Line("TrialAward",38,220,Brass);
            for(int i=0;i<refs.Stars.Length;i++)
                refs.Stars[i]=Art(root,"starGold",(i-1)*94,219,i==1?93:72,i==1?93:72);
            for(int i=0;i<refs.Values.Length;i++)
            {
                var card=refs.Cards[i]=Art(root,"tablet",(i%3-1)*267,16-i/3*209,199,190);
                string emblem=i==3?"tower":i==5?"medal":"stat"+i;
                refs.Icons[i]=Art(card.transform,emblem,0,37,86,86);
                refs.Icons[i].preserveAspect=true;
                refs.Labels[i]=CreateText(card.transform,"Name","",24,TextAnchor.MiddleCenter,TextLight,font);
                refs.Values[i]=CreateText(card.transform,"Value","",34,TextAnchor.MiddleCenter,TextLight,font);
                Place(refs.Labels[i],mid,0,-60,162,36);
                Place(refs.Values[i],mid,0,-22,176,46);
            }
            for(int i=0;i<6;i++)refs.CampaignIcons[i]=refs.Icons[i].sprite;
            string[] trialIcons={"stat0","stat5","stat3","stat4"};
            for(int i=0;i<4;i++)refs.TrialIcons[i]=Ornament(trialIcons[i]);
            refs.Detail=Line("Detail",28,146,TextLight);
            refs.Boons=Line("Boons",24,-334,TextLight);
            refs.Boons.resizeTextForBestFit=true;
            refs.Boons.resizeTextMinSize=15;
            refs.Boons.resizeTextMaxSize=24;
            refs.Boons.horizontalOverflow=HorizontalWrapMode.Wrap;
            refs.RestartButton=CreateButton(root,"Restart","再来一局",font,Sea,TextLight,out var retry);
            refs.MenuButton=CreateButton(root,"Menu","返回主菜单",font,Ink,TextLight,out var menu);
            refs.NextButton=CreateButton(root,"Next","进军下一关",font,Brass,Ink,out refs.NextLabel);
            retry.fontSize=menu.fontSize=refs.NextLabel.fontSize=27;
            Place(refs.RestartButton,mid,-362,-430,290,82);
            Place(refs.MenuButton,mid,362,-430,290,82);
            Place(refs.NextButton,mid,0,-430,385,94);
            var screen=root.gameObject.AddComponent<EndScreen>();
            canvasRoot.GetComponent<SceneCanvas>().end=refs;
            screen.gameObject.SetActive(false);
            return screen;
        }

        public static GameObject BuildPauseScreen(Transform canvasRoot,Font font,out Button resumeButton,out Button restartButton)
        {
            var root=ModalRoot(canvasRoot,"PauseScreen");
            var mid=Vector2.one*.5f;
            Plate(root,mid,0,0,684,756,Color.white);
            Art(root,"stat5",0,266,130,130);
            var title=CreateText(root,"Title","战斗暂停",57,TextAnchor.MiddleCenter,new Color32(250,249,246,255),font);
            Heading(root,title,54,140,211);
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
