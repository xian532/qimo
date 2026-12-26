using UnityEngine;
using UnityEngine.UI;

namespace Game.Boot
{
    // UGUI 文本的每个字形占四个顶点，保留原有透明度与失败时的红色。
    public sealed class GildedTitle : BaseMeshEffect
    {
        public override void ModifyMesh(VertexHelper mesh)
        {
            if(!IsActive())return;
            var v=UIVertex.simpleVert;
            for(int i=0;i+3<mesh.currentVertCount;i+=4)
            {
                mesh.PopulateUIVertex(ref v,i);
                var color=v.color;
                if(color.g<160)continue;
                for(int j=0;j<4;j++)
                {
                    mesh.PopulateUIVertex(ref v,i+j);
                    v.color=j<2?new Color32(255,249,209,color.a):new Color32(229,148,56,color.a);
                    mesh.SetUIVertex(v,i+j);
                }
            }
        }
    }
}
