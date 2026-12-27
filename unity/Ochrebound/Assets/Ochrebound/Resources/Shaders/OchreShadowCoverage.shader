// OchreShadowSystem's coverage (owner, 29 Nov 2026): every shadow of the street is drawn into ONE single-channel target as
// its coverage (0..1), combined with BlendOp Max, so wherever two shadows overlap the street is darkened once, never twice.
// Drawn by a command buffer with the street camera's view (OchreShadowSystem), never by the 2D renderer itself.
//   Pass 0 Silhouette  a figure's own drawing, projected (positions already on the ground, in world space): its alpha x the
//                      vertex alpha (the caster's strength)
//   Pass 1 Oval        a soft contact oval (uv -1..1 across the quad): the old contact shadow's flat 0.78 plateau and rim
//   Pass 2 Band        a giant's shadow passing over the street: a soft band across u, fading out toward the roofs (v)
//   Pass 3 Blur        a 5-tap separable Gaussian of _MainTex along _BlurStep (uv per tap; the penumbra), for cmd.Blit
//   Pass 4 Blur        the same Gaussian, drawn as quads round the shadows only
Shader "Hidden/Ochrebound/ShadowCoverage"
{
    Properties { _MainTex ("Source", 2D) = "black" {} }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Cull Off ZWrite Off ZTest Always
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
        // Global blur step set per-blit via CommandBuffer.SetGlobalVector (must sit outside UnityPerMaterial for SRP Batcher).
        float4 _BlurStep;
        struct A { float3 p : POSITION; float4 c : COLOR; float2 uv : TEXCOORD0; };
        struct V { float4 p : SV_POSITION; float4 c : COLOR; float2 uv : TEXCOORD0; };
        V vert(A v) { V o; o.p = TransformWorldToHClip(v.p); o.c = v.c; o.uv = v.uv; return o; }
        ENDHLSL
        Pass
        {
            Name "Silhouette"
            Blend One One BlendOp Max ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            half4 frag(V i) : SV_Target { half a = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).a * i.c.a; return half4(a, a, a, a); }
            ENDHLSL
        }
        Pass
        {
            Name "Oval"
            Blend One One BlendOp Max ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            half4 frag(V i) : SV_Target
            {
                float r = length(i.uv);                         // uv runs -1..1 across the oval
                half a = saturate((1.0 - r) / 0.14) * i.c.a;     // flat plateau, a soft rim (kid_shadow.png's profile)
                return half4(a, a, a, a);
            }
            ENDHLSL
        }
        Pass
        {
            Name "Band"
            Blend One One BlendOp Max ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            half4 frag(V i) : SV_Target
            {
                float u = i.uv.x, v = i.uv.y;                    // u 0..1 across the band, v 0 at the street .. 1 at the roofs
                half across = smoothstep(0.0, 0.35, u) * smoothstep(1.0, 0.65, u);
                half up = 1.0 - smoothstep(0.55, 1.0, v);
                half a = across * up * i.c.a;
                return half4(a, a, a, a);
            }
            ENDHLSL
        }
        Pass
        {
            Name "Blur"
            Blend Off ColorMask R
            HLSLPROGRAM
            #pragma vertex bvert
            #pragma fragment frag
            struct BA { float4 p : POSITION; float2 uv : TEXCOORD0; };
            struct BV { float4 p : SV_POSITION; float2 uv : TEXCOORD0; };
            BV bvert(BA v) { BV o; o.p = TransformObjectToHClip(v.p.xyz); o.uv = v.uv; return o; }
            half4 frag(BV i) : SV_Target
            {
                float2 d = _BlurStep.xy;                        // one tap apart, in uv (set per blit by OchreShadowSystem)
                half s = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).r * 0.3829;
                s += (SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv + d).r + SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv - d).r) * 0.2417;
                s += (SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv + 2.0 * d).r + SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv - 2.0 * d).r) * 0.0668;
                return half4(s, s, s, s);
            }
            ENDHLSL
        }
        Pass
        {
            // The same blur, drawn only where a shadow lies: quads in the street's metres (OchreShadowSystem, Blur). Each pixel reads the
            // source at its own place in the target (_BlurStep.zw: 1 / size), so no API's idea of which way is up comes into it.
            Name "Blur, where a shadow lies"
            Blend Off ColorMask R
            HLSLPROGRAM
            #pragma vertex rvert
            #pragma fragment frag
            struct RA { float3 p : POSITION; };
            struct RV { float4 p : SV_POSITION; };
            RV rvert(RA v) { RV o; o.p = TransformWorldToHClip(v.p); return o; }
            half4 frag(RV i) : SV_Target
            {
                float2 uv = i.p.xy * _BlurStep.zw, d = _BlurStep.xy;
                half s = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, uv, 0).r * 0.3829;
                s += (SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, uv + d, 0).r + SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, uv - d, 0).r) * 0.2417;
                s += (SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, uv + 2.0 * d, 0).r + SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, uv - 2.0 * d, 0).r) * 0.0668;
                return half4(s, s, s, s);
            }
            ENDHLSL
        }
    }
}
