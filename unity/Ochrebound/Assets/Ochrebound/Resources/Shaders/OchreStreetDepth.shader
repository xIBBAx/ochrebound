// The street as it is built (OchreStand.hlsl, MenuStreet), depth alone, before everything else is drawn: what stands behind its solid
// parts is never worked out, not the sky, not the hills, not its own back walls. Its colour follows in its place among the other things
// and comes to the very same depth; this one lies a step behind it, so that none of it is lost to a rounding.
Shader "Hidden/Ochrebound/StreetDepth"
{
    Properties { [ToggleUI] _ZWrite("Depth write", Float) = 1 }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Cull Off ZWrite [_ZWrite] ZTest LEqual ColorMask 0 Offset 1, 1

        HLSLINCLUDE
        #pragma target 3.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Assets/Ochrebound/Shaders/OchreOrbit.hlsl"
        #include "Assets/Ochrebound/Shaders/OchreStand.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float _ZWrite;
        CBUFFER_END
        struct A { float3 at : POSITION; half4 color : COLOR; float4 stand : TEXCOORD1; };
        struct V { float4 clip : SV_POSITION; float2 rest : TEXCOORD0; };
        V Vert(A i)
        {
            V o; const OchreStood s = OchreStandUp(i.at, i.stand, i.color.a);
            o.clip = s.clip; o.rest = s.rest; return o;
        }
        half4 Frag(V i) : SV_Target { clip(OchreEdge(i.rest, 0.0) - 0.999); return 0; }      // where the painting's own edge lets go, what is behind it is seen
        ENDHLSL

        Pass
        {
            Tags { "LightMode" = "Universal2D" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            ENDHLSL
        }
    }
}
