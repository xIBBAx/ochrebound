// Moonlit air below the aqueduct and between roofs. Each quad rides its own painted plane.
// Sample the existing repeat-wrapped cloud field. No capture, history buffer or screen warp.
Shader "Hidden/Ochrebound/NightRain"
{
    Properties
    {
        _Alpha ("Opacity", Range(0, 1)) = 0
        _Mode ("Mode (0=AqueductMist, 1=ValleyMist)", Float) = 0
        _Density ("Cloud scale", Float) = 0.045
        _Flow ("Displacement in repeats", Float) = 0
        _Seed ("Layer seed", Float) = 1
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
                float _Flow;
                float _Seed;
            CBUFFER_END
            half _OchreNight;

            struct Attr { float3 pos : POSITION; float2 uv : TEXCOORD0; };
            struct Vary
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 field : TEXCOORD1;
            };

            Vary Vert(Attr v)
            {
                Vary o;
                o.pos = TransformObjectToHClip(v.pos);
                o.uv = v.uv;
                float x = v.pos.x + lerp(18.0, 34.0, _Mode);
                o.field = float2(x * _Density * 0.82 + _Seed * 0.17, v.uv.y * 0.248 + _Seed * 0.2);
                return o;
            }

            float Air(float2 uv)
            {
                return SAMPLE_TEXTURE2D(_OchreCloudTex, sampler_OchreCloudTex, uv).r - 0.5;
            }

            half4 Frag(Vary i) : SV_Target
            {
                float y = i.uv.y;
                float ends = smoothstep(0.0, 0.08, min(i.uv.x, 1.0 - i.uv.x))
                    * smoothstep(0.0, 0.168, y) * (1.0 - smoothstep(0.71, 1.0, y));

                // Large rolls lift smaller ones. Whole multiples of flow meet at the
                // wrap point, including the high-frequency thread along the lip.
                float2 p = i.field;
                float roll = Air(p * float2(0.67, 0.55) - float2(_Flow, 0));
                float lift = Air(p * float2(1.06, 1.3) - float2(2.0 * _Flow, 0.13 * roll));
                float2 fold = float2(0.086 * lift - 0.041 * roll, 0.061 * roll + 0.048 * lift);
                float lobe = Air((p + fold) * float2(2.24, 2.92) - float2(4.0 * _Flow, 0.41));
                float curl = Air((p + fold) * float2(4.7, 6.05) + float2(0.084 * lobe - 8.0 * _Flow, 0.163 * lobe));

                float body = 0.81 * roll + 0.48 * lift + 0.28 * lobe + 0.135 * curl;
                float height = y - lerp(0.30, 0.34, _Mode) - body * 0.93;
                float pool = smoothstep(-0.38, 0.10, -height);
                float lip = abs(height - 0.014 + 0.31 * lift - 0.37 * lobe + 0.22 * curl);
                float cap = 1.0 - smoothstep(0.015, 0.285, lip);
                float fume = smoothstep(-0.2, 0.24, body - 0.12 * lobe);
                float stream = smoothstep(-0.18, 0.25, lift + 0.32 * roll - 0.37 * lobe + 0.47 * curl);

                // Preserve the shadows under the piers. Moonlight catches the raised lip.
                float volume = 0.23 + 0.55 * fume + 0.19 * cap;
                float scatter = saturate(0.62 * cap + 0.21 * stream + 0.26 * lobe - 0.22 * curl + 0.39 * height);
                half3 shadow = lerp(half3(0.009, 0.016, 0.052), half3(0.003, 0.007, 0.024), _Mode);
                half3 light = lerp(half3(0.168, 0.233, 0.40), half3(0.125, 0.185, 0.329), _Mode);
                half3 colour = lerp(shadow, light, scatter * (0.46 + 0.54 * scatter));
                float a = min(0.93, ends * pool * volume * (_Alpha / 0.23) * _OchreNight); if (a <= 0.0) discard;      // over the bank's top there is no mist
                return half4(colour, a);
            }
            ENDHLSL
        }
    }
}
