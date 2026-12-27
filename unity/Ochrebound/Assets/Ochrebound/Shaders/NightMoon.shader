// Night of the Basin: tonight's moon (5 Dec 2026, round 2). The face is the Moon's real near side (NASA's LRO colour map,
// tools/art/night_moon.py, in the middle half of the square); NightOfTheBasin gives it the real age of the Moon for the
// player's date (_Phase: 0 new, 0.25 first quarter, 0.5 full, 0.75 last quarter). Lit as the Moon is lit (Lommel-Seeliger:
// a full moon is a flat bright disk, not a shaded ball), the terminator soft with the Moon's own relief and tilted so the
// lit limb points down toward where the sun went; the dark part keeps a faint grey-blue earthshine (strongest at a thin
// crescent, as it is in the sky); a halo in the air round it, as bright as the moon is full. Light that adds, faded by the
// SpriteRenderer's colour (Unity 6 passes it as unity_SpriteColor). The stars behind the disk are hidden by NightGlow.
Shader "Ochrebound/NightMoon"
{
    Properties
    {
        [PerRendererData] _MainTex ("Moon face (disk in the middle half)", 2D) = "black" {}
        _Phase ("Age of the moon (0 new .. 0.5 full .. 1)", Range(0, 1)) = 0.2
        _Tilt ("Terminator tilt (radians)", Float) = -0.45
        _Earth ("Earthshine", Range(0, 0.3)) = 0.09
        _Bright ("Brightness", Range(0, 3)) = 1.15
        _Halo ("Halo", Range(0, 2)) = 1
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Blend One One
        Cull Off ZWrite Off
        Pass
        {
            Tags { "LightMode" = "Universal2D" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"
            #include "Assets/Ochrebound/Shaders/OchreOrbit.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial) half _Phase, _Tilt, _Earth, _Bright, _Halo; CBUFFER_END
            struct A { float3 positionOS : POSITION; half4 c : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 p : SV_POSITION; half4 c : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            V vert(A v)
            {
                V o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                SetUpSpriteInstanceProperties();
                v.positionOS = UnityFlipSprite(v.positionOS, unity_SpriteProps.xy);
                o.p = TransformObjectToHClip(v.positionOS);
                if (_OchreOrbit.w > 0.5)
                {   // the turned menu: the sky's plane is seen aslant there, and the moon would be an egg on it. It turns to the eye and
                    // keeps the size it has over the street (from the street's own eye that is where it is and how it looks anyway)
                    float3 at = TransformObjectToWorld(float3(0.0, 0.0, 0.0)), off = TransformObjectToWorld(v.positionOS) - at; float3x3 look = (float3x3)UNITY_MATRIX_V;
                    float grow = -mul(UNITY_MATRIX_V, float4(at, 1.0)).z / max(_OchreOrbit.z + at.z, 0.05);
                    o.p = TransformWorldToHClip(at + (look[0] * off.x + look[1] * off.y) * max(grow, 0.0));
                }
                o.c = v.c * unity_SpriteColor;
                o.uv = v.uv;
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                float2 p = (i.uv - 0.5) * 4.0;                       // the disk's own coordinates: radius 1
                float r2 = dot(p, p);
                half4 face = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                // the sun as the moon sees it: behind it at new moon, behind us at full, to the right while it waxes
                float th = 6.2831853 * _Phase;
                float3 s = float3(sin(th), 0.0, -cos(th));
                float tilt = _Tilt * (s.x >= 0.0 ? 1.0 : -1.0);
                s.xy = float2(cos(tilt) * s.x, sin(tilt) * s.x);
                float z = sqrt(saturate(1.0 - r2));
                float mu0 = dot(float3(p, z), s);
                float lit = smoothstep(-0.025, 0.07, mu0);
                float ls = saturate(mu0) / max(saturate(mu0) + z, 1e-3) * 2.0;                 // Lommel-Seeliger, 1 at the full moon's centre
                float bright = lerp(lit, ls, 0.7) * lit;
                half k = 0.5 - 0.5 * cos(th);                                                   // the lit fraction
                half3 earth = half3(0.52, 0.68, 1.0) * (_Earth * 0.55 * pow(1.0 - k, 1.5));     // subtle silver-blue earthshine
                // Radiant silver-white moonlit crescent matching Midnight Watch Over the Aqueduct (crisp even at thin crescent)
                half3 limbTint = half3(0.96, 0.98, 1.04);
                half3 moon = lerp(face.rgb, max(face.rgb, half3(0.72, 0.76, 0.84)), 0.45) * limbTint * (bright * _Bright * 1.65) + face.rgb * earth * (1.0 - lit);
                // Generous silver-blue atmospheric halo around the crescent (luminous even at thin crescent phase)
                float d = max(sqrt(r2) - 1.0, 0.0);
                half haloGain = lerp(0.62, 1.0, pow(saturate(k), 0.55));
                half halo = _Halo * haloGain * (0.34 * exp(-d * 2.4) + 0.12 * exp(-d * 0.78)) * smoothstep(2.0, 1.35, sqrt(r2));
                half3 col = moon * face.a + half3(0.72, 0.84, 1.0) * halo;
                return half4(col * i.c.rgb * i.c.a, 0);
            }
            ENDHLSL
        }
    }
}
