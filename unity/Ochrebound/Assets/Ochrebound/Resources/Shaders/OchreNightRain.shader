// Night of the Basin: luminous periwinkle-indigo nocturnal valley mist ribbons drifting across the aqueduct foot
// and distant basin hollows (matching the luminous moonlit chiaroscuro of Midnight Over the Valley & Midnight Watch
// Over the Aqueduct). WebGL 2-safe, zero extra RenderTextures, synced to LiveClock (_OchreWorldTime), zero rain
// noise, zero flashes, strictly gated by _Alpha (0 by day: zero draw calls).
//   _Mode 0: Far valley mist blanket pooling through the lower aqueduct arches & kissing the Giants' hems (Plane L2)
//   _Mode 1: Distant mid-valley luminous haze rising behind the lower-quarter roofs (Plane L3)
Shader "Hidden/Ochrebound/NightRain"
{
    Properties
    {
        _Alpha ("Opacity", Range(0, 1)) = 0
        _Mode ("Mode (0=AqueductMist, 1=ValleyMist)", Float) = 0
        _Density ("Cloud scale", Float) = 0.045
        _Speed ("Drift speed", Float) = 0.012
        _Slant ("Vertical softness", Float) = 0.35
        _Seed ("Layer seed", Float) = 1
        _WarmGain ("Lantern warm tint bleed", Float) = 0.25
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Name "NightValleyMist"
            Tags { "LightMode" = "Universal2D" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

            TEXTURE2D(_OchreCloudTex); SAMPLER(sampler_OchreCloudTex);

            CBUFFER_START(UnityPerMaterial)
                half _Alpha;
                half _Mode;
                float _Density;
                float _Speed;
                float _Slant;
                float _Seed;
                half _WarmGain;
            CBUFFER_END

            float _OchreWorldTime;
            half _OchreNight;

            struct Attr { float3 pos : POSITION; float2 uv : TEXCOORD0; };
            struct Vary
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 worldXY : TEXCOORD1;
            };

            Vary Vert(Attr v)
            {
                Vary o;
                float3 wp = TransformObjectToWorld(v.pos);
                o.pos = TransformWorldToHClip(wp);
                o.uv = v.uv;
                o.worldXY = wp.xy;
                return o;
            }

            half4 Frag(Vary i) : SV_Target
            {
                if (_Alpha <= 0.001 || _OchreNight <= 0.001) discard;

                // Soft feathered edges horizontally and vertically so the mist quad has zero visible borders
                float envX = smoothstep(0.0, 0.08, i.uv.x) * smoothstep(1.0, 0.92, i.uv.x);
                // Dense near the valley floor / lower arch bases, dissolving organically upward into the clear starlit sky
                float envY = smoothstep(0.0, 0.22, i.uv.y) * smoothstep(1.0, 0.28, i.uv.y);
                float env = envX * envY;
                if (env <= 0.002) discard;

                // Two counter-drifting fBm-like cloud octaves from _OchreCloudTex for painterly drifting mist ribbons
                float t = _OchreWorldTime * _Speed;
                float2 uv1 = i.worldXY * float2(_Density, _Density * 2.15) + float2(t, _Seed * 0.17);
                float2 uv2 = i.worldXY * float2(_Density * 2.1, _Density * 4.4) + float2(-t * 0.65 + 0.31, _Seed * 0.43 + t * 0.12);
                half n1 = SAMPLE_TEXTURE2D(_OchreCloudTex, sampler_OchreCloudTex, uv1).r;
                half n2 = SAMPLE_TEXTURE2D(_OchreCloudTex, sampler_OchreCloudTex, uv2).r;
                half wisp = smoothstep(0.18, 0.88, n1 * 0.64 + n2 * 0.36);

                // Luminous periwinkle-indigo moonlit valley mist (linear equivalents of sRGB (0.27, 0.36, 0.56) -> (0.40, 0.49, 0.70))
                half3 mistBase = half3(0.062, 0.105, 0.275);
                half3 mistCrest = half3(0.140, 0.205, 0.445);
                half3 col = lerp(mistBase, mistCrest, wisp * smoothstep(0.10, 0.75, i.uv.y));

                // Mode 1 (Plane L3 behind lower street roofs) is slightly deeper royal-indigo so street rooflines pop cleanly
                if (_Mode > 0.5)
                {
                    col = lerp(half3(0.038, 0.072, 0.215), half3(0.105, 0.165, 0.385), wisp);
                }

                half a = saturate(env * (0.42 + 0.58 * wisp) * _Alpha * _OchreNight);
                if (a < 0.003) discard;
                return half4(col, a);
            }
            ENDHLSL
        }
    }
}
