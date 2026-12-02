// Painterly 2.5D mountain clouds, orographic ridge mist, and alpine crepuscular sunbeams (2 Dec 2026).
// WebGL 2-safe, zero extra RenderTextures, synced to LiveClock (_OchreWorldTime) so Pause and Viewfinder Freeze
// hold every cloud and sunbeam in place, and graded live by SceneLighting's Hour of the Quarter globals.
//   _Mode < 0.5: Painterly cloud / ridge mist sprite with subtle organic billow curl + dynamic sunward rim & valley haze.
//   _Mode > 0.5: Soft volumetric alpine crepuscular sunbeam slanting across the mountain ridges, modulated by _OchreCloudTex.
Shader "Hidden/Ochrebound/MountainAtmo"
{
    Properties
    {
        _MainTex ("Cloud / Mist RGBA", 2D) = "white" {}
        _Tint ("Base tint", Color) = (1, 0.97, 0.92, 1)
        _Alpha ("Opacity", Range(0, 1)) = 0.55
        _Motion ("Organic curl scale (0 = static)", Range(0, 2)) = 1
        _Mode ("Mode (0 = Cloud/Mist, 1 = AlpineSunbeam, 2 = DistantRain)", Float) = 0
        _WarpAmp ("Internal billow warp", Range(0, 0.05)) = 0.012
        _Seed ("Phase seed", Float) = 0
        _SunRim ("Sunward highlight response", Range(0, 1)) = 0.55
        _BaseHaze ("Lower-edge valley haze blend", Range(0, 1)) = 0.35
        _BeamAngle ("Sunbeam slant (rad)", Float) = 0.52
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Name "MountainAtmo"
            Tags { "LightMode" = "Universal2D" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_OchreCloudTex); SAMPLER(sampler_OchreCloudTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half _Alpha;
                half _Motion;
                half _Mode;
                half _WarpAmp;
                float _Seed;
                half _SunRim;
                half _BaseHaze;
                float _BeamAngle;
            CBUFFER_END

            float _OchreWorldTime;
            float4 _OchreSunDir;
            half4 _OchreSunColor;
            half4 _OchreHazeColor;
            half _OchreHazeShift;
            half4 _OchreShCool;
            float4 _OchreCloud;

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

            float Hash(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.5);
                return frac(p.x * p.y);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(
                    lerp(Hash(i), Hash(i + float2(1, 0)), f.x),
                    lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x),
                    f.y
                );
            }

            half4 Frag(Vary i) : SV_Target
            {
                float t = _OchreWorldTime * _Motion;

                // ---- Mode 2: Delicate distant silver rain curtain under a far mountain cloud (Silver Overcast only) ----
                if (_Mode > 1.5)
                {
                    float2 uv = i.uv;
                    // Gently wind-slanted rain virga streaks falling down from cloud base into the distant valley
                    // (the quad is 4.8 m tall: 3.6 / 3.3 per uv keep the streaks' metre scale and slant of the 3.2 m one)
                    float2 rv = float2(uv.x * 16.0 - uv.y * 3.3 + _Seed, uv.y * 3.6 + t * 0.55);
                    float s1 = Noise(rv * float2(1.0, 0.85));
                    float s2 = Noise(rv * float2(2.3, 1.4) + float2(4.1, t * 0.42));
                    // A distant rain shaft is a column of falling water under a dark cloud base: against the bright
                    // overcast distance it reads as a cooler, slightly darker veil, densest just under the cloud and
                    // thinning to nothing before the valley floor, with long slanted streaks through it. (The first
                    // version faded towards the cloud and was the haze's own colour: on the live parapet it could not
                    // be told from the haze at all, 2 Dec 2026.)
                    float streak = smoothstep(0.28, 0.86, s1 * 0.58 + s2 * 0.42);
                    float envX = smoothstep(0.0, 0.28, uv.x) * smoothstep(1.0, 0.72, uv.x);
                    float envY = smoothstep(0.0, 0.45, uv.y) * smoothstep(1.0, 0.85, uv.y);
                    half a = saturate(envX * envY * (0.30 + 0.70 * streak) * _Alpha);
                    if (a < 0.002) discard;
                    half3 rainCol = lerp(_OchreHazeColor.rgb * 0.80, half3(0.40, 0.46, 0.55), 0.55) * _Tint.rgb;
                    return half4(rainCol, a);
                }

                // ---- Mode 1: Soft alpine crepuscular sunbeams slanting across the mountains & distant valley ----
                if (_Mode > 0.5)
                {
                    float2 uv = i.uv;
                    // Slant coordinates along the active solar angle while keeping beam soft inside the quad
                    float c = cos(_BeamAngle), s = sin(_BeamAngle);
                    float2 centered = uv - 0.5;
                    float along = centered.x * s - centered.y * c + 0.5;
                    float across = centered.x * c + centered.y * s + 0.5;

                    // Broad multi-ray striations modulated gently by drifting cloud canopy
                    float ray1 = 0.5 + 0.5 * sin(across * 16.5 + _Seed * 3.1 + sin(t * 0.14 + _Seed) * 0.45);
                    float ray2 = 0.5 + 0.5 * sin(across * 29.0 - _Seed * 1.9 + t * 0.08);
                    float rays = pow(saturate(ray1 * 0.65 + ray2 * 0.35), 1.65);

                    // Cloud-gap modulation from global drifting cloud noise so rays breathe naturally
                    float2 cp = i.worldXY * 0.045 + _OchreCloud.yz * (t * 0.45) + float2(_Seed * 0.17, 0.0);
                    half cloudGap = 0.62 + 0.38 * smoothstep(0.28, 0.78, SAMPLE_TEXTURE2D(_OchreCloudTex, sampler_OchreCloudTex, cp).r);

                    // Generous elliptical + directional fade so quad edges are 100% invisible
                    float envX = smoothstep(0.0, 0.28, uv.x) * smoothstep(1.0, 0.72, uv.x);
                    float envY = smoothstep(0.0, 0.34, uv.y) * smoothstep(1.0, 0.18, uv.y);
                    float headGlow = lerp(0.55, 1.0, smoothstep(0.15, 0.85, uv.y));

                    half a = saturate(rays * cloudGap * envX * envY * headGlow * _Alpha);
                    if (a < 0.002) discard;

                    // Sunlit atmospheric scatter tint following the active Hour of the Quarter (Linear color space)
                    half3 sunWarm = saturate(_OchreSunColor.rgb * 1.45 + half3(0.18, 0.14, 0.08));
                    half3 col = lerp(_OchreHazeColor.rgb, sunWarm, 0.55) * _Tint.rgb;
                    return half4(saturate(col), a);
                }

                // ---- Mode 0: Hand-painted gouache mountain clouds & orographic ridge mist ----
                float2 uv = i.uv;
                // Gentle organic curl/billow warp inside the sprite interior (damped to 0 at edges so borders never clip)
                float edgeMask = smoothstep(0.0, 0.14, uv.x) * smoothstep(1.0, 0.86, uv.x)
                               * smoothstep(0.0, 0.16, uv.y) * smoothstep(1.0, 0.84, uv.y);
                float2 wp = float2(uv.x * 3.4 - t * 0.032 + _Seed, uv.y * 2.2 + t * 0.014);
                float wx = (Noise(wp) - 0.5) * 2.0;
                float wy = (Noise(wp + float2(5.2, 1.3)) - 0.5) * 2.0;
                float2 suv = saturate(uv + float2(wx, wy * 0.65) * (_WarpAmp * edgeMask));

                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, suv);
                // Subtle slow breathing dissipation in the thinnest outer wisps
                float wispBreath = 0.88 + 0.12 * Noise(float2(uv.x * 4.5 - t * 0.045 + _Seed * 2.1, uv.y * 2.8));
                half a = tex.a * _Alpha * lerp(wispBreath, 1.0, smoothstep(0.35, 0.85, tex.a));
                if (a < 0.003) discard;

                // Preserve authored gouache beauty in Golden Afternoon (_OchreHazeShift == 0), and shift
                // naturally across Early Morning, Amber Dusk, and Silver Overcast (Linear space)!
                half3 col = tex.rgb * _Tint.rgb;
                half luma = dot(col, half3(0.2126, 0.7152, 0.0722));
                half sunTop = smoothstep(0.30, 0.90, uv.y) * smoothstep(0.42, 0.88, luma);

                // Warm sunlit rim on upper crests + cool shadow undertone on lower bellies
                half3 sunTarget = saturate(_OchreSunColor.rgb * 1.42 + half3(0.16, 0.13, 0.07));
                half3 coolTarget = saturate(_OchreShCool.rgb * 1.25 + half3(0.22, 0.27, 0.36));
                half3 graded = lerp(lerp(coolTarget, _OchreHazeColor.rgb, 0.50), sunTarget, sunTop * 0.72 + 0.16);

                // Blend gently toward graded palette proportionally to _OchreHazeShift
                half hourMix = saturate(_OchreHazeShift * 0.65);
                col = lerp(col, col * 0.38 + graded * 0.62, hourMix);
                // Subtle sunlit crest luminance lift even in Afternoon so mountain clouds read crisp and luminous
                col = saturate(col + sunTarget * (sunTop * _SunRim * 0.05));
                // Melt lower base gently into distant valley haze color so mist hugs mountain saddles organically
                half baseMask = smoothstep(0.55, 0.0, uv.y) * _BaseHaze;
                col = lerp(col, lerp(_OchreHazeColor.rgb, half3(0.86, 0.80, 0.72), 0.30), baseMask * 0.42);

                return half4(col, saturate(a));
            }
            ENDHLSL
        }
    }
}
