// The street's unlit sky sheets (the night's wash, the high wisps) while the menu's camera is turned: the stock unlit sprite, plus
// the ends the rest of that sky has (OchreOrbit): soft along its top, and gone towards the giant, where one painted distance takes
// over. MenuCameraRig puts it on for the turn and gives the sheets their own material back at home.
Shader "Hidden/Ochrebound/SkySheet"
{
    Properties { [PerRendererData] _MainTex ("Sprite", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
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
            struct A { float3 positionOS : POSITION; half4 c : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 p : SV_POSITION; half4 c : COLOR; float2 uv : TEXCOORD0; float2 w : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            V vert(A v)
            {
                V o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                SetUpSpriteInstanceProperties();
                v.positionOS = UnityFlipSprite(v.positionOS, unity_SpriteProps.xy);
                o.p = TransformObjectToHClip(v.positionOS); o.c = v.c * unity_SpriteColor; o.uv = v.uv; o.w = OchreStreetXY(TransformObjectToWorld(v.positionOS));
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                half4 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv) * i.c;
                t.a *= OchreEdge(i.w, 0.96); if (t.a <= 0.0) discard;
                return t;
            }
            ENDHLSL
        }
    }
}
