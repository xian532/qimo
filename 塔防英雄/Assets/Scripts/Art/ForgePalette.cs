using UnityEngine;

namespace Game.Art
{
    // Geometry encodes each flat swatch as the centre of one texel. Keep a single draw per mesh.
    public static class ForgePalette
    {
        public static Material Create(string name, int[] colors, float metallic = .12f,
            float smoothness = .26f, int glowStart = -1, float glow = .5f)
        {
            // Always clone. The source material belongs to VisualBuilder's global cache.
            var mat = new Material(VisualBuilder.CreateMaterial(Color.white, metallic, smoothness)) { name = name };
            var ramp = new Color32[colors.Length];
            for (int i = 0; i < ramp.Length; ++i)
            {
                int hex = colors[i];
                ramp[i] = new Color32((byte)(hex >> 16), (byte)(hex >> 8), (byte)hex, 255);
            }
            mat.mainTexture = MakeStrip(name, ramp);
            if (glowStart >= 0 && glowStart < colors.Length && mat.HasProperty("_EmissionMap"))
            {
                for (int i = 0; i < glowStart; ++i) ramp[i] = Color.black;
                mat.EnableKeyword("_EMISSION");
                mat.SetTexture("_EmissionMap", MakeStrip(name + " glow", ramp));
                mat.SetColor("_EmissionColor", Color.white * glow);
            }
            return mat;
        }

        static Texture2D MakeStrip(string name, Color32[] pixels)
        {
            var strip = new Texture2D(pixels.Length, 1, TextureFormat.RGBA32, false)
            {
                name = name, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp
            };
            strip.SetPixels32(pixels);
            strip.Apply(false, true);
            return strip;
        }
    }
}
