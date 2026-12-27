// Light through the fig at the Door (owner, 29 Nov 2026; Balanced and Painterly High): soft leaf-shadows swaying over the
// cobbles and the children's shoulders, on the world's clock (_OchreWorldTime: they stop dead when the game pauses).
// A multiply over a quad under the crown, above the children, below every occluder; fades out at the quad's edges.
Shader "Hidden/Ochrebound/CanopyDapple"
{
    Properties { _Strength ("Strength", Range(0, 0.4)) = 0.12 _Scale ("Leaf scale (m)", Float) = 0.55 }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend DstColor Zero
        Cull Off ZWrite Off
        Pass
        {
            Tags { "LightMode" = "Universal2D" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial) half _Strength; float _Scale; CBUFFER_END
            float _OchreWorldTime;
            float4 _OchreWind;
            half4 _OchreShCool;
            float4 _OchreStand;             // the menu's street as it is built (MenuStreet): y how far it wears this light itself (OchreStreetShade.hlsl)
            struct A { float3 p : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; float2 w : TEXCOORD1; };
            V vert(A v)
            {
                V o; float3 wp = TransformObjectToWorld(v.p); o.p = TransformWorldToHClip(wp); o.uv = v.uv; o.w = wp.xy;
                if (_OchreStand.y >= 0.999) o.p = float4(2.0, 2.0, 2.0, 1.0);    // the street stands and wears it itself
                return o;
            }
            float hash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float noise(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x), lerp(hash(i + float2(0, 1)), hash(i + float2(1, 1)), f.x), f.y);
            }
            half4 frag(V i) : SV_Target
            {
                float t = _OchreWorldTime;
                float breeze = saturate(_OchreWind.x);
                float2 sway = float2(sin(t * 0.61) * 0.07 + sin(t * 1.37) * 0.025, sin(t * 0.43) * 0.03) * breeze;   // stops cleanly on Still / Reduced Motion
                float2 p = (i.w + sway) / _Scale;
                float leaves = noise(p) * 0.65 + noise(p * 2.13 + 7.1) * 0.35;
                half shade = smoothstep(0.42, 0.62, leaves);                         // soft-edged leaf shapes
                half edge = smoothstep(0.0, 0.22, i.uv.x) * smoothstep(1.0, 0.78, i.uv.x) * smoothstep(0.0, 0.12, i.uv.y) * smoothstep(1.0, 0.55, i.uv.y);
                half k = saturate(shade * edge * _Strength * 3.0) * (1.0 - (half)_OchreStand.y);   // 0.12 -> at most ~14 % darker in a leaf's shade
                half3 tint = lerp(half3(0.62, 0.60, 0.72), saturate(_OchreShCool.rgb + 0.40), 0.55);
                return half4(lerp(half3(1, 1, 1), tint, k), 1);
            }
            ENDHLSL
        }
    }
}
