using System.Collections.Generic;
using Game.Data;
using UnityEngine;

namespace Game.Art
{
    /// <summary>
    /// 程序化几何体构建：全部占位资源由代码生成，不依赖外部美术资产。
    /// 配色取自策划案 9.2 节的色彩板与四层明度阶梯。
    /// 材质使用 URP/Lit（PBR），并对内置 Standard 做回退，兼容不同渲染管线。
    /// </summary>
    // @trace ART-002, ART-003, ART-004
    public static class VisualBuilder
    {
        // 色彩板（策划案 9.2）
        public static readonly Color StoneBlue = new Color32(0x4A, 0x6F, 0xA5, 0xFF);
        public static readonly Color EmberOrange = new Color32(0xE8, 0x83, 0x3A, 0xFF);
        public static readonly Color MoltenRed = new Color32(0xD9, 0x43, 0x2F, 0xFF);
        public static readonly Color NightPurple = new Color32(0x24, 0x1C, 0x33, 0xFF);
        public static readonly Color GraphiteBlack = new Color32(0x1A, 0x17, 0x21, 0xFF);
        public static readonly Color CrystalTeal = new Color32(0x3F, 0xD8, 0xC8, 0xFF);

        // 明度阶梯：背景 15% → 地形 30% → 角色 50% → 特效 78%
        public static readonly Color BackgroundLayer = new Color32(0x24, 0x1C, 0x33, 0xFF);
        public static readonly Color TerrainLayer = new Color32(0x3A, 0x3F, 0x4A, 0xFF);
        public static readonly Color CharacterLayer = new Color32(0x78, 0x82, 0x96, 0xFF);
        public static readonly Color EffectLayer = new Color32(0xE8, 0xC8, 0x8A, 0xFF);

        private static readonly Dictionary<int, Material> _materialCache = new Dictionary<int, Material>();
        private static Shader _pbrShader;

        /// <summary>当前使用的 PBR 着色器。运行时由引导层用材质资产注入，保证打包后不被裁剪。</summary>
        public static Shader PbrShader => _pbrShader;

        /// <summary>注入着色器来源。传入工程内材质资产所使用的着色器，可保证其被打进安装包。</summary>
        public static void SetShaderSource(Shader shader)
        {
            if (shader != null) _pbrShader = shader;
        }

        private static Shader ResolveShader()
        {
            if (_pbrShader != null) return _pbrShader;

            var urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit != null)
            {
                _pbrShader = urpLit;
                return _pbrShader;
            }

            var standard = Shader.Find("Standard");
            if (standard != null)
            {
                _pbrShader = standard;
                return _pbrShader;
            }

            var simpleLit = Shader.Find("Universal Render Pipeline/Simple Lit");
            if (simpleLit != null)
            {
                _pbrShader = simpleLit;
                return _pbrShader;
            }

            Debug.LogError("[VisualBuilder] no usable PBR shader found (URP/Lit, Standard, URP/Simple Lit).");
            return null;
        }

        /// <summary>创建一份带 PBR 参数的材质。相同参数复用同一份实例，减少绘制批次与 GC。</summary>
        public static Material CreateMaterial(Color color, float metallic, float smoothness, Color emission = default)
        {
            int key = ComputeKey(color, metallic, smoothness, emission);
            if (_materialCache.TryGetValue(key, out var cached) && cached != null) return cached;

            var shader = ResolveShader();
            if (shader == null) return null;

            var material = new Material(shader) { name = $"EW_{ColorUtility.ToHtmlStringRGB(color)}" };
            ApplyColor(material, color);

            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", metallic);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
            if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", smoothness);

            if (emission.maxColorComponent > 0f)
            {
                material.EnableKeyword("_EMISSION");
                if (material.HasProperty("_EmissionColor")) material.SetColor("_EmissionColor", emission);
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }

            _materialCache[key] = material;
            return material;
        }

