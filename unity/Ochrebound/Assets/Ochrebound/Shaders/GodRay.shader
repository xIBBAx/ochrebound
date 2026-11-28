// Crepuscular rays (owner's art bible): an additive tilted quad whose light is broken by stripy noise scrolling along
// the beam, faded softly at its edges and ends, warm where it enters. WebGL-safe: no textures beyond the beam mask.
Shader "Ochrebound/GodRay"
{
    Properties
    {
        [PerRendererData] _MainTex ("Beam mask", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 0.88, 0.66, 0.2)
        _Scroll ("Scroll speed", Float) = 0.05
        _Stripes ("Stripe density", Float) = 9
        // a beam is light caught by the street's dusty air: against open sky it is not seen. World y where it is whole
        // (x) and gone (y); x >= y = no fade. Set per shaft by LightShaft.
        _SkyFade ("Sky fade (world y: whole below x, gone above y)", Vector) = (0, 0, 0, 0)
    }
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
            CBUFFER_START(UnityPerMaterial) half4 _Color; float _Scroll, _Stripes; float4 _SkyFade; CBUFFER_END
            float _OchreWindTime; float _OchreWorldTime;   // the living world's clock (GlobalWindField / LiveClock): stills and sequences match play
            struct A { float3 p : POSITION; half4 c : COLOR; float2 uv : TEXCOORD0; };
            struct V { float4 p : SV_POSITION; half4 c : COLOR; float2 uv : TEXCOORD0; float wx : TEXCOORD1; float wy : TEXCOORD2; };
            V vert(A v) { V o; o.p = TransformObjectToHClip(v.p); o.c = v.c; o.uv = v.uv; float3 w = TransformObjectToWorld(v.p); o.wx = w.x; o.wy = w.y; return o; }
            float hash(float n) { return frac(sin(n) * 43758.5453); }
            float noise1(float x) { float i = floor(x), f = frac(x); f = f * f * (3 - 2 * f); return lerp(hash(i), hash(i + 1), f); }
            half4 frag(V i) : SV_Target
            {
                half mask = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).a;
                float t = _OchreWorldTime * _Scroll;                 // the world's clock: stops with the pause (WorldPauseClock)
                // stripes across the beam drifting slowly, and dust breathing along it
                float st = noise1(i.uv.x * _Stripes + i.wx * 0.7 + t * 3.0) * 0.65 + noise1(i.uv.x * _Stripes * 2.3 - t * 2.0 + 11.0) * 0.35;
                float along = 0.75 + 0.25 * noise1(i.uv.y * 6.0 - t * 4.0 + i.wx);
                half a = mask * (0.35 + 0.65 * st) * along * _Color.a * i.c.a;
                if (_SkyFade.y > _SkyFade.x) a *= 1.0 - smoothstep(_SkyFade.x, _SkyFade.y, i.wy);
                return half4(_Color.rgb * a, 0);
            }
            ENDHLSL
        }
    }
}
