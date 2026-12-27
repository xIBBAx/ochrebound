// The film of the children's room, thrown on the wall of the loggia (MenuCameraRig: a menu opened while they are at home).
// Seen from the spot where it fills the frame it is the film itself; from anywhere else, a lit picture on old plaster with a
// soft edge. It is light, so it takes no light: only the wall's own tooth, as the look leaves it.
Shader "Hidden/Ochrebound/MenuFilm"
{
    Properties
    {
        _Film ("The film's frame", 2D) = "black" {}
        _Shown ("How much of it is up", Range(0, 1)) = 1
        _Wall ("How much of the wall is in it", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Cull Off ZWrite Off ZTest LEqual
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Pass
        {
            Tags { "LightMode" = "Universal2D" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/Ochrebound/Shaders/RevealedFace.hlsl"
            TEXTURE2D(_Film); SAMPLER(sampler_Film);
            CBUFFER_START(UnityPerMaterial)
                half _Shown, _Wall;
            CBUFFER_END
            struct A { float3 pos : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            V Vert(A i) { V o; o.pos = TransformObjectToHClip(i.pos); o.uv = i.uv; return o; }
            half4 Frag(V i) : SV_Target
            {
                float2 d = max(-i.uv, i.uv - 1.0) * float2(1.0, 0.5625);             // past the picture's edge, in widths of it
                half a = 1.0 - smoothstep(0.0, 0.014, max(d.x, d.y));
                half3 c = SAMPLE_TEXTURE2D(_Film, sampler_Film, saturate(i.uv)).rgb;
                float2 q = i.uv * float2(3.9, 2.19); float fp = max(fwidth(q.x), fwidth(q.y));
                half tooth = ((half)OchreValueNoise(q * 9.0) - 0.5) * 0.10 + ((half)OchreValueNoise(q * 46.0) - 0.5) * 0.07 * OchreBandKeep(0.022, fp);
                c *= 1.0 + tooth * _Wall; c = lerp(c, c * half3(1.0, 0.95, 0.86) + half3(0.020, 0.014, 0.008), _Wall);
                return half4(c, a * _Shown);
            }
            ENDHLSL
        }
    }
}
