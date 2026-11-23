// The painted world under the one sun (owner's Painterly 2D Environment Revamp). URP 2D Sprite-Lit, so every light
// in the scene reaches it the same way it reaches Ishia and Kai: the Global ambient (blend style 0, Multiply) and the
// Global sun (blend style 2, Multiply with Mask R), where _MaskTex R is the sun term painted from the bake (a cast
// shadow or a face turned from the sun reads 0), plus the lanterns and door lamps, normal-mapped where a tile has a
// normal map. After the light, each depth plane takes its value band (art/spec/world/plane_looks.json): saturation,
// contrast around mid-grey, lift, brightness, a lift toward the dusty amber air, and mist pooling at its base in world
// height ("misty separators"). The band is worked in display space so it matches tools/art/plane_preview.py.
// No outlines and no textures beyond the sprite's own three: SRP-batcher friendly and WebGL-safe.
Shader "Ochrebound/WorldLit"
{
    Properties
    {
        _MainTex("Diffuse", 2D) = "white" {}
        _MaskTex("Mask (R = sun term)", 2D) = "white" {}
        _NormalMap("Normal Map", 2D) = "bump" {}
        _Saturation("Saturation", Range(0, 1.5)) = 1
        _Contrast("Contrast", Range(0, 1.5)) = 1
        _Lift("Lift", Range(-0.5, 0.5)) = 0
        _Brightness("Brightness", Range(0, 2)) = 1
        _HazeColor("Haze colour", Color) = (0.95, 0.87, 0.76, 1)
        _Haze("Haze", Range(0, 1)) = 0
        _MistColor("Mist colour", Color) = (0.95, 0.87, 0.76, 1)
        _Mist("Mist", Range(0, 1)) = 0
        _MistTop("Mist top (world y)", Float) = 2
        _MistBottom("Mist bottom (world y)", Float) = 0

        [HideInInspector] _Color("Tint", Color) = (1,1,1,1)
        [HideInInspector] _RendererColor("RendererColor", Color) = (1,1,1,1)
        [HideInInspector] _AlphaTex("External Alpha", 2D) = "white" {}
        [HideInInspector] _EnableExternalAlpha("Enable External Alpha", Float) = 0
    }

    SubShader
    {
        Tags {"Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        Pass
        {
            Tags { "LightMode" = "Universal2D" }

            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"
            #pragma vertex LitVertex
            #pragma fragment LitFragment
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/ShapeLightShared.hlsl"
            #pragma multi_compile_instancing
            #pragma multi_compile _ DEBUG_DISPLAY

            struct Attributes
            {
                COMMON_2D_INPUTS
                half4 color : COLOR;
            };

            struct Varyings
            {
                COMMON_2D_LIT_OUTPUTS
                half4 color : COLOR;
                float worldY : TEXCOORD6;
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Lit2DCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color, _HazeColor, _MistColor;
                half _Saturation, _Contrast, _Lift, _Brightness, _Haze, _Mist;
                float _MistTop, _MistBottom;
            CBUFFER_END

            Varyings LitVertex(Attributes input)
            {
                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);
                Varyings o = CommonLitVertex(input);
                o.color = input.color * _Color * unity_SpriteColor;
                o.worldY = TransformObjectToWorld(input.positionOS).y;
                return o;
            }

            half3 ToDisplay(half3 c)
            {
                c = max(c, 0);
                return lerp(1.055 * pow(c, 1.0 / 2.4) - 0.055, c * 12.92, step(c, 0.0031308));
            }
            half3 ToLinear(half3 c)
            {
                c = saturate(c);
                return lerp(pow((c + 0.055) / 1.055, 2.4), c / 12.92, step(c, 0.04045));
            }

            half4 LitFragment(Varyings input) : SV_Target
            {
                half4 lit = CommonLitFragment(input, input.color);
                half3 c = ToDisplay(lit.rgb);
                half l = dot(c, half3(0.299, 0.587, 0.114));
                c = lerp(l.xxx, c, _Saturation);
                c = (c - 0.5) * _Contrast + 0.5 + _Lift;
                c *= _Brightness;
                c = lerp(c, _HazeColor.rgb, _Haze);
                half m = _Mist * saturate((_MistTop - input.worldY) / max(0.001, _MistTop - _MistBottom));
                c = lerp(c, _MistColor.rgb, m * m * (3.0 - 2.0 * m));
                return half4(ToLinear(c), lit.a);
            }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode" = "NormalsRendering"}
            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"
            #pragma vertex NormalsRenderingVertex
            #pragma fragment NormalsRenderingFragment
            #pragma multi_compile_instancing

            struct Attributes
            {
                COMMON_2D_NORMALS_INPUTS
                float4 color : COLOR;
            };

            struct Varyings
            {
                COMMON_2D_NORMALS_OUTPUTS
                half4 color : COLOR;
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Normals2DCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color, _HazeColor, _MistColor;
                half _Saturation, _Contrast, _Lift, _Brightness, _Haze, _Mist;
                float _MistTop, _MistBottom;
            CBUFFER_END

            Varyings NormalsRenderingVertex(Attributes input)
            {
                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);
                Varyings o = CommonNormalsVertex(input);
                o.color = input.color * _Color * unity_SpriteColor;
                return o;
            }

            half4 NormalsRenderingFragment(Varyings input) : SV_Target
            {
                SetUpSpriteInstanceProperties();
                return CommonNormalsFragment(input, input.color);
            }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" "Queue"="Transparent" "RenderType"="Transparent"}
            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"
            #pragma vertex UnlitVertex
            #pragma fragment UnlitFragment

            struct Attributes
            {
                COMMON_2D_INPUTS
                half4 color : COLOR;
            };

            struct Varyings
            {
                COMMON_2D_OUTPUTS
                half4 color : COLOR;
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/2DCommon.hlsl"
            #pragma multi_compile_instancing
            #pragma multi_compile _ DEBUG_DISPLAY

            CBUFFER_START(UnityPerMaterial)
                half4 _Color, _HazeColor, _MistColor;
                half _Saturation, _Contrast, _Lift, _Brightness, _Haze, _Mist;
                float _MistTop, _MistBottom;
            CBUFFER_END

            Varyings UnlitVertex(Attributes input)
            {
                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);
                Varyings o = CommonUnlitVertex(input);
                o.color = input.color * _Color * unity_SpriteColor;
                return o;
            }

            half4 UnlitFragment(Varyings input) : SV_Target
            {
                return CommonUnlitFragment(input, input.color);
            }
            ENDHLSL
        }
    }
}
