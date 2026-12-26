using Game.Core;
using UnityEngine;

namespace Game.Art
{
    public static class FrontierRuins
    {
        static Material stone;

        public static void Build(Transform world)
        {
            if (!stone)
                stone = ForgePalette.Create("Old watch", new[] {
                    0xB5A689, 0x817C77, 0x352E35, 0x69666A,
                    0x835334, 0x9D3229, 0x698044, 0x948B7D, 0xFFBD52
                }, .02f, .13f, 8, .32f);

            var ruin = Object.Instantiate(Resources.Load<GameObject>("FrontierRuins"), world, false);
            ruin.name = "Old watch";
            ruin.transform.localPosition = new Vector3(-10.85f, 0, -7.65f);
            ruin.GetComponentInChildren<Renderer>().sharedMaterial = stone;

            var body = WorldGeometry.Body(ruin.transform);
            Block(body, 0, 0, 2.58f, 4.15f, 2.58f);
            Block(body, -1.07f, 0, .5f, 4.75f, 2.58f);
            Block(body, 2.33f, -.87f, 2.17f, 1.61f, .52f);
            Block(body, 4.2f, -.91f, 1.61f, .71f, .53f);
            Block(body, -2.53f, -.81f, 2.61f, 1.84f, .53f);
            Block(body, -3.93f, -.8f, .63f, 1.38f, .63f);
        }

        static void Block(GameObject body, float x, float z, float width, float height, float depth)
        {
            var box = body.AddComponent<BoxCollider>();
            box.center = new Vector3(x, height * .5f, z);
            box.size = new Vector3(width, height, depth);
        }
    }
}
