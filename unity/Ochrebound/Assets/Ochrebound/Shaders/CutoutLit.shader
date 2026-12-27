// A painted cut-out on a skinned mesh (Hero Frame actors: the pressman, the woman reading, the townsfolk). URP 2D
// lit exactly like the sprites around it (ambient, the masked sun, lanterns), but without the sprite-only instance
// data, so a MeshRenderer can carry it. _MainTex comes per renderer (MaterialPropertyBlock).
Shader "Ochrebound/CutoutLit"
{
    Properties
    {
        [HideInInspector] _Premul("Premultiplied (cut-outs: edge-bled, premultiplied in linear light)", Float) = 0
        [HideInInspector] _SrcBlend("Src blend", Float) = 5
        [PerRendererData] _MainTex("Diffuse", 2D) = "white" {}
        _MaskTex("Mask", 2D) = "white" {}
        _NormalMap("Normal Map", 2D) = "bump" {}
        _Color("Tint", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags {"Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Blend [_SrcBlend] OneMinusSrcAlpha, One OneMinusSrcAlpha
        Cull Off ZWrite Off
        Pass
        {
            Tags { "LightMode" = "Universal2D" }
            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"
            #pragma vertex LitVertex
            #pragma fragment LitFragment
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/ShapeLightShared.hlsl"
            struct Attributes { COMMON_2D_INPUTS half4 color : COLOR; };
            struct Varyings { COMMON_2D_LIT_OUTPUTS half4 color : COLOR; };
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Lit2DCommon.hlsl"
            CBUFFER_START(UnityPerMaterial) half4 _Color;  float _Premul; CBUFFER_END
            Varyings LitVertex(Attributes input) { Varyings o = CommonLitVertex(input); o.color = input.color * _Color; o.color.rgb *= lerp(1.0, o.color.a, _Premul); return o; }
            #include "Assets/Ochrebound/Shaders/OchreOrbit.hlsl"
            half4 LitFragment(Varyings input) : SV_Target { input.lightingUV = OchreLightUV(input.lightingUV, input.positionCS); return CommonLitFragment(input, input.color); }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" "Queue"="Transparent" "RenderType"="Transparent"}
            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"
            #pragma vertex UnlitVertex
            #pragma fragment UnlitFragment
            struct Attributes { COMMON_2D_INPUTS half4 color : COLOR; };
            struct Varyings { COMMON_2D_OUTPUTS half4 color : COLOR; };
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/2DCommon.hlsl"
            CBUFFER_START(UnityPerMaterial) half4 _Color;  float _Premul; CBUFFER_END
            Varyings UnlitVertex(Attributes input) { Varyings o = CommonUnlitVertex(input); o.color = input.color * _Color; o.color.rgb *= lerp(1.0, o.color.a, _Premul); return o; }
            half4 UnlitFragment(Varyings input) : SV_Target { return CommonUnlitFragment(input, input.color); }
            ENDHLSL
        }
    }
}
