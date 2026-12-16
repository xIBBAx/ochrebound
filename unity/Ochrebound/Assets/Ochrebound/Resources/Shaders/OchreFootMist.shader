// The only displaced coordinates belong to the two mist sprites over the paving.
// The painted street, legs, type and frame buffer are never sampled.
Shader "Hidden/Ochrebound/FootMist"
{
    Properties { [PerRendererData] _MainTex ("Mist", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Cull Off ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            Tags { "LightMode" = "Universal2D" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_OchreWindTex); SAMPLER(sampler_OchreWindTex);
            float4 _OchreWindWorld;

            struct Attr { float3 pos : POSITION; half4 col : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Vary { float4 pos : SV_POSITION; half4 col : COLOR; float3 uv : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };

            Vary Vert(Attr v)
            {
                Vary o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                SetUpSpriteInstanceProperties();
                v.pos = UnityFlipSprite(v.pos, unity_SpriteProps.xy);
                float3 wp = TransformObjectToWorld(v.pos);
                o.pos = TransformWorldToHClip(wp);
                o.col = v.col * unity_SpriteColor;
                // The CPU samples both ends of the street. Address texel centres.
                float along = (wp.x - _OchreWindWorld.x) * _OchreWindWorld.y;
                float halfCell = _OchreWindWorld.w;
                o.uv = float3(v.uv, lerp(halfCell, 1.0 - halfCell, along));
                return o;
            }

            half4 Frag(Vary i) : SV_Target
            {
                float2 uv = i.uv.xy;
                // Clear the boot and lift the shoulders of the displaced air.
                // The hollow narrows above the shin. The displaced rim rolls over it.
                half2 row = SAMPLE_TEXTURE2D(_OchreWindTex, sampler_OchreWindTex, float2(i.uv.z, 0.5)).ba;
                float foot = row.x * (1.0 - smoothstep(0.26, 0.82, uv.y));
                float lip = 1.0 - row.y;
                float flex = uv.y * (1.0 - uv.y);
                uv.y += (0.33 * foot - 0.74 * lip) * flex;
                half4 mist = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv) * i.col;
                mist.a = saturate(mist.a * (1.0 - 0.95 * foot) * (1.0 + 0.50 * lip));
                return mist;
            }
            ENDHLSL
        }
    }
}
