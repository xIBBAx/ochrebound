// Night of the Basin: light-aware painterly rain, wet cobble raindrop splashes, and behind-mountains sheet lightning.
// WebGL 2-safe, zero extra RenderTextures, synced to LiveClock (_OchreWorldTime), and reads URP 2D _ShapeLightTexture0
// so falling rain streaks and cobble splashes catch warm honey-gold light inside street lanterns & hearths while staying
// hushed silver-indigo in the dark shadows. Strictly gated by _Alpha (0 by day: zero draw calls).
//   _Mode 0: Painterly slanted rain curtain (far drizzle or near street rain)
//   _Mode 1: Distant behind-mountains sheet lightning glow (cloud-modulated silver-indigo horizon flash)
//   _Mode 2: Wet cobblestone raindrop splash ticks along the street deck
Shader "Hidden/Ochrebound/NightRain"
{
    Properties
    {
        _Alpha ("Opacity", Range(0, 1)) = 0
        _Mode ("Mode (0=Rain, 1=Lightning, 2=Splashes)", Float) = 0
        _Density ("Streak density", Float) = 26
        _Speed ("Fall speed", Float) = 16
        _Slant ("Wind slant (dx per dy)", Float) = -0.18
        _Seed ("Layer seed", Float) = 1
        _WarmGain ("Lantern warm light boost", Float) = 1.6
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Name "NightRain"
            Tags { "LightMode" = "Universal2D" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/ShapeLightShared.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/CombinedShapeLightShared.hlsl"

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
            half _OchreLightning;
            float _OchreLightningX;

            struct Attr { float3 pos : POSITION; float2 uv : TEXCOORD0; };
            struct Vary
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 worldXY : TEXCOORD1;
                half2 lightingUV : TEXCOORD2;
            };

            Vary Vert(Attr v)
            {
                Vary o;
                float3 wp = TransformObjectToWorld(v.pos);
                o.pos = TransformWorldToHClip(wp);
                o.uv = v.uv;
                o.worldXY = wp.xy;
                o.lightingUV = half2(ComputeScreenPos(o.pos / o.pos.w).xy);
                return o;
            }

            float Hash12(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            half3 SampleStreetLight(half2 luv, out half warmMask)
            {
                warmMask = 0.0;
            #if USE_SHAPE_LIGHT_TYPE_0
                half3 L0 = SAMPLE_TEXTURE2D(_ShapeLightTexture0, sampler_ShapeLightTexture0, luv).rgb;
                warmMask = saturate((L0.r - 0.80 * L0.b) * 3.8);
                return L0;
            #else
                return half3(0.08, 0.12, 0.24);
            #endif
            }

            half RainLayer(float2 worldPos, float density, float speed, float slant, float seed)
            {
                // World-anchored slanted coordinates so walking smoothly cuts through falling rain
                float2 p = float2(worldPos.x - worldPos.y * slant, worldPos.y);
                float colW = 1.0 / max(density, 1.0);
                float cellX = floor(p.x / colW);
                float h1 = Hash12(float2(cellX, seed * 17.3));
                float h2 = Hash12(float2(cellX + 31.7, seed * 43.1));
                float h3 = Hash12(float2(cellX + 97.1, seed * 11.9));

                float fall = p.y + _OchreWorldTime * speed * (0.82 + 0.36 * h1) + h2 * 24.0;
                float rowH = lerp(1.85, 3.15, h3);
                float cellY = floor(fall / rowH);
                float dropSeed = Hash12(float2(cellX, cellY + seed * 59.0));

                // Keep only sparse graceful painterly drops (never white TV static)
                if (dropSeed < 0.56) return 0.0;

                float fx = frac(p.x / colW) - (0.24 + 0.52 * frac(dropSeed * 19.7));
                float fy = frac(fall / rowH);

                // Crisp tapered gouache rain needle: thin horizontally, soft comet fade toward tail
                float streakLen = lerp(0.24, 0.46, frac(dropSeed * 7.3));
                float yStart = 0.12 + 0.36 * frac(dropSeed * 13.1);
                float tAlong = saturate((fy - yStart) / max(streakLen, 0.01));
                float inY = step(yStart, fy) * step(fy, yStart + streakLen);
                // Brightest near leading tip (bottom of needle = tAlong near 0), tapering smoothly up
                float taper = pow(1.0 - tAlong, 1.55) * smoothstep(0.0, 0.14, tAlong);
                float width = lerp(0.055, 0.025, tAlong);
                float inX = smoothstep(width, 0.0, abs(fx));

                return (half)(inX * inY * taper * lerp(0.55, 1.0, frac(dropSeed * 29.3)));
            }

            half4 Frag(Vary i) : SV_Target
            {
                if (_Alpha <= 0.001 || _OchreNight <= 0.001) discard;

                // ---- Mode 1: Distant behind-mountains sheet lightning flash ----
                if (_Mode > 0.5 && _Mode < 1.5)
                {
                    if (_OchreLightning <= 0.002) discard;
                    float dx = (i.worldXY.x - _OchreLightningX) * 0.075;
                    float dy = (i.uv.y - 0.62) * 2.1;
                    float radial = exp(-(dx * dx * 0.75 + dy * dy * 1.45));
                    // Modulate by slow storm-cloud noise so the flash feels hidden INSIDE thunderheads
                    float2 nuv = i.worldXY * float2(0.035, 0.06) + float2(_OchreWorldTime * 0.008, 0.17);
                    half n1 = SAMPLE_TEXTURE2D(_OchreCloudTex, sampler_OchreCloudTex, nuv).r;
                    half n2 = SAMPLE_TEXTURE2D(_OchreCloudTex, sampler_OchreCloudTex, nuv * 2.3 + 0.41).r;
                    half cloudBreak = smoothstep(0.22, 0.84, n1 * 0.62 + n2 * 0.38);
                    float edge = smoothstep(0.0, 0.15, i.uv.x) * smoothstep(1.0, 0.85, i.uv.x)
                               * smoothstep(0.0, 0.22, i.uv.y) * smoothstep(1.0, 0.85, i.uv.y);
                    half a = saturate(radial * (0.45 + 0.55 * cloudBreak) * edge * _OchreLightning * _Alpha * _OchreNight);
                    if (a < 0.002) discard;
                    half3 col = lerp(half3(0.32, 0.48, 0.84), half3(0.76, 0.86, 1.00), cloudBreak * radial);
                    return half4(col, a);
                }

                // ---- Mode 2: Delicate wet cobblestone raindrop splash ticks along street deck ----
                if (_Mode >= 1.5)
                {
                    float cellW = 0.38;
                    float cx = floor(i.worldXY.x / cellW);
                    float h = Hash12(float2(cx, _Seed * 23.7));
                    float cyc = lerp(0.55, 1.35, h);
                    float phase = frac(_OchreWorldTime / cyc + h * 11.3);
                    float bucket = floor(_OchreWorldTime / cyc + h * 11.3);
                    float active = Hash12(float2(cx, bucket + _Seed * 7.1));
                    if (active < 0.52 || phase > 0.34) discard;

                    float pNorm = phase / 0.34;
                    float lx = (frac(i.worldXY.x / cellW) - (0.2 + 0.6 * frac(active * 17.1))) * cellW;
                    float yOff = 0.22 + 0.56 * frac(active * 31.7);
                    float ly = (i.uv.y - yOff) * 0.48;

                    // Expanding tiny splash crown + two micro droplets hopping up
                    float rad = lerp(0.006, 0.055, pNorm);
                    float ringDist = abs(length(float2(lx, ly * 2.6)) - rad);
                    half ring = smoothstep(0.012, 0.002, ringDist) * (1.0 - pNorm);
                    float hopY = 0.045 * sin(pNorm * 3.14159);
                    float hop = exp(-dot(float2(abs(lx) - rad * 0.48, ly - hopY), float2(abs(lx) - rad * 0.48, ly - hopY)) * 2200.0);
                    half splash = saturate(ring * 0.78 + hop * (1.0 - pNorm) * 0.9);
                    float envX = smoothstep(0.0, 0.08, i.uv.x) * smoothstep(1.0, 0.92, i.uv.x);
                    float envY = smoothstep(0.0, 0.18, i.uv.y) * smoothstep(1.0, 0.82, i.uv.y);

                    half warmMask;
                    SampleStreetLight(i.lightingUV, warmMask);
                    half3 coolCol = half3(0.46, 0.60, 0.88) * (1.0 + 0.75 * _OchreLightning);
                    half3 warmCol = half3(1.00, 0.76, 0.42);
                    half3 col = lerp(coolCol, warmCol, warmMask);
                    half a = saturate(splash * envX * envY * _Alpha * _OchreNight * (0.58 + 0.72 * warmMask + 0.45 * _OchreLightning));
                    if (a < 0.003) discard;
                    return half4(col, a);
                }

                // ---- Mode 0: Painterly slanted rain curtain (two staggered sub-layers for organic depth) ----
                half r1 = RainLayer(i.worldXY, _Density, _Speed, _Slant, _Seed);
                half r2 = RainLayer(i.worldXY + float2(3.7, 1.9), _Density * 0.72, _Speed * 0.78, _Slant * 0.92, _Seed + 19.3) * 0.65;
                half streak = saturate(r1 + r2);
                if (streak < 0.005) discard;

                float edge = smoothstep(0.0, 0.06, i.uv.x) * smoothstep(1.0, 0.94, i.uv.x)
                           * smoothstep(0.0, 0.10, i.uv.y) * smoothstep(1.0, 0.90, i.uv.y);

                half warmMask;
                SampleStreetLight(i.lightingUV, warmMask);
                half3 coolRain = half3(0.52, 0.66, 0.92) * (1.0 + 0.85 * _OchreLightning);
                half3 warmRain = half3(1.00, 0.78, 0.46);
                half3 col = lerp(coolRain, warmRain, warmMask);

                // Quiet silver whisper in dark shadows; catches luminous honey-gold gleam inside lantern & hearth cones!
                half vis = 0.46 + _WarmGain * warmMask + 0.62 * _OchreLightning;
                half a = saturate(streak * edge * _Alpha * _OchreNight * vis);
                if (a < 0.003) discard;
                return half4(col, a);
            }
            ENDHLSL
        }
    }
}
