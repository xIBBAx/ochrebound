// Cloth, leaves and smoke that move without being redrawn (Hero Frame): the painting's own pixels are displaced inside
// a band of the sprite (uv.y from _BandFrom to _BandTo, either way round), by a travelling wave: sails billow above the
// hull, the awning's scalloped edge flutters, the jasmine's hanging ends stir, smoke curls upward (_Rise). URP 2D
// Sprite-Lit underneath, so the scene's lights reach it like every other sprite. WebGL-safe.
Shader "Ochrebound/SpriteLitRipple"
{
    Properties
    {
        _MainTex("Diffuse", 2D) = "white" {}
        _MaskTex("Mask", 2D) = "white" {}
        _NormalMap("Normal Map", 2D) = "bump" {}
        _Amp("Amplitude (uv)", Float) = 0.006
        _Freq("Waves across the band", Float) = 3
        _Speed("Speed", Float) = 1.2
        _BandFrom("Band from (uv.y, no motion)", Float) = 0.3
        _BandTo("Band to (uv.y, full motion)", Float) = 1
        _Rise("Rising (smoke)", Float) = 0
        [HideInInspector] _Color("Tint", Color) = (1,1,1,1)
        [HideInInspector] _RendererColor("RendererColor", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags {"Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Cull Off ZWrite Off
        Pass
        {
            Tags { "LightMode" = "Universal2D" }
            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"
            #pragma vertex LitVertex
            #pragma fragment LitFragment
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/ShapeLightShared.hlsl"
            #pragma multi_compile_instancing
            struct Attributes { COMMON_2D_INPUTS half4 color : COLOR; };
            struct Varyings { COMMON_2D_LIT_OUTPUTS half4 color : COLOR; };
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Lit2DCommon.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color; float _Amp, _Freq, _Speed, _BandFrom, _BandTo, _Rise;
            CBUFFER_END
            Varyings LitVertex(Attributes input)
            {
                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);
                Varyings o = CommonLitVertex(input);
                o.color = input.color * _Color * unity_SpriteColor;
                return o;
            }
            half4 LitFragment(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                float w = smoothstep(_BandFrom, _BandTo, uv.y);
                float t = _Time.y * _Speed;
                float travel = _Rise > 0.5 ? (uv.y * _Freq - t) : (uv.x * _Freq * 0.7 + uv.y * _Freq * 0.5 - t);
                float wave = sin(travel * 6.2832) * 0.65 + sin(travel * 6.2832 * 2.13 + 1.7) * 0.35;
                uv.x += _Amp * w * wave;
                uv.y += _Amp * 0.35 * w * sin(travel * 6.2832 * 0.77 + 0.6) * (1.0 - _Rise);
                input.uv = uv;
                return CommonLitFragment(input, input.color);
            }
            ENDHLSL
        }
    }
}
