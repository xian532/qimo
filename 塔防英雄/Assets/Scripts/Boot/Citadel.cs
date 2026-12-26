using UnityEngine;
using UnityEngine.UI;

namespace Game.Boot
{
    public static partial class UiBuilder
    {
        static Sprite Cut(string id,int x,int y,int width,int height,int border)
        {
            var atlas=Resources.Load<Texture2D>("Citadel");
            var sprite=Sprite.Create(atlas,new Rect(x,atlas.height-y-height,width,height),
                Vector2.one*.5f,100,0,SpriteMeshType.FullRect,Vector4.one*border);
            sprite.name=id;
            return ornaments[id]=sprite;
        }

        internal static void Skin(Image image,string id)
        {
            image.sprite=Ornament(id);
            image.type=image.sprite.border==Vector4.zero?Image.Type.Simple:Image.Type.Sliced;
            image.color=Color.white;
        }

        static Image Art(Transform parent,string id,float x,float y,float width,float height)
        {
            var image=CreateImage(parent,id,Color.white);
            Skin(image,id);
            Place(image,Vector2.one*.5f,x,y,width,height);
            return image;
        }

        static void Landscape(Transform parent)
        {
            var go=new GameObject("Ramparts",typeof(RectTransform),typeof(RawImage));
            go.transform.SetParent(parent,false);
            var image=go.GetComponent<RawImage>();
            image.texture=Resources.Load<Texture2D>("Ramparts");
            image.raycastTarget=false;
            var r=image.rectTransform;
            r.anchorMin=Vector2.zero;
            r.anchorMax=Vector2.one;
            r.offsetMin=r.offsetMax=Vector2.zero;
        }

        static void Heading(Transform parent,Text text,int size,float y,float spacing)
        {
            text.fontSize=size;
            var title=text.gameObject;
            title.AddComponent<GildedTitle>();
            var rim=title.AddComponent<Outline>();
            rim.effectColor=new Color32(96,43,18,241);
            rim.effectDistance=new Vector2(1.6f,-2.4f);
            text.fontStyle=FontStyle.Bold;
            text.color=new Color32(255,224,148,255);
            Place(text,Vector2.one*.5f,0,y,spacing*2,size*1.4f);
            foreach(int side in new[]{-1,1})
            {
                var trim=Art(parent,"flourish",side*spacing,y-10,154,43);
                trim.rectTransform.localScale=new Vector3(-side,1,1);
            }
        }

        static Button CloseSeal(Button back,float x,float y)
        {
            var image=Art(back.transform.parent,"exit",x,y,86,86);
            image.name="CloseSeal";
            image.raycastTarget=true;
            var b=image.gameObject.AddComponent<Button>();
            b.targetGraphic=image;
            b.navigation=new Navigation{mode=Navigation.Mode.None};
            return b;
        }

        static Slider Volume(Transform parent,Font font,string id,string title,float y,out Text value)
        {
            var mid=Vector2.one*.5f;
            Art(parent,id,-466,y,101,101);
            var label=CreateText(parent,id+"Label",title,34,TextAnchor.MiddleLeft,TextLight,font);
            Place(label,mid,-223,y+34,345,50);
            value=CreateText(parent,id+"Value","",38,TextAnchor.MiddleCenter,Brass,font);
            Place(value,mid,462,y-12,130,55);
            var track=Art(parent,"rail",0,y-18,794,42);
            track.raycastTarget=true;
            var slider=track.gameObject.AddComponent<Slider>();
            slider.navigation=new Navigation{mode=Navigation.Mode.None};
            var area=CreateRect(track.transform,"Range",Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero);
            area.offsetMin=new Vector2(21,10);
            area.offsetMax=new Vector2(-21,-10);
            var fill=Art(area,"flame",0,0,0,0).rectTransform;
            fill.anchorMin=Vector2.zero;
            fill.anchorMax=Vector2.one;
            var orb=Art(area,"orb",0,0,56,34);
            orb.raycastTarget=true;
            slider.fillRect=fill;
            slider.handleRect=orb.rectTransform;
            slider.targetGraphic=orb;
            slider.SetValueWithoutNotify(.8f);
            value.text="80";
            return slider;
        }

        static void ConnectVolume(Slider slider,Text value,System.Func<float> read,System.Action<float> write)
        {
            slider.SetValueWithoutNotify(Mathf.Round(read()*100f)/100f);
            void Show(float v)=>value.text=Mathf.RoundToInt(v*100).ToString();
            Show(slider.value);
            slider.onValueChanged.AddListener(v=>
            {
                float level=Mathf.Round(v*100f)/100f;
                if(!Mathf.Approximately(level,read()))write(level);
                Show(read());
            });
        }
    }
}
