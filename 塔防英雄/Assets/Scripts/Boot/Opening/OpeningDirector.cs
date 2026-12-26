using System;
using static Game.Art.EmberForge;
using Game.Art;
using Game.Data;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Boot
{
    /// <summary>《最后的火种》序章。只负责开场演出，完成后回调现有主菜单。</summary>
    public sealed class OpeningDirector : MonoBehaviour
    {
        public const float Duration = 28f;
        Canvas canvas;
        CanvasGroup group;
        Text chapter, caption, title, subtitle, skip;
        RectTransform topBar, bottomBar;
        Camera lens;
        Vector3 cameraStart;
        Quaternion rotationStart;
        Action completed;
        bool finished;
        Transform sceneRoot;
        readonly EnemySculpt[] host = new EnemySculpt[19];
        readonly Transform[] flames = new Transform[6];
        readonly Transform[] sparks = new Transform[76];
        Transform knight, crystal, sky, sword, ruins, towers;
        Material panorama;
        Light fire;
        float start;
        WatchVista menu;
        DawnGuard guard;
        Transform shield;
        readonly Transform[] bolts = new Transform[6];
        readonly Transform[] fires = new Transform[16];
        readonly Transform[] burst = new Transform[38];
        readonly LineRenderer[] waves = new LineRenderer[2];
        Image veil, rule;
        int chapterIndex = -1;
        static readonly float[] Cuts = {0,5,11,17,23,Duration};
        static readonly string[] Chapters = {"长夜降临","魔潮来袭","孤独的守望者","余烬觉醒","最后的火种"};
        static readonly string[] Lines = {
            "当最后一座城池陷落，黑暗吞没了黎明。",
            "它们从深渊而来，要熄灭世间最后的火种。",
            "而你，是最后的守望者。",
            "只要余烬尚存，长夜便不会永恒。", ""
        };

        public void Play(Camera camera, Action onCompleted)
        {
            lens = camera;
            completed = onCompleted;
            BuildScene();
            BuildUi();
            cameraStart = lens.transform.position;
            rotationStart = lens.transform.rotation;
            start = Time.unscaledTime;
            Animate(0);
        }

        void BuildScene()
        {
            menu = FindObjectOfType<WatchVista>();
            if (menu) menu.gameObject.SetActive(false);
            sceneRoot = Root(transform, "OpeningWorld", Vector3.zero);
            sceneRoot.position = new Vector3(0,0,177);
            sky = Root(sceneRoot,"Dusk",Vector3.zero);
            sky.gameObject.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            panorama = new Material(VisualBuilder.CreateUnlitMaterial(Color.white));
            panorama.mainTexture = Resources.Load<Texture2D>("Evening2");
            var sheet = sky.gameObject.AddComponent<MeshRenderer>();
            sheet.sharedMaterial = panorama;
            sheet.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            sheet.receiveShadows = false;

            Part(sceneRoot,0,-1,4,28,1,1,0x353044,16);
            var rng = new System.Random(91);
            ruins = Root(sceneRoot,"Broken gate",Vector3.zero);
            // Leave a break in the skyline behind the approaching colossus.
            for(int i=0;i<22;i++)
            {
                float side = i%2==0 ? -1 : 1;
                float x = side*(4.7f+i*.67f);
                Part(sceneRoot,x,-.4f,18+i%5,3.7f,rng.Next(3,8),.12f,0x393046,6,side*14);
                for(int j=0;j<3;j++)
                {
                    float px = side*(3.2f+i*.61f+j*.75f);
                    float height = rng.Next(9,33)*.1f;
                    Part(sceneRoot,px,0,12+i%4+j*.5f,height*.29f,height,0,0x242638,6);
                }
            }
            for(int i=0;i<2;i++)
            {
                float side = i==0 ? -1 : 1;
                var gate = Root(ruins,"Shattered keep",new Vector3(side*2.8f,0,4));
                float h = i==0 ? 3.9f : 2.7f;
                Part(gate,0,0,0,1.22f,h,.85f,0x464256);
                for(int k=0;k<3;k++)
                    Part(gate,0,k*h*.48f,0,1.26f-k*.07f,.17f,1,0x696171);
                for(int k=0;k<8;k++)
                {
                    float angle = Mathf.PI*k/4;
                    Part(gate,Mathf.Sin(angle)*.89f,h,Mathf.Cos(angle)*.89f,.25f,
                        rng.Next(1,5)*.14f,.95f,0x554D5F,4);
                }
                for(int k=0;k<4;k++)
                {
                    float a = (k-1.5f)*.65f;
                    Part(gate,Mathf.Sin(a)*1.12f,h*.55f,-Mathf.Cos(a)*1.12f,.073f,.56f,.7f,Fire,4);
                }
                for(int j=0;j<22;j++)
                    Part(ruins,side*(1.25f+.32f*(j%10)),-.08f,2.3f-j%4,.3f,
                        rng.Next(2,10)*.09f,.85f,0x554957,5,rng.Next(-32,32));
            }
            for(int i=0;i<fires.Length;i++)
                fires[i]=Part(ruins,(i%2==0?-1:1)*(1.6f+.34f*(i%7)),.18f,1.7f-i%3,.18f,.7f,0,Fire,5);
            for(int i=0;i<120;i++)
            {
                float x = rng.Next(-100,101)*.085f, z = rng.Next(-50,135)*.1f;
                Part(sceneRoot,x,-.035f,z,rng.Next(1,6)*.07f,.052f,.91f,
                    i%4==0 ? 0x715044 : 0x494154,5);
            }

            towers = Root(sceneRoot,"Beacon line",Vector3.zero);
            for(int i=0;i<flames.Length;i++)
            {
                float x = (i%2==0 ? -1 : 1)*(2.1f+i/2*1.6f);
                var b = Root(towers,"Beacon",new Vector3(x,0,1+i/2*1.5f));
                Part(b,0,0,0,.64f,.32f,.83f,Iron);
                Part(b,0,.32f,0,.47f,1.38f,.72f,0x54516A);
                Part(b,0,1.5f,0,.38f,.36f,1.55f,Gold);
                Part(b,0,1.86f,0,.6f,.14f,.91f,Iron);
                for(int j=0;j<4;j++)
                    Part(b,.42f*Mathf.Sin(j*1.57f),2,.42f*Mathf.Cos(j*1.57f),.13f,.38f,.6f,Gold,4);
                Part(b,0,.43f,0,.49f,.085f,1,Gold);
                for(int j=0;j<5;j++)
                    Part(b,.38f*Mathf.Sin(j*1.257f),.55f,.38f*Mathf.Cos(j*1.257f),.065f,.93f,1,0x252431,4);
                bolts[i] = Part(towers,0,0,0,.09f,1.45f,0,Ice,6);
                flames[i] = Part(b,0,2,0,.34f,.9f,0,Fire,6);
            }
            // ResetPose zeros the visual child. Its parent owns the marching position.
            for(int i=0;i<host.Length;i++)
            {
                bool boss = i==18, brute = i%3==0;
                var actor = Root(sceneRoot,boss?"Colossus":"Vanguard",March(i,0));
                actor.localRotation = Quaternion.Euler(0,180,0);
                var visual = Root(actor,"Skin",Vector3.zero);
                EnemySculpt.Build(visual,boss ? new Vector3(3.2f,4.4f,3.2f) :
                    brute ? new Vector3(1.1f,1.6f,1.1f) : new Vector3(.87f,1.15f,.87f),
                    boss ? "boss" : brute ? "brute" : i%2==0 ? "runner" : "raider",BossForm.Colossus);
                host[i] = visual.GetComponent<EnemySculpt>();
            }
            knight = Root(sceneRoot,"Last guard",Vector3.zero);
            Knight(knight,new Vector3(1.1f,2.2f,1.1f),"warden");
            sword = knight.Find("warden/Sunblade");
            guard = sword.parent.GetComponent<DawnGuard>();
            guard.Showcase();
            shield = sword.parent.Find("Aegis");
            for(int i=0;i<burst.Length;i++)
                burst[i] = Part(sceneRoot,0,0,0,.05f,.21f,0,i%3==0 ? Ice : Fire,4);
            for(int i=0;i<waves.Length;i++)
            {
                var line = waves[i] = Root(sceneRoot,"Shockwave",Vector3.zero).gameObject.AddComponent<LineRenderer>();
                line.sharedMaterial = VisualBuilder.CreateUnlitMaterial(i==0 ? new Color(1,.42f,.09f) : new Color(.4f,1,.94f));
                line.useWorldSpace = false;
                line.loop = true;
                line.positionCount = 80;
                for(int j=0;j<80;j++)
                {
                    float a = j*Mathf.PI/40;
                    line.SetPosition(j,new Vector3(Mathf.Cos(a),0,Mathf.Sin(a)));
                }
            }
            crystal = Root(sceneRoot,"Heart",new Vector3(-1.35f,0,.25f));
            RelicSculpt.Crystal(crystal.gameObject);
            fire = Root(sceneRoot,"Firelight",new Vector3(-1,1.6f,-1.3f)).gameObject.AddComponent<Light>();
            fire.type = LightType.Point;
            fire.color = new Color32(255,129,57,255);
            fire.range = 8;
            for(int i=0;i<sparks.Length;i++)
                sparks[i] = Part(sceneRoot,0,0,0,.02f,.07f,0,Fire,4);
        }

        static Vector3 March(int i,float distance)
        {
            if(i==18) return new Vector3(0,0,13-distance*.68f);
            return new Vector3((i%9-4)*1.55f+(i/9)*.65f,0,8.7f+i/9*2.1f+.35f*Mathf.Sin(i*93)-distance);
        }

        void OnDestroy()
        {
            if(panorama) Destroy(panorama);
            if(menu && !finished) menu.gameObject.SetActive(true);
        }

        void BuildUi()
        {
            var root = new GameObject("OpeningOverlay");
            root.transform.SetParent(transform, false);
            canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1000;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920,1080);
            scaler.matchWidthOrHeight = 1f;
            group = root.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;

            topBar = MakeBar(root.transform, true);
            bottomBar = MakeBar(root.transform, false);
            chapter = MakeText(root.transform, 28, TextAnchor.MiddleCenter, new Color(1f,.76f,.42f,1f));
            chapter.rectTransform.anchorMin = new Vector2(.5f,.5f); chapter.rectTransform.anchorMax = chapter.rectTransform.anchorMin;
            chapter.rectTransform.sizeDelta = new Vector2(900,60); chapter.rectTransform.anchoredPosition = new Vector2(0,492);
            caption = MakeText(root.transform, 34, TextAnchor.MiddleCenter, Color.white);
            caption.rectTransform.anchorMin = new Vector2(.5f,.5f); caption.rectTransform.anchorMax = caption.rectTransform.anchorMin;
            caption.rectTransform.sizeDelta = new Vector2(1100,150); caption.rectTransform.anchoredPosition = new Vector2(0,-481);
            title = MakeText(root.transform, 92, TextAnchor.MiddleCenter, new Color(1f,.85f,.53f,1f));
            title.gameObject.AddComponent<GildedTitle>();
            title.fontStyle = FontStyle.Bold; title.rectTransform.anchorMin = new Vector2(.5f,.5f); title.rectTransform.anchorMax = title.rectTransform.anchorMin;
            title.rectTransform.sizeDelta = new Vector2(1200,130); title.rectTransform.anchoredPosition = new Vector2(-426,38);
            subtitle = MakeText(root.transform, 25, TextAnchor.MiddleCenter, new Color(1f,.92f,.72f,1f));
            subtitle.rectTransform.anchorMin = new Vector2(.5f,.5f); subtitle.rectTransform.anchorMax = subtitle.rectTransform.anchorMin;
            subtitle.rectTransform.sizeDelta = new Vector2(900,96); subtitle.rectTransform.anchoredPosition = new Vector2(-426,-81);
            title.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(3,-4);
            subtitle.gameObject.AddComponent<Shadow>();
            rule = MakeBar(root.transform,false).GetComponent<Image>();
            rule.rectTransform.anchorMin = rule.rectTransform.anchorMax = new Vector2(.5f,.5f);
            rule.rectTransform.anchoredPosition = new Vector2(-426,-29);
            rule.color = new Color(1,.74f,.34f);
            skip = MakeText(root.transform, 18, TextAnchor.MiddleRight, new Color(1,1,1,.72f));
            skip.text = "ESC / 空格  跳过序章"; skip.rectTransform.anchorMin = new Vector2(1,0); skip.rectTransform.anchorMax = new Vector2(1,0);
            skip.rectTransform.pivot = new Vector2(1,0); skip.rectTransform.sizeDelta = new Vector2(260,40); skip.rectTransform.anchoredPosition = new Vector2(-34,22);
            veil = MakeBar(root.transform,false).GetComponent<Image>();
            veil.rectTransform.anchorMax = Vector2.one;
            veil.raycastTarget = false;
            topBar.sizeDelta = new Vector2(0,94);
            bottomBar.sizeDelta = new Vector2(0,118);

        }

        RectTransform MakeBar(Transform parent, bool top)
        {
            var go = new GameObject(top ? "CinemaTop" : "CinemaBottom"); go.transform.SetParent(parent, false);
            var image = go.AddComponent<Image>(); image.color = Color.black;
            var rt = image.rectTransform; rt.anchorMin = new Vector2(0, top ? 1 : 0); rt.anchorMax = new Vector2(1, top ? 1 : 0);
            rt.pivot = new Vector2(.5f, top ? 1 : 0); rt.sizeDelta = new Vector2(0,0); rt.anchoredPosition = Vector2.zero; return rt;
        }

        Text MakeText(Transform parent, int size, TextAnchor anchor, Color color)
        {
            var go = new GameObject("OpeningText"); go.transform.SetParent(parent, false);
            var text = go.AddComponent<Text>();
            // Unity 2022.3 已移除 Arial.ttf 这个内置资源名，使用兼容的运行时字体。
            text.font = chapter ? chapter.font : UiBuilder.ResolveFont();
            text.fontSize = size; text.alignment = anchor; text.color = color; text.raycastTarget = false; return text;
        }

        void LateUpdate()
        {
            if(finished) return;
            float t = Time.unscaledTime-start;
            if(t>=Duration || Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Space))
            {
                Finish();
                return;
            }
            Animate(t);
        }

        static float Ease(float t,float a,float b) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
        static float Pulse(float t,float a,float b,float c) => Ease(t,a,b)*(1-Ease(t,b,c));

        void ChangeChapter(int index)
        {
            chapterIndex = index;
            chapter.text = Chapters[index];
            caption.text = Lines[index];
            title.text = index==4 ? "余 烬 守 望" : "";
            subtitle.text = index==4 ? "E M B E R   W A T C H\n余烬未灭，守望不息。" : "";
            ruins.gameObject.SetActive(index==0);
            towers.gameObject.SetActive(index==3);
            knight.gameObject.SetActive(index>=2);
            crystal.gameObject.SetActive(index==2 || index==3);
            RelicSculpt.SetResonance(crystal.gameObject,index==3);
            foreach(var body in host) body.transform.parent.gameObject.SetActive(index==1 || index==3);
        }

        void Animate(float t)
        {
            int index = 0;
            while(index<4 && t>=Cuts[index+1]) index++;
            if(index!=chapterIndex) ChangeChapter(index);
            float age = t-Cuts[index], left = Cuts[index+1]-t;
            float opacity = Ease(age,.08f,.56f)*Ease(left,.1f,.52f);
            chapter.canvasRenderer.SetAlpha(opacity);
            caption.canvasRenderer.SetAlpha(opacity);
            float reveal = Ease(t,23.28f,24.55f);
            title.canvasRenderer.SetAlpha(reveal);
            title.rectTransform.localScale = Vector3.one*Mathf.Lerp(1.13f,1,reveal);
            subtitle.canvasRenderer.SetAlpha(Ease(t,24,25.25f));
            rule.rectTransform.sizeDelta = new Vector2(488*reveal,2);
            float dark = 1-Ease(t,0,.78f)*Ease(left,0,index==4 ? .85f : .19f)*Ease(age,0,.25f);
            float flash = Pulse(t,16.72f,17,17.47f)+.55f*Pulse(t,22.76f,23,23.47f);
            veil.color = flash>0 ? new Color(1,.89f,.63f,flash) : new Color(.035f,.025f,.07f,dark);
            panorama.color = Color.Lerp(new Color(.69f,.58f,.77f),Color.white,Ease(t,16.5f,19));
            if(index==0)
                for(int i=0;i<fires.Length;i++)
                {
                    fires[i].localScale = new Vector3(.18f,.68f+.34f*Mathf.Sin(t*9+i*4),.18f);
                    fires[i].localRotation = Quaternion.Euler(0,t*27,14+11*Mathf.Sin(i+t*7));
                }
            if(index==1 || index==3) MarchHost(t);
            if(index>=2) GuardPose(t);
            if(index==3) LightBeacons(t);
            Effects(t);
            CameraShot(t,index,age);
        }

        void MarchHost(float t)
        {
            float advance = Mathf.Clamp(t-5,0,6)*.51f + Mathf.Clamp(t-17,0,6)*.18f;
            float wind = Ease(t,7.6f,9.23f)*(1-Ease(t,9.23f,9.68f));
            float slam = Pulse(t,9.23f,9.68f,10.96f);
            for(int i=0;i<host.Length;i++)
            {
                bool boss = i==18;
                var actor = host[i].transform.parent;
                float hit = Pulse(t,21.57f,21.82f,22.8f);
                float stride = boss ? 1 : 1+.075f*Mathf.Sin(i*14);
                actor.localPosition = March(i,advance*stride)+Vector3.forward*hit*(boss?.22f:.64f);
                host[i].Pose(1,false,0,boss?(int)BossMove.Quake:-1,boss?wind:0,
                    boss ? 23*slam-8*wind-12*hit : -19*hit,0,false,slam);
            }
        }

        void GuardPose(float t)
        {
            float raise = Ease(t,13.45f,16.45f);
            float strike = Ease(t,16.45f,16.98f);
            float hold = raise*(1-Ease(t,17.1f,18.6f));
            float brace = Pulse(t,12.8f,14.2f,15.85f);
            guard.Stance(3,hold,strike,brace>.45f,0);
            shield.localPosition = new Vector3(-.64f+.26f*brace,1.01f+.16f*brace,.23f+.34f*brace);
            shield.localRotation = Quaternion.Euler(90,-23+21*brace,0);
            sword.localPosition = Vector3.Lerp(new Vector3(.64f,.81f,.21f),
                Vector3.Lerp(new Vector3(.56f,1.62f,.12f),new Vector3(.25f,.68f,.8f),strike),hold);
            sword.localRotation = Quaternion.Slerp(Quaternion.Euler(12+4*Mathf.Sin(t*2),0,-18),
                Quaternion.Slerp(Quaternion.Euler(-32,0,-22),Quaternion.Euler(96,0,24),strike),hold);
            knight.localRotation = Quaternion.Euler(0,t<17 ? 208-22*raise : t<23 ? 8 : 198,0);
            crystal.localRotation = Quaternion.Euler(0,t*32,0);
        }

        void LightBeacons(float t)
        {
            for(int i=0;i<flames.Length;i++)
            {
                float k = Ease(t,17.32f+i*.41f,17.78f+i*.41f);
                flames[i].localScale = new Vector3(.34f,1.12f+.18f*Mathf.Sin(11*t+i),.34f)*k;
                flames[i].localRotation = Quaternion.Euler(0,t*90,8*Mathf.Sin(t*6+i));
                float u = Mathf.InverseLerp(20.18f+i*.125f,21.7f+i*.028f,t);
                var bolt = bolts[i];
                bolt.gameObject.SetActive(u>0 && u<1);
                if(u<=0 || u>=1) continue;
                Vector3 a = flames[i].parent.localPosition+Vector3.up*2.7f;
                Vector3 b = host[18].transform.parent.localPosition+new Vector3((i%2-.5f)*.9f,2.7f,-1.1f);
                bolt.localPosition = Vector3.Lerp(a,b,u)+Vector3.up*(5*u*(1-u));
                bolt.localRotation = Quaternion.FromToRotation(Vector3.up,a-b-Vector3.up*(5-10*u));
            }
        }

        void Effects(float t)
        {
            float impact = Pulse(t,9.58f,9.72f,10.37f);
            float dawn = Pulse(t,16.4f,17.1f,18.9f);
            float hit = Pulse(t,21.6f,21.82f,22.68f);
            fire.transform.localPosition = t<11 ? new Vector3(0,1.5f,t<5?1:6) :
                t<20 || t>=23 ? new Vector3(-1,1.6f,-1.3f) : new Vector3(0,2,7);
            fire.intensity = 4+impact*24+dawn*16+hit*32+Mathf.Sin(t*8)*.5f;
            fire.color = Color.Lerp(new Color32(255,129,57,255),new Color32(79,229,255,255),dawn+hit);
            for(int i=0;i<2;i++)
            {
                var line = waves[i];
                float u = i==0 ? Mathf.InverseLerp(9.62f,11,t) : Mathf.InverseLerp(17,19.95f,t);
                line.enabled = u>0 && u<1;
                if(!line.enabled) continue;
                line.transform.localPosition = new Vector3(0,.095f,i==0?9:0);
                line.transform.localScale = Vector3.one*(.14f+u*(i==0?11:9));
                line.widthMultiplier = .13f*(1-u);
            }
            float elapsed = t<11 ? t-9.61f : t<20 ? t-17 : t-21.69f;
            Vector3 source = t<11 ? new Vector3(0,.2f,9) : t<20 ? new Vector3(-1.35f,1,.25f) : new Vector3(0,2.7f,9);
            for(int i=0;i<burst.Length;i++)
            {
                float u = elapsed-.027f*(i%6);
                var bit = burst[i];
                bool active = u>0 && u<1.22f;
                if(bit.gameObject.activeSelf!=active) bit.gameObject.SetActive(active);
                if(!active) continue;
                Vector3 velocity = new Vector3(5*Mathf.Sin(i*39),2+i%6,-2+3*Mathf.Cos(i*39));
                bit.localPosition = source+velocity*u-Vector3.up*(4.9f*u*u);
                bit.localRotation = Quaternion.FromToRotation(Vector3.up,velocity-Vector3.up*(9.8f*u));
                bit.localScale = new Vector3(.05f,.32f,.05f)*(1-u/1.22f);
            }
            for(int i=0;i<sparks.Length;i++)
            {
                float a = Mathf.Repeat(i*.618f+t*(.12f+i%4*.03f),1);
                float size = (.012f+i%3*.006f)*Mathf.Sin(a*Mathf.PI);
                var spark = sparks[i];
                spark.localPosition = new Vector3(6*Mathf.Sin(43*i)+.58f*Mathf.Sin(a*5+i),a*4,i%12-2);
                spark.localScale = new Vector3(size,size*2.6f,size);
                spark.localRotation = Quaternion.Euler(0,0,30*Mathf.Sin(i+t*2));
            }
        }

        void CameraShot(float t,int index,float age)
        {
            float u = Ease(age,0,Cuts[index+1]-Cuts[index]);
            float kick = Pulse(t,9.64f,9.73f,10.31f)+Pulse(t,21.69f,21.8f,22.35f);
            Vector3 shake = new Vector3(.043f*Mathf.Sin(49*t),.085f*Mathf.Sin(68*t),0)*kick;
            switch(index)
            {
                case 0:
                    Frame(Vector3.Lerp(new Vector3(-3.2f,3.1f,-8),new Vector3(.15f,.95f,-3.9f),u),new Vector3(0,1.62f,3));
                    break;
                case 1:
                    Frame(new Vector3(1.2f-2.1f*u,1.35f-.53f*u,-2.1f+.35f*u)+shake,new Vector3(0,1.9f+.47f*Pulse(t,7.4f,9.23f,9.74f),9));
                    break;
                case 2:
                    Frame(new Vector3(-2.2f+2.9f*u,1.04f,-5.23f-.79f*Ease(age,2,5)),new Vector3(-.38f,1.24f+.17f*u,0));
                    break;
                case 3:
                    float pull = Ease(age,0,3.85f);
                    Frame(new Vector3(-.85f+1.15f*pull,1.75f+2.05f*pull,-5.9f-4.55f*pull+1.4f*Ease(age,4,6))+shake,new Vector3(0,1.44f,2.3f));
                    break;
                default:
                    Frame(new Vector3(-1.25f,1.24f,-5.83f+.48f*u),new Vector3(-1.18f,1.17f,0));
                    break;
            }
        }

        void Frame(Vector3 eye,Vector3 aim)
        {
            var rotation = Quaternion.LookRotation(aim-eye);
            lens.transform.SetPositionAndRotation(sceneRoot.position+eye,rotation);
            const float depth = 43;
            float height = 2*depth*Mathf.Tan(lens.fieldOfView*.5f*Mathf.Deg2Rad);
            sky.SetPositionAndRotation(lens.transform.position+lens.transform.forward*depth,rotation);
            sky.localScale = new Vector3(height*Mathf.Max(1.78f,lens.aspect),height,1);
        }

        void Finish()
        {
            if (finished) return; finished = true;
            if (lens) { lens.transform.position = cameraStart; lens.transform.rotation = rotationStart; }
            if (menu) menu.gameObject.SetActive(true);
            completed?.Invoke();
            Destroy(gameObject);
        }
    }
}
