using UnityEngine;

namespace Game.Core
{
    // 对应 TagManager 的两个专用层。实体挡住英雄和镜头，第二层只参与取景。
    // 保持网格、塔槽、塔的鼠标拾取器及敌人各自原有的层。
    public static class WorldGeometry
    {
        public const int SolidLayer = 8, ViewLayer = 9;
        public const int SolidMask = 1 << SolidLayer;
        public const int ViewMask = SolidMask | (1 << ViewLayer);

        public static GameObject Body(Transform root, int layer = SolidLayer)
        {
            var body = new GameObject(layer == SolidLayer ? "Solid" : "Camera guard") { layer = layer };
            body.transform.SetParent(root, false);
            return body;
        }
    }
}
