// Grounded micro-atmosphere for Ochrebound's Old Quarter (Dec 2026; WebGL 2-safe, zero extra RTs):
//   Pass 0 (Puddle): shallow wet flagstone puddle near the well mirroring the active Hour of the Quarter sky tint
//                    and rippling on LiveClock when Ishia or Kai step across it.
//   Pass 1 (Mist):   one distant drifting Kharuvethal valley / aqueduct mist veil behind Old Kiln Square, synced to
//                    LiveClock.Time (freezes cleanly on Pause, static painted band on Eco / Reduced Motion).
Shader "Hidden/Ochrebound/MicroFX"
{
    Properties
    {
        _Tint ("Tint", Color) = (0.95, 0.87, 0.76, 1)
        _Alpha ("Alpha", Range(0, 1)) = 0.5
        _Motion ("Motion scale (0 = static fallback)", Range(0, 2)) = 1
        _Mode ("Mode (0 = Puddle, 1 = ValleyMist)", Float) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Cull Off ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Name "MicroFX"
            Tags { "LightMode" = "Universal2D" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half _Alpha;
                half _Motion;
                half _Mode;
            CBUFFER_END
            float _OchreWorldTime;
            half4 _OchreHazeColor;
            half4 _OchreSunColor;
            half4 _OchreShCool;
            float4 _OchrePuddleRipple0;
            float4 _OchrePuddleRipple1;

            struct Attr { float3 pos : POSITION; float2 uv : TEXCOORD0; };
            struct Vary { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float2 worldXY : TEXCOORD1; };

            Vary Vert(Attr v)
            {
                Vary o;
                float3 wp = TransformObjectToWorld(v.pos);
                o.pos = TransformWorldToHClip(wp);
                o.uv = v.uv;
                o.worldXY = wp.xy;
                return o;
            }

            float Hash(float2 p) { p = frac(p * float2(127.1, 311.7)); p += dot(p, p + 34.5); return frac(p.x * p.y); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
            }

            float RippleRing(float2 uv, float4 r)
            {
                if (r.z < 0.0 || r.z > 1.85 || r.w <= 0.001) return 0.0;
                float2 d = (uv - r.xy) * float2(1.0, 2.35);
                float dist = length(d);
                float rad = 0.04 + r.z * 0.34;
                float ring = sin((dist - rad) * 58.0) * exp(-abs(dist - rad) * 16.0);
                float env = sin(saturate(r.z / 1.85) * 3.14159) * exp(-r.z * 1.15);
                return ring * env * r.w;
            }

            half4 Frag(Vary i) : SV_Target
            {
                if (_Mode > 0.5)
                {
                    float t = _OchreWorldTime * _Motion;
                    float2 uv = i.uv;
                    float n1 = Noise(float2(uv.x * 4.2 - t * 0.032, uv.y * 2.4 + sin(t * 0.08) * 0.12));
                    float n2 = Noise(float2(uv.x * 8.6 - t * 0.055 + 3.7, uv.y * 4.0 - t * 0.012));
                    float wisp = smoothstep(0.24, 0.84, n1 * 0.65 + n2 * 0.35);
                    float edgeX = smoothstep(0.0, 0.18, uv.x) * smoothstep(1.0, 0.82, uv.x);
                    float edgeY = smoothstep(0.0, 0.30, uv.y) * smoothstep(1.0, 0.36, uv.y);
                    half3 col = lerp(_Tint.rgb, _OchreHazeColor.rgb, 0.72);
                    half a = saturate(wisp * edgeX * edgeY * _Alpha); if (a <= 0.0) discard;
                    return half4(col, a);
                }

                float2 p = i.uv * 2.0 - 1.0;
                float edgeWarp = (Noise(i.uv * float2(6.5, 4.0) + 1.3) - 0.5) * 0.26 + (Noise(i.uv * float2(13.0, 7.0)) - 0.5) * 0.11;
                float rad = length(p * float2(1.0, 1.16)) + edgeWarp;
                float wetOuter = smoothstep(1.04, 0.66, rad);
                float water = smoothstep(0.82, 0.46, rad);
                if (wetOuter <= 0.002) discard;

                float t = _OchreWorldTime;
                float breeze = Noise(i.uv * float2(13.0, 5.5) + float2(t * 0.42 * _Motion, t * 0.10 * _Motion)) - 0.5;
                float rip = RippleRing(i.uv, _OchrePuddleRipple0) + RippleRing(i.uv, _OchrePuddleRipple1);

                // Darkened damp limestone soak halo contrasting cleanly against sunlit ochre flagstones
                half3 dampStone = lerp(half3(0.32, 0.25, 0.19), _OchreShCool.rgb * 0.62, 0.45);
                // Zenith-sky specular mirror tinted by active Hour of the Quarter (cool azure in Afternoon/Morning, rose-gold in Dusk, pearl-slate in Overcast)
                half3 skyBase = lerp(_OchreShCool.rgb * 1.18 + half3(0.10, 0.16, 0.24), _OchreHazeColor.rgb * 0.96 + _OchreSunColor.rgb * 0.22, 0.46);
                half fresnel = lerp(0.84, 1.08, saturate(1.0 - i.uv.y * 0.65));
                half3 sheen = saturate(skyBase * fresnel * (0.94 + 0.14 * breeze + 0.34 * rip));
                half crest = saturate(abs(rip) * 1.95) * water;
                sheen = lerp(sheen, min(half3(0.99, 0.96, 0.90), skyBase + 0.32), crest * 0.72);

                half3 col = lerp(dampStone, sheen, water);
                half a = saturate(wetOuter * 0.44 + water * 0.42 + crest * 0.24) * _Alpha;
                return half4(col, a);
            }
            ENDHLSL
        }
    }
}
