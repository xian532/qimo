Shader "EmberWatch/Afterglow"
{
    Properties
    {
        _Flare ("Hero impact", 2D) = "black" {}
        _Kindle ("Burn cycle", 2D) = "black" {}
    }
    SubShader
    {
        Tags { "Queue"="Transparent+10" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Sparks"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Off
            ZWrite Off
            Blend SrcAlpha One
            ColorMask RGB
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_Flare); SAMPLER(sampler_Flare);

            TEXTURE2D(_Kindle); SAMPLER(sampler_Kindle);

            struct Shape
            {
                float4 vertex : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Pixel
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            Pixel Vert(Shape src)
            {
                Pixel dest;
                dest.positionCS = TransformObjectToHClip(src.vertex.xyz);
                dest.uv = src.uv;
                dest.color = src.color;
                return dest;
            }

            half4 Frag(Pixel pixel) : SV_Target
            {
                if (pixel.uv.x > 3.5)
                {
                    half4 flame = SAMPLE_TEXTURE2D_LOD(_Kindle,sampler_Kindle,pixel.uv-float2(4,0),0);
                    return flame * pixel.color;
                }
                if (pixel.uv.x > 1.5)
                {
                    half4 star = SAMPLE_TEXTURE2D_LOD(_Flare,sampler_Flare,pixel.uv-float2(2,0),0);
                    return half4(pixel.color.rgb, pixel.color.a * star.a * star.r);
                }
                // A softened radial profile, with a bright core. Untextured triangles use UV = (0,0).
                half f = saturate(1.0h - dot(pixel.uv,pixel.uv));
                half4 c = pixel.color;
                c.a *= f*f*f;
                return c;
            }
            ENDHLSL
        }
    }
}
