// Night of the Basin: light that adds (stars, the moon, a shooting star, lit windows, banked embers), faded and tinted by
// the SpriteRenderer's own colour. Unity 6 passes a sprite's colour as unity_SpriteColor, not in the vertex colour, so
// this reads it (SpriteAdditive, the day's shafts and motes, does not, and keeps its look exactly).
Shader "Ochrebound/NightGlow"
{
    Properties { [PerRendererData] _MainTex ("Sprite", 2D) = "white" {} _Intensity ("Intensity", Range(0, 4)) = 1 }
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
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial) half _Intensity; CBUFFER_END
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
                o.c = v.c * unity_SpriteColor;
                o.uv = v.uv;
                return o;
            }
            half4 frag(V i) : SV_Target { half4 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv) * i.c; return half4(t.rgb * t.a * _Intensity, 0); }
            ENDHLSL
        }
    }
}
