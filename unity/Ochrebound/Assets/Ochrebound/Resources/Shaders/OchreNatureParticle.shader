// Gouache particles (NatureFX, 29 Nov 2026): the downloaded smoke and leaf, tinted by each particle's colour (the palette
// lives in NatureFX, never in the texture), alpha-blended (smoke that shades as well as lights, never an additive glow).
// At night (SceneLighting's _OchreNight) smoke, fog and leaves are moonlit: the same forms, dim and blue.
Shader "Hidden/Ochrebound/NatureParticle"
{
    Properties { _MainTex ("Texture", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off ZWrite Off
        Pass
        {
            Tags { "LightMode" = "Universal2D" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial) float4 _MainTex_ST; CBUFFER_END
            half _OchreNight;
            struct A { float3 p : POSITION; half4 c : COLOR; float2 uv : TEXCOORD0; };
            struct V { float4 p : SV_POSITION; half4 c : COLOR; float2 uv : TEXCOORD0; };
            V vert(A v) { V o; o.p = TransformObjectToHClip(v.p); o.c = v.c; o.uv = TRANSFORM_TEX(v.uv, _MainTex); return o; }
            half4 frag(V i) : SV_Target { half4 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv); return half4(t.rgb * i.c.rgb * lerp(half3(1.0, 1.0, 1.0), half3(0.20, 0.23, 0.34), _OchreNight), t.a * i.c.a); }
            ENDHLSL
        }
    }
}
