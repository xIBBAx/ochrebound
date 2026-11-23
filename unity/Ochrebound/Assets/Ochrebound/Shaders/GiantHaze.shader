// The colossus in the valley (owner's Painterly 2D Environment Revamp, "giant vertical atmospheric haze + backlit
// rim"): a part of a 2D skeletal figure, veiled in the golden air more the lower it reaches (thicker mist at the
// valley floor, world height), its whole body pushed toward the haze colour by distance, and a warm rim carved on the
// silhouette edges that face the sun, only on the upper body where it rises clear of the mist. The sun direction and
// the haze and rim colours are the scene's (SceneLighting globals), so it sits under the same light as everything.
// Unlit, one texture, WebGL-safe.
Shader "Ochrebound/GiantHaze"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Haze ("Haze (distance)", Range(0, 1)) = 0.45
        _MistTop ("Mist top (share of its height)", Range(0, 1)) = 0.45
        _Mist ("Mist at the feet", Range(0, 1)) = 0.85
        _Rim ("Rim strength", Range(0, 2)) = 0.9
        _RimWidth ("Rim width (texels)", Float) = 5
        _RimFrom ("Rim from (share of its height)", Range(0, 1)) = 0.55
        [PerRendererData] _BaseY ("Feet (world y)", Float) = 0
        [PerRendererData] _Height ("Height (world m)", Float) = 10
        _PPU ("Pixels per unit of the parts", Float) = 160
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Cull Off ZWrite Off
        Pass
        {
            Tags { "LightMode" = "Universal2D" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex); float4 _MainTex_TexelSize;
            float4 _OchreSunDir; half4 _OchreHazeColor, _OchreRimColor;
            CBUFFER_START(UnityPerMaterial)
                half _Haze, _Mist, _Rim; float _MistTop, _RimWidth, _RimFrom, _PPU;
            CBUFFER_END
            float _BaseY, _Height;
            struct A { float3 p : POSITION; half4 c : COLOR; float2 uv : TEXCOORD0; };
            struct V { float4 p : SV_POSITION; half4 c : COLOR; float2 uv : TEXCOORD0; float wy : TEXCOORD1; float2 du : TEXCOORD2; };
            V vert(A v)
            {
                V o;
                float3 w = TransformObjectToWorld(v.p);
                o.p = TransformWorldToHClip(w); o.c = v.c; o.uv = v.uv; o.wy = w.y;
                // toward the sun in world space, carried into the sprite's own texels (follows flips and bone turns)
                float3 sunW = normalize(float3(_OchreSunDir.x, _OchreSunDir.y, 0) + float3(1e-4, 0, 0));
                float3 sunO = mul((float3x3)UNITY_MATRIX_I_M, sunW);
                float2 d = normalize(sunO.xy + 1e-5);
                o.du = d * _RimWidth * _MainTex_TexelSize.xy;
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                half4 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                half3 c = t.rgb;
                half aSun = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv + i.du).a;
                float h = (i.wy - _BaseY) / max(0.01, _Height);       // 0 at the feet, 1 at the crown
                half rim = saturate(t.a - aSun) * smoothstep(_RimFrom - 0.08, _RimFrom + 0.08, h);
                c = lerp(c, _OchreHazeColor.rgb, _Haze);
                c += _OchreRimColor.rgb * rim * _Rim;
                half m = _Mist * saturate((_MistTop - h) / max(0.001, _MistTop));
                c = lerp(c, _OchreHazeColor.rgb, m * m * (3.0 - 2.0 * m));
                half a = t.a * i.c.a * (1.0 - 0.55 * m);
                return half4(c * i.c.rgb, a);
            }
            ENDHLSL
        }
    }
}
