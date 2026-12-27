// Real objects in the painted street (2 Dec 2026, owner: "add more elements inside of this world ... rather than [making
// 3D models from scratch] go for smart work ... downloading online"): CC0 models from Poly Haven (Models3D/CREDITS.json),
// drawn so they belong to the painting rather than sit on it.
//
//   light  the same URP 2D light textures that light the painted planes (every Hour of the Quarter, the hearths' glow),
//          so a pot by the forge warms exactly as the painted wall behind it does;
//   form   the street's own sun (SceneLighting's _OchreSunDir / _OchreSunColor) on the model's real normals: a soft
//          painted terminator and a cool shadow side, the one thing a painted sprite can never do as the camera passes;
//   fire   the Door, forge and oven (_OchreHearth0..2) warm the side that faces them;
//   paint  the photo texture's fine detail pulled toward its broad colour (a lower mip), so it reads as brushed;
//   ink    a warm iron-gall line where the surface turns away (the painting's own outlines).
// One texture, two fetches, no extra targets: WebGL 2 safe.
Shader "Ochrebound/StreetModel"
{
    Properties
    {
        _MainTex("Colour (A = cut-out for leaves)", 2D) = "white" {}
        _Tint("Tint", Color) = (1, 1, 1, 1)
        _Cutoff("Cut-out threshold (0 = solid)", Range(0, 1)) = 0
        _Soften("Brush softening (mip bias)", Range(0, 4)) = 1.2
        _Flatten("Detail flattened toward the broad colour", Range(0, 1)) = 0.35
        _Ink("Ink line at the silhouette", Range(0, 1)) = 0.75
        _Form("Form light strength", Range(0, 1)) = 0.8
        _Exposure("Albedo exposure (a photo's real albedo to the painting's key)", Range(0.5, 2)) = 1.15
        _Saturation("Local colour saturation (the painting's colour is laid on, not photographed)", Range(0, 2.5)) = 1.5
        _Lift("Gouache lift of the darks", Range(0, 0.5)) = 0.04
        _Spec("Glint (brass, glaze)", Range(0, 1.5)) = 0
        _Gloss("Glint tightness", Range(2, 64)) = 14
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Cull [_Cull]
        ZWrite On
        ZTest LEqual
        Blend Off

        Pass
        {
            Tags { "LightMode" = "Universal2D" }

            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"
            #pragma vertex ModelVertex
            #pragma fragment ModelFragment
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/ShapeLightShared.hlsl"

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half2 lightingUV : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float3 positionWS : TEXCOORD3;
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/CombinedShapeLightShared.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Tint;
                half _Cutoff, _Soften, _Flatten, _Ink, _Form, _Cull, _Exposure, _Lift, _Saturation, _Spec, _Gloss;
            CBUFFER_END
            float4 _OchreSunDir;
            half4 _OchreSunColor;
            #include "Assets/Ochrebound/Shaders/OchreOrbit.hlsl"
            #include "Assets/Ochrebound/Shaders/NightVision.hlsl"   // _OchreNight and the moonlit eye (0 by day: exact identity)
            float4 _OchreHearth0, _OchreHearth1, _OchreHearth2;
            half4 _OchreHearthCol0, _OchreHearthCol1, _OchreHearthCol2;

            Varyings ModelVertex(Attributes input)
            {
                Varyings o = (Varyings)0;
                o.positionWS = TransformObjectToWorld(input.positionOS);
                o.positionCS = TransformWorldToHClip(o.positionWS); o.positionCS.z += OchreModelDepth(o.positionWS.z);
                o.uv = TRANSFORM_TEX(input.uv, _MainTex);
                o.lightingUV = half2(ComputeScreenPos(o.positionCS / o.positionCS.w).xy);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return o;
            }

            half3 ToDisplay(half3 c)
            {
                c = max(c, 0);
                return lerp(1.055 * pow(c, 1.0 / 2.4) - 0.055, c * 12.92, step(c, 0.0031308));
            }
            half3 ToLinear(half3 c)
            {
                c = saturate(c);
                return lerp(pow((c + 0.055) / 1.055, 2.4), c / 12.92, step(c, 0.04045));
            }

            half3 Hearth(float4 h, half4 col, float3 p, float3 n)
            {
                if (h.z <= 0.0) return 0;
                float2 dv = h.xy - p.xy;
                half att = saturate(1.0 - length(dv) / h.z); att *= att * h.w;
                half facing = saturate(dot(n, normalize(float3(dv, -0.6))) * 0.7 + 0.3);
                return col.rgb * (att * facing);
            }

            half4 ModelFragment(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D_BIAS(_MainTex, sampler_MainTex, i.uv, _Soften);
                if (_Cutoff > 0.0) clip(tex.a - _Cutoff);
                half3 broad = SAMPLE_TEXTURE2D_BIAS(_MainTex, sampler_MainTex, i.uv, _Soften + 3.0).rgb;
                // a photo's albedo is a real object's (terracotta ~0.35); the painting is laid in a high key (its jars ~0.7)
                half3 albedo = lerp(tex.rgb, broad, _Flatten) * _Tint.rgb;
                half luma = dot(albedo, half3(0.2126, 0.7152, 0.0722));
                half sat = lerp(_Saturation, min(_Saturation, 1.15), _OchreNight);
                albedo = saturate(lerp(luma.xxx, albedo, sat) * _Exposure);

                SurfaceData2D surfaceData;
                InputData2D inputData;
                InitializeSurfaceData(albedo, 1.0, half4(1, 0, 0, 1), half3(0, 0, 1), surfaceData);
                InitializeInputData(i.uv, OchreLightUV(i.lightingUV, i.positionCS), inputData);
                half3 c = ToDisplay(CombinedShapeLightShared(surfaceData, inputData).rgb);

                float3 n = normalize(i.normalWS) * (front ? 1.0 : -1.0);
                // the sun on its own form: a soft painted terminator, the shadow side cool, the lit side a touch warm
                float3 L = normalize(_OchreSunDir.xyz + float3(0.0, 0.0, -0.35));
                half wrap = smoothstep(-0.3, 0.6, dot(n, L));
                half3 sun = saturate(_OchreSunColor.rgb);
                half3 shadowCol = lerp(half3(0.56, 0.47, 0.45), half3(0.46, 0.50, 0.62), _OchreNight);
                half3 shade = lerp(shadowCol, 1.0 + 0.10 * sun, wrap);   // the painting's shadow side: deeper and warm by day, moonlit indigo at night
                c *= lerp(1.0, shade, _Form);
                // the fires warm the side that faces them
                half3 fire = Hearth(_OchreHearth0, _OchreHearthCol0, i.positionWS, n) + Hearth(_OchreHearth1, _OchreHearthCol1, i.positionWS, n)
                           + Hearth(_OchreHearth2, _OchreHearthCol2, i.positionWS, n);
                c += c * fire * lerp(0.45, 0.24, _OchreNight);
                // a glint where the sun reflects to the eye (brass, glaze): what tells metal from plaster
                if (_Spec > 0.0)
                {
                    float3 r = reflect(float3(0.0, 0.0, 1.0), n);
                    c += _Spec * (1.0 - 0.55 * _OchreNight) * pow(saturate(dot(r, L)), _Gloss) * (0.55 + 0.45 * sun) * smoothstep(0.0, 0.3, wrap);
                }
                // under the moon the 3D vessels and potted plants take the same scotopic eye as the painted plates (exact identity by day)
                c = OchreNightVision(c, OchreLightUV(i.lightingUV, i.positionCS));
                // ink where the surface turns away from the eye (the camera looks along +z)
                half rim = 1.0 - saturate(abs(n.z));
                half ink = smoothstep(0.62, 0.97, rim) * _Ink;
                c = lerp(c, c * half3(0.42, 0.32, 0.24), ink);
                c = 1.0 - (1.0 - c) * (1.0 - _Lift * (1.0 - 0.85 * _OchreNight));   // gouache never goes to black: the darks lifted as the plates' are
                return half4(ToLinear(c), 1.0);
            }
            ENDHLSL
        }
    }
}
