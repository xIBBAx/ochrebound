// Light that adds: sun shafts, sunlit motes, wind ribbons. Colour x alpha added to what is behind (never darkens).
Shader "Ochrebound/SpriteAdditive"
{
    Properties { [PerRendererData] _MainTex ("Sprite", 2D) = "white" {} _Intensity ("Intensity", Range(0, 4)) = 1 _Color ("Tint", Color) = (1, 1, 1, 1) }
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial) half _Intensity; half4 _Color; CBUFFER_END
            struct A { float3 p : POSITION; half4 c : COLOR; float2 uv : TEXCOORD0; };
            struct V { float4 p : SV_POSITION; half4 c : COLOR; float2 uv : TEXCOORD0; };
            V vert(A v) { V o; o.p = TransformObjectToHClip(v.p); o.c = v.c; o.uv = v.uv; return o; }
            half4 frag(V i) : SV_Target { half4 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv) * i.c * _Color; return half4(t.rgb * t.a * _Intensity, 0); }
            ENDHLSL
        }
    }
}
