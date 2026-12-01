// Painterly 3D Gouache + Hand-Inked Contour shader for Ochrebound's URP 2D Old Quarter (Dec 2026).
// Renders true 3D meshes inside Renderer2D (LightMode = Universal2D, ZWrite On, ZTest LEqual) with:
//   - Real 3D wrapped directional lighting from SceneLighting's active Hour of the Quarter (_OchreSunDir / _OchreSunColor / _OchreShCool)
//   - Live Door / Forge / Baker's Oven warm hearth point lighting (_OchreHearth0..2 / _OchreHearthCol0..2)
//   - Hand-inked iron-gall silhouette contour darkening on grazing 3D normals (single pass, zero extra overdraw)
//   - Subtle brushed metallic brass / ceramic highlights + live glowing amber lantern glass & pulsing kiln embers
// Zero extra RenderTextures, zero URP 2D Normal RT pre-pass, WebGL 2 + SRP-Batcher safe.
Shader "Hidden/Ochrebound/Painterly3D"
{
    Properties
    {
        _MainTex ("Painterly Atlas", 2D) = "white" {}
        _Tint ("Tint", Color) = (1, 1, 1, 1)
        _InkStrength ("Hand-ink contour strength", Range(0, 1)) = 0.52
        _DuskBoost ("Lantern/Ember dusk glow boost", Range(0, 1.5)) = 0.25
        _ReliefBoost ("3D relief contrast scale", Range(0, 1.5)) = 1.0
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Cull Back
        ZWrite On
        ZTest LEqual
        Blend Off

        Pass
        {
            Name "Painterly3D"
            Tags { "LightMode" = "Universal2D" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Tint;
                half _InkStrength;
                half _DuskBoost;
                half _ReliefBoost;
            CBUFFER_END

            float _OchreWorldTime;
            float4 _OchreSunDir;
            half4 _OchreSunColor;
            half4 _OchreShCool;
            half4 _OchreHazeColor;
            float4 _OchreHearth0;
            float4 _OchreHearth1;
            float4 _OchreHearth2;
            half4 _OchreHearthCol0;
            half4 _OchreHearthCol1;
            half4 _OchreHearthCol2;

            struct Attr
            {
                float3 pos : POSITION;
                float3 nrm : NORMAL;
                float2 uv  : TEXCOORD0;
            };

            struct Vary
            {
                float4 pos : SV_POSITION;
                float2 uv  : TEXCOORD0;
                float3 worldPos : TEXCOORD1;
                float3 worldNrm : TEXCOORD2;
            };

            Vary Vert(Attr v)
            {
                Vary o;
                float3 wp = TransformObjectToWorld(v.pos);
                o.pos = TransformWorldToHClip(wp);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.worldPos = wp;
                o.worldNrm = TransformObjectToWorldNormal(v.nrm);
                return o;
            }

            half Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            half3 Hearth3D(float3 wp, half3 N, float4 h, half4 hc)
            {
                if (h.w <= 0.001 || hc.a <= 0.001) return 0;
                float3 d = float3(h.x - wp.x, h.y - wp.y, -0.85);
                float dist = length(d.xy);
                float att = saturate(1.0 - dist / max(0.2, h.z));
                att = att * att * (3.0 - 2.0 * att);
                half ndl = saturate(dot(N, normalize(d)) * 0.65 + 0.35);
                return hc.rgb * (att * h.w * hc.a * ndl * 0.72);
            }

            half4 Frag(Vary i) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                half3 albedo = tex.rgb * _Tint.rgb;
                half3 N = normalize(i.worldNrm);
                // Orthographic street camera looks toward +Z from -Z
                half3 V = half3(0.0, 0.06, -0.998);

                // Classify material zone from 4x2 atlas UVs (zero extra texture binds)
                half isBottom = step(i.uv.y, 0.50);
                half isGlass  = isBottom * step(0.50, i.uv.x) * step(i.uv.x, 0.75);
                half isEmber  = isBottom * step(0.75, i.uv.x);
                half isBrass  = (1.0 - isBottom) * step(0.75, i.uv.x);
                half isGlaze  = isBottom * step(0.25, i.uv.x) * step(i.uv.x, 0.50);

                // Active 3D solar direction driven by SceneLighting.cs (shifts live with H!)
                float2 sxy = (dot(_OchreSunDir.xy, _OchreSunDir.xy) > 0.01) ? _OchreSunDir.xy : float2(-0.55, 0.82);
                half3 sunDir = normalize(half3(sxy.x, max(0.32, sxy.y), -0.58));
                // _OchreSunColor is an additive warm tint (~0.6 peak) in SceneLighting: normalize its hue and anchor to sunlit parchment luminosity
                half3 rawSun = (dot(_OchreSunColor.rgb, _OchreSunColor.rgb) > 0.005) ? _OchreSunColor.rgb : half3(0.60, 0.47, 0.20);
                half sunPeak = max(0.25, max(rawSun.r, max(rawSun.g, rawSun.b)));
                half3 sunHue = rawSun / sunPeak;
                half3 keyLight = lerp(half3(1.10, 1.03, 0.92), sunHue * 1.18, 0.36 + 0.22 * saturate(_DuskBoost));
                half3 shCol  = (dot(_OchreShCool.rgb, _OchreShCool.rgb) > 0.005) ? _OchreShCool.rgb : half3(0.22, 0.20, 0.30);

                // Painterly wrapped gouache shading matching the sunlit Ochre limestone value range
                half ndl = dot(N, sunDir);
                half wrap = saturate(ndl * 0.58 + 0.52);
                half paintLit = lerp(wrap, smoothstep(0.14, 0.86, wrap), 0.42 * saturate(_ReliefBoost));
                half upFill = saturate(N.y * 0.5 + 0.5);
                half3 shadowFill = lerp(half3(0.54, 0.46, 0.41), saturate(shCol * 1.95 + half3(0.26, 0.22, 0.19)), 0.52);
                half3 ambient = lerp(shadowFill, half3(0.96, 0.90, 0.80), upFill * 0.42);
                half3 lit = albedo * lerp(ambient, keyLight, paintLit);

                // Subtle warm sunlight rim on sunlit grazing shoulder + soft specular strictly on Brass & Glazed Ceramic
                half ndv = saturate(abs(dot(N, V)));
                half fres = pow(1.0 - ndv, 2.5);
                half sunSide = saturate(ndl * 0.8 + 0.35);
                lit += keyLight * (fres * sunSide * (0.14 + 0.28 * isBrass + 0.18 * isGlaze));

                half3 H = normalize(sunDir + V);
                half spec = pow(saturate(dot(N, H)), lerp(12.0, 24.0, isBrass));
                lit += keyLight * (spec * (0.42 * isBrass + 0.18 * isGlaze));

                // Live Door / Forge / Baker's Oven warm hearth illumination on fire-facing 3D faces
                half3 hearth = Hearth3D(i.worldPos, N, _OchreHearth0, _OchreHearthCol0)
                             + Hearth3D(i.worldPos, N, _OchreHearth1, _OchreHearthCol1)
                             + Hearth3D(i.worldPos, N, _OchreHearth2, _OchreHearthCol2);
                lit += albedo * hearth;

                // Subtle world-space watercolor paper tooth so 3D props blend seamlessly with painted stone
                half grain = (Hash21(floor(i.worldPos.xy * 68.0)) - 0.5) * 0.04;
                lit *= (1.0 + grain);

                // Live glowing honey-amber lantern glass & molten kiln embers (pure warm candle-gold, zero green shift!)
                half flicker = 0.93 + 0.07 * sin(_OchreWorldTime * 4.3 + i.worldPos.x * 2.7) * cos(_OchreWorldTime * 2.1 - i.worldPos.y * 3.1);
                if (isGlass > 0.5)
                {
                    half warmGlow = (0.78 + 0.48 * _DuskBoost) * flicker;
                    half3 honeyAmber = lerp(half3(0.96, 0.72, 0.30), half3(1.00, 0.88, 0.54), saturate(ndv * 0.85 + 0.15)) * warmGlow;
                    lit = lerp(lit, honeyAmber, 0.88);
                }
                if (isEmber > 0.5)
                {
                    half hot = saturate((albedo.r - 0.26) * 2.0);
                    half glowAmt = (0.65 + 0.75 * _DuskBoost) * flicker;
                    lit += half3(1.00, 0.46, 0.10) * (hot * glowAmt);
                }

                // Hand-inked iron-gall silhouette contour darkening on grazing 3D edges (skip emissive core)
                half inkMask = smoothstep(0.60, 0.94, 1.0 - ndv) * _InkStrength * (1.0 - isGlass * 0.90) * (1.0 - isEmber * 0.70);
                half3 ironGall = half3(0.22, 0.16, 0.12);
                lit = lerp(lit, ironGall, inkMask * 0.74);

                // Gentle atmospheric cohesion tint with the quarter's ambient haze
                half3 haze = (dot(_OchreHazeColor.rgb, _OchreHazeColor.rgb) > 0.01) ? _OchreHazeColor.rgb : half3(0.95, 0.87, 0.76);
                lit = lerp(lit, haze, 0.04);

                return half4(saturate(lit), 1.0);
            }
            ENDHLSL
        }
    }
}
