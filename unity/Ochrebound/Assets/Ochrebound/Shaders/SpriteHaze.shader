// Aerial perspective for the painted depth layers (Meadow Light, owner's reference: a white citadel whose shadows are
// periwinkle and whose base dissolves into icy-white haze under a cobalt sky). Per layer: saturation and brightness,
// a lift toward the sky-haze colour by distance, a cool tint for the shaded side (shadows stay blue, never grey), and
// mist that pools at the layer's base in world height. Unlit: the sun is already painted into the art.
Shader "Ochrebound/SpriteHaze"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _HazeColor ("Haze colour", Color) = (0.88, 0.93, 0.99, 1)
        _Haze ("Haze (distance)", Range(0, 1)) = 0.3
        _ShadeColor ("Shadow tint (periwinkle)", Color) = (0.48, 0.61, 0.91, 1)
        _Shade ("Shadow tint amount", Range(0, 1)) = 0.35
        _Saturation ("Saturation", Range(0, 1.5)) = 1
        _Brightness ("Brightness", Range(0, 2)) = 1
        _MistColor ("Mist colour", Color) = (0.93, 0.96, 1, 1)
        _MistTop ("Mist top (world y)", Float) = 2
        _MistBottom ("Mist bottom (world y)", Float) = -2
        _Mist ("Mist", Range(0, 1)) = 0
        _InkSoften ("Soften ink lines (loose far edges)", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" "CanUseSpriteAtlas" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Cull Off ZWrite Off

        Pass
        {
            Tags { "LightMode" = "Universal2D" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                half4 _HazeColor, _ShadeColor, _MistColor;
                half _Haze, _Shade, _Saturation, _Brightness, _Mist, _InkSoften;
                float _MistTop, _MistBottom;
            CBUFFER_END

            struct Attributes { float3 positionOS : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; float worldY : TEXCOORD1; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 w = TransformObjectToWorld(v.positionOS);
                o.positionCS = TransformWorldToHClip(w);
                o.color = v.color; o.uv = v.uv; o.worldY = w.y;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half4 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv) * i.color;
                half lum = dot(t.rgb, half3(0.299, 0.587, 0.114));
                half3 c = lerp(lum.xxx, t.rgb, _Saturation) * _Brightness;
                // the farther the plane, the less it is drawn: ink lines melt into the cool shade (edges stay loose)
                c = lerp(c, _ShadeColor.rgb * 0.8, smoothstep(0.32, 0.05, lum) * _InkSoften);
                // shaded side: the darker the paint, the more it takes the cool sky colour (blue shadows, never grey)
                half dark = saturate(1.0 - lum * 1.25);
                c = lerp(c, c * 0.55 + _ShadeColor.rgb * 0.55, dark * _Shade);
                c = lerp(c, _HazeColor.rgb, _Haze);
                half m = _Mist * saturate((_MistTop - i.worldY) / max(0.001, _MistTop - _MistBottom));
                c = lerp(c, _MistColor.rgb, m * m * (3.0 - 2.0 * m));
                return half4(c, t.a);
            }
            ENDHLSL
        }
    }
}
