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
        public static void BuildEnemyVisual(Transform parent, EnemyConfig config)
        {
            EmberForge.Knight(parent, config != null ? config.VisualScale : Vector3.one, config != null ? config.EnemyId : "grunt");
        }

        /// <summary>塔：底座 + 塔身 + 炮口，按塔种区分颜色与体量。</summary>
        public static void BuildTowerVisual(Transform parent, TowerConfig config)
        {
            EmberForge.Bastion(parent, config);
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

        private static void SetTransparent(Material material)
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

