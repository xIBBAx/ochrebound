// The rest of the street, for a menu opened anywhere along it: the oak whole, and the street past its painted end.
//  _Laid 0: a painted card on the street's own plane, read by its uv.
//  _Laid 1: real walls with one painting laid on them from the point it was painted from. Each corner carries the place in that
//           painting it shows (its own, or the same kind of wall further along for what the painter could not see), so paint is
//           moved but never stretched. What hangs on the house next door (a lantern, its bracket, an awning) is laid the same way, and the awning's cloth (own: its place in the painting, and in z how
//           loose it is) breathes with the wind. Same light, same night as everything else round the title page (MenuWorld.hlsl).
//  _Laid 2: what hangs out past a wall's straight edge (tiles, ivy): small pieces of a painting, packed; each corner has its place in the
//           sheet, how much it is leaves (z), and its place in the painting (own), so that it stirs with the painting's own wind.
Shader "Ochrebound/Menu Card"
{
    Properties
    {
        [NoScaleOffset] _Paint("Paint", 2D) = "grey" {}
        _Laid("1 laid on walls from the painter's eye, 2 pieces past a wall's edge", Float) = 0
        [ToggleUI] _Lamp("A lantern: its glass keeps its light at night", Float) = 0
        [ToggleUI] _Cloth("Hangs next door: its cloth is loose, each corner says how much", Float) = 0
        [ToggleUI] _ZWrite("Depth write", Float) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Cull Off
        ZWrite [_ZWrite]
        ZTest LEqual
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Pass
        {
            Tags { "LightMode" = "Universal2D" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #define USE_SHAPE_LIGHT_TYPE_0 0
            #include "Assets/Ochrebound/Shaders/NightVision.hlsl"
            #include "Assets/Ochrebound/Shaders/OchreOrbit.hlsl"
            #include "Assets/Ochrebound/Shaders/MenuWorld.hlsl"

            TEXTURE2D(_Paint); SAMPLER(sampler_Paint);
            CBUFFER_START(UnityPerMaterial)
                float4x4 _Painter;                      // the street's axes to the painting: u w, v w, w
                half _Laid, _Lamp, _Cloth, _ZWrite;
                float4 _Paint_TexelSize;
            CBUFFER_END

            struct A { float3 positionOS : POSITION; float3 paint : TEXCOORD0; float3 own : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float3 q : TEXCOORD0; float3 p : TEXCOORD1; float3 own : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };

            V Vert(A i)
            {
                V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.p = TransformObjectToWorld(i.positionOS); o.positionCS = TransformWorldToHClip(o.p);
                o.q = _Laid > 0.5 && _Laid < 1.5 ? mul(_Painter, float4(i.paint, 1.0)).xyz : float3(i.paint.xy, 1.0); o.own = float3(i.own.xy, _Laid > 1.5 ? i.paint.z : i.own.z);
                return o;
            }

            half4 Frag(V i) : SV_Target
            {
                float2 uv = i.q.xy / max(i.q.z, 1e-3); half4 m = 0.0; float2 own = i.own.xy;
                if (_Laid < 0.5) { own = uv * 0.32; m.r = smoothstep(0.12, 0.45, uv.y); uv += MenuStir(m * 3.0, own, float2(1.0, 0.0)); }      // the oak: still at the foot, its crown in the wind
                else if (_Cloth > 0.5 && _Laid < 1.5) { m.b = i.own.z; uv += MenuStir(m, own, MenuEast[0]) * float2(7680.0, 4320.0) * _Paint_TexelSize.xy; }      // (its sheet is the painting at twice its size, tools/art/menuworld/hung.py)
                if (_Laid > 1.5) { m.r = i.own.z; uv += MenuStir(m, own, float2(0.3, 0.0)) * float2(3840.0, 2160.0) * _Paint_TexelSize.xy; }
                half4 c = SAMPLE_TEXTURE2D(_Paint, sampler_Paint, uv);
                clip(c.a - 0.02);
                half glow = _Lamp * smoothstep(0.30, 0.62, c.r) * max(smoothstep(0.10, 0.34, c.r - c.b), smoothstep(0.52, 0.78, min(c.r, c.g)));      // the glass, and the white heart of the flame
                c.rgb *= (1.0 + glow * _MenuAir.z) * MenuShine(m, own);
                return half4(MenuLit(c.rgb, i.p, 0.0, glow), c.a * MenuLet(i.p, false));
            }
            ENDHLSL
        }
    }
}
