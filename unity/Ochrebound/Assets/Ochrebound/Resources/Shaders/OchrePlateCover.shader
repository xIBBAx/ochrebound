// The painted planes of the street, seen turned, are drawn from the farthest to the nearest, and where a nearer one is whole
// paint everything behind it was painted for nothing: the sky, the night's sheets, the valley's mist, the hills. This writes only
// depth, before all of them, for the inside of each plane's paint (MenuPlateCovers), so the card never works those pixels out.
// The sheet stands on the plane's own rays from the eye, pushed back past everything that is drawn after its plane: it can hide
// only what that paint would have been laid over anyway. No colour is written.
Shader "Hidden/Ochrebound/PlateCover"
{
    Properties { [ToggleUI] _ZWrite("Depth write", Float) = 1 }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Cull Off ZWrite [_ZWrite] ZTest LEqual ColorMask 0

        HLSLINCLUDE
        #pragma target 3.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Assets/Ochrebound/Shaders/OchreOrbit.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float _ZWrite;
        CBUFFER_END
        struct A { float3 at : POSITION; float2 how : TEXCOORD0; };      // how: how far back it stands (m), the plane's parallax factor
        float4 Vert(A i) : SV_POSITION
        {
            if (_OchreOrbit.w < 0.5) return float4(0.0, 0.0, 0.0, 1.0);           // the street's own picture: nothing
            float3 p = TransformObjectToWorld(i.at), eye = _WorldSpaceCameraPos;
            // OchreEdge lets each plane's outermost paint go: never cover there (the numbers are its own, a touch further in)
            float2 s = OchreStreetXY(p);
            const float west = i.how.y > 0.93 ? -0.79 : i.how.y > 0.8 ? -0.96 : -1.09;
            float2 low = float2(i.how.y > 0.6 ? (_OchreWest > 0.5 ? _OchreOrbit.x + west * _OchreOrbit.z : -13.9) : 0.40, 0.04), high = float2(i.how.y > 0.93 ? _OchreOrbit.x + 0.33 * _OchreOrbit.z : 1e5, 7.80);
            s = clamp(s, low, high);
            p.xy = _OchreOrbit.xy + (s - _OchreOrbit.xy) * ((_OchreOrbit.z + p.z) / _OchreOrbit.z);
            return TransformWorldToHClip(eye + (p - eye) * ((i.how.x - eye.z) / max(p.z - eye.z, 0.05)));
        }
        half4 Frag() : SV_Target { return 0; }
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