        /// <summary>不受光照影响的纯色材质，用于世界空间血条与 UI 贴片。</summary>
        public static Material CreateUnlitMaterial(Color color)
        {
            int key = ComputeKey(color, -1f, -1f, default);
            if (_materialCache.TryGetValue(key, out var cached) && cached != null) return cached;

            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Unlit/Color");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            if (shader == null) return CreateMaterial(color, 0f, 0.2f);

            var material = new Material(shader) { name = $"EW_Unlit_{ColorUtility.ToHtmlStringRGB(color)}" };
            ApplyColor(material, color);
            if (material.HasProperty("_Surface")) material.SetFloat("_Surface", 1f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetInt("_ZWrite", 0);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;

            _materialCache[key] = material;
            return material;
        }

        private static int ComputeKey(Color color, float metallic, float smoothness, Color emission)
        {
            unchecked
            {
                int hash = color.GetHashCode();
                hash = hash * 397 ^ metallic.GetHashCode();
                hash = hash * 397 ^ smoothness.GetHashCode();
                hash = hash * 397 ^ emission.GetHashCode();
                return hash;
            }
        }

        private static void ApplyColor(Material material, Color color)
        {
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            else if (material.HasProperty("_Color")) material.SetColor("_Color", color);
        }

        private static GameObject CreatePrimitive(PrimitiveType type, Transform parent, string name,
            Vector3 localPosition, Vector3 localScale, Color color, float metallic, float smoothness)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = localScale;

            var collider = go.GetComponent<Collider>();
            if (collider != null) SafeDestroy(collider);

            var renderer = go.GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                renderer.sharedMaterial = CreateMaterial(color, metallic, smoothness);
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }
            return go;
        }

        /// <summary>编辑器态下必须用 DestroyImmediate，否则 Unity 会报错「edit mode 不能调 Destroy」。</summary>
        public static void SafeDestroy(Object target)
        {
            if (target == null) return;
            if (Application.isPlaying) Object.Destroy(target);
            else Object.DestroyImmediate(target);
        }

        /// <summary>英雄：躯干 + 肩甲 + 剑。</summary>
        public static void BuildHeroVisual(Transform parent, HeroConfig config)
        {
            EmberForge.Knight(parent, config != null ? config.VisualScale : new Vector3(.9f,1.8f,.9f), "warden");
        }

        /// <summary>敌人：按类型生成不同剪影，保证 25% 缩略图下仍可分辨。</summary>
        public static void BuildEnemyVisual(Transform parent, EnemyConfig config, BossForm form = BossForm.Lord)
        {
            EnemySculpt.Build(parent, config != null ? config.VisualScale : Vector3.one, config != null ? config.EnemyId : "grunt", form);
        }

        /// <summary>塔：底座 + 塔身 + 炮口，按塔种区分颜色与体量。</summary>
        public static void BuildTowerVisual(Transform parent, TowerConfig config)
        {
            EmberForge.Bastion(parent, config);
        }

        // 城门外壳沿用原有六棱塔柱、火冠和内圈焰纹。外层按材质合为一个可复用的网格。
        static Mesh gateRelief;
        public static void BuildGateDetail(Transform gate)
        {
            if (!gateRelief) gateRelief = MakeGateRelief();
            var trim = EmberForge.Root(gate, "Dusk arch", Vector3.zero);
            trim.gameObject.AddComponent<MeshFilter>().sharedMesh = gateRelief;
            trim.gameObject.AddComponent<MeshRenderer>().sharedMaterials = new[]
            {
                CreateMaterial(new Color32(79, 91, 118, 255), .14f, .26f),
                CreateMaterial(new Color32(235, 160, 75, 255), .46f, .48f),
                CreateMaterial(new Color32(149, 35, 49, 255), 0f, .16f),
                CreateMaterial(new Color32(255, 103, 31, 255), .1f, .35f, new Color(1f, .24f, .03f))
            };
        }

        static Mesh MakeGateRelief()
        {
            const int slate = 0, brass = 1, crimson = 2, ember = 3;
            var vertices = new List<Vector3>(1600);
            var indices = new[] { new List<int>(), new List<int>(), new List<int>(), new List<int>() };

            // 每面独立顶点，保留石材的折角。
            void Face(int material, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                int i = vertices.Count;
                vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
                var t = indices[material];
                t.Add(i); t.Add(i+1); t.Add(i+2);
                t.Add(i); t.Add(i+2); t.Add(i+3);
            }

            // 正反两侧共用轮廓，正面顶点按逆时针排列。
            void Block(int material, float depth, Vector2 a, Vector2 b, Vector2 c, Vector2 d)
            {
                Vector3 z = Vector3.forward * depth;
                Vector3 p = a, q = b, r = c, s = d;
                Face(material, p+z, q+z, r+z, s+z);
                Face(material, s-z, r-z, q-z, p-z);
                Face(material, p-z, q-z, q+z, p+z);
                Face(material, q-z, r-z, r+z, q+z);
                Face(material, r-z, s-z, s+z, r+z);
                Face(material, s-z, p-z, p+z, s+z);
            }

            void Jewel(int material, float x, float y, float w, float h, float depth)
            {
                Block(material, depth, new Vector2(x,y-h), new Vector2(x+w,y),
                    new Vector2(x,y+h), new Vector2(x-w,y));
            }

            Vector2 Arc(float radius, float angle) =>
                new Vector2(radius*Mathf.Cos(angle), 2.225f + radius*Mathf.Sin(angle));

            // 拱券外沿留出灰缝，拱心石下方仍能看见原有的火焰。
            for (int i = 0; i < 9; i++)
            {
                float a = (.04f + i) * Mathf.PI/9, b = (.96f + i) * Mathf.PI/9;
                float outer = i == 4 ? 2.28f : 2.13f;
                Block(slate, .34f, Arc(1.76f,a), Arc(outer,a), Arc(outer,b), Arc(1.76f,b));
                Block(brass, .36f, Arc(outer-.075f,a), Arc(outer,a), Arc(outer,b), Arc(outer-.075f,b));
            }
            Jewel(brass, 0f, 4.09f, .34f, .57f, .39f);
            Jewel(crimson, 0f, 4.09f, .25f, .43f, .41f);
            Jewel(ember, 0f, 4.09f, .14f, .29f, .43f);

            // 台基、檐口与火冠下的铜箍。轮廓截面始终嵌入原柱，内侧不封面。
            Vector3 Radial(int k)
            {
                float a = (k+.5f)*Mathf.PI/3;
                return new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
            }
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side*1.65f;
                void Band(int material, float y, float width, float top, float upperWidth)
                {
                    Vector3 lo = new Vector3(x,y,0), hi = new Vector3(x,top,0);
                    for (int j = 0; j < 6; j++)
                    {
                        Vector3 a = Radial(j), b = Radial(j+1);
                        Face(material, lo+a*width, lo+b*width, hi+b*upperWidth, hi+a*upperWidth);
                    }
                }
                Band(slate, 0f, .8f, .42f, .75f);
                Band(brass, .42f, .75f, .49f, .75f);
                Band(slate, .49f, .75f, .75f, .55f);
                Band(slate, 3.19f, .45f, 3.47f, .73f);
                Band(brass, 3.47f, .73f, 3.57f, .73f);
                Band(slate, 3.57f, .73f, 3.73f, .55f);

                Block(crimson, .56f, new Vector2(x,1.04f), new Vector2(x+.31f,1.35f),
                    new Vector2(x+.31f,2.75f), new Vector2(x,2.75f));
                Block(crimson, .56f, new Vector2(x-.31f,1.35f), new Vector2(x,1.04f),
                    new Vector2(x,2.75f), new Vector2(x-.31f,2.75f));
                Block(brass, .58f, new Vector2(x-.4f,2.69f), new Vector2(x+.4f,2.69f),
                    new Vector2(x+.4f,2.8f), new Vector2(x-.4f,2.8f));
                Jewel(brass, x, 1.98f, .2f, .47f, .575f);
                Jewel(ember, x, 1.98f, .105f, .3f, .595f);
            }
            var mesh = new Mesh { name = "Ember Gate relief", subMeshCount = indices.Length };
            mesh.SetVertices(vertices);
            for (int m = 0; m < indices.Length; m++) mesh.SetTriangles(indices[m], m, false);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>攻击范围圈。</summary>
        public static void BuildRangeRing(Transform parent, float radius)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = "RangeRing";
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0.05f, 0f);
            go.transform.localScale = new Vector3(radius * 0.2f, 0.01f, radius * 0.2f);

            var collider = go.GetComponent<Collider>();
            if (collider != null) SafeDestroy(collider);

            var renderer = go.GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                renderer.sharedMaterial = CreateMaterial(new Color(EmberOrange.r, EmberOrange.g, EmberOrange.b, 0.25f), 0f, 0.6f);
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        /// <summary>基地水晶。</summary>
        public static void BuildBaseVisual(Transform parent)
        {
            EmberForge.Bastion(parent, null);
        }

        /// <summary>幽灵预览材质：半透明。</summary>
        public static void SetGhostMode(GameObject target)
        {
            if (target == null) return;
            var renderers = target.GetComponentsInChildren<MeshRenderer>();
            foreach (var renderer in renderers)
            {
                var material = renderer.sharedMaterial;
                if (material == null) continue;

                var ghost = new Material(material);
                var color = material.HasProperty("_BaseColor")
                    ? material.GetColor("_BaseColor")
                    : material.color;
                color.a = 0.45f;
                ApplyColor(ghost, color);
                SetTransparent(ghost);
                renderer.sharedMaterial = ghost;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        public static void SetTransparent(Material material)
        {
            if (material.HasProperty("_Surface"))
            {
                // URP/Lit：_Surface = 1 表示 Transparent
                material.SetFloat("_Surface", 1f);
                material.SetFloat("_Blend", 0f);
                material.SetOverrideTag("RenderType", "Transparent");
                material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                material.SetInt("_ZWrite", 0);
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.DisableKeyword("_ALPHATEST_ON");
            }
            else
            {
                // 内置 Standard
                material.SetFloat("_Mode", 3f);
                material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                material.SetInt("_ZWrite", 0);
                material.EnableKeyword("_ALPHABLEND_ON");
                material.DisableKeyword("_ALPHATEST_ON");
            }

            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }
    }
}

