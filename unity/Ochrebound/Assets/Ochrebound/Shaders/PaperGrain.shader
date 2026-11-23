// One sheet of cold-press watercolour paper laid over the whole frame (Hero Frame): a multiply of its tooth at a few
// per cent, so the painted plate and Ishia and Kai read as drawn on the same paper. The texture is CC0 ambientCG
// Paper001, normalised so its average does nothing and only the grain darkens. Screen-held, unlit, WebGL-safe.
Shader "Ochrebound/PaperGrain"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Grain ("Paper (grain)", 2D) = "white" {}
        _Strength ("Strength", Range(0, 0.2)) = 0.05
        _Tiling ("Tiling (sheets across the screen)", Float) = 2.2
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend DstColor Zero
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            Tags { "LightMode" = "Universal2D" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Grain); SAMPLER(sampler_Grain);
            CBUFFER_START(UnityPerMaterial) half _Strength; float _Tiling; CBUFFER_END
            struct A { float3 p : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert(A v) { V o; o.p = TransformObjectToHClip(v.p); o.uv = v.uv; return o; }
            half4 frag(V i) : SV_Target
            {
                half g = SAMPLE_TEXTURE2D(_Grain, sampler_Grain, i.uv * float2(_Tiling * 16.0 / 9.0, _Tiling)).r;
                half m = 1.0 - _Strength * saturate(1.0 - g);
                return half4(m, m, m, 1);
            }
            ENDHLSL
        }
    }
}
