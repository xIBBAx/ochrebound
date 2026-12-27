// Cloth, leaves and smoke that move without being redrawn (Hero Frame): the painting's own pixels are displaced inside
// a band of the sprite (uv.y from _BandFrom to _BandTo, either way round), by a travelling wave: sails billow above the
// hull, the awning's scalloped edge flutters, the jasmine's hanging ends stir, smoke curls upward (_Rise). URP 2D
// Sprite-Lit underneath, so the scene's lights reach it like every other sprite. WebGL-safe.
Shader "Ochrebound/SpriteLitRipple"
{
    Properties
    {
        [HideInInspector] _Premul("Premultiplied (cut-outs: edge-bled, premultiplied in linear light)", Float) = 0
        [HideInInspector] _SrcBlend("Src blend", Float) = 5
        _MainTex("Diffuse", 2D) = "white" {}
        _MaskTex("Mask", 2D) = "white" {}
        _NormalMap("Normal Map", 2D) = "bump" {}
        _Amp("Amplitude (uv)", Float) = 0.006
        _Freq("Waves across the band", Float) = 3
        _Speed("Speed", Float) = 1.2
        _BandFrom("Band from (uv.y, no motion)", Float) = 0.3
        _BandTo("Band to (uv.y, full motion)", Float) = 1
        _BandAxis("Band along (0 = height, 1 = width: a pennant from its pole)", Float) = 0
        _Rise("Rising (smoke)", Float) = 0
        [HideInInspector] _Color("Tint", Color) = (1,1,1,1)
        [HideInInspector] _RendererColor("RendererColor", Color) = (1,1,1,1)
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
            #pragma multi_compile_instancing
            struct Attributes { COMMON_2D_INPUTS half4 color : COLOR; };
            struct Varyings { COMMON_2D_LIT_OUTPUTS half4 color : COLOR; float gust : TEXCOORD7; };
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Lit2DCommon.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color; float _Amp, _Freq, _Speed, _BandFrom, _BandTo, _Rise; float _BandAxis;
             float _Premul; CBUFFER_END
            static float _Anchor = 0, _Sway = 0, _Bend = 1, _Flutter = 0;   // (WindSway.hlsl's sway inputs; unused here)
            #include "Assets/Ochrebound/Shaders/OchreOrbit.hlsl"
            #include "Assets/Ochrebound/Shaders/NightVision.hlsl"   // the moonlight's colour drain (awnings, vines, smoke)
            #include "Assets/Ochrebound/Shaders/WindSway.hlsl"   // _OchreWind (clock z) and the street's travelling gusts
            Varyings LitVertex(Attributes input)
            {
                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);
                Varyings o = CommonLitVertex(input);
                o.color = input.color * _Color * unity_SpriteColor; o.color.rgb *= lerp(1.0, o.color.a, _Premul);
                o.gust = OchreGustAt(TransformObjectToWorld(input.positionOS).x).x;   // a gust arriving swells the ripple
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
                input.lightingUV = OchreLightUV(input.lightingUV, input.positionCS);
                float2 uv = input.uv;
                float w = smoothstep(_BandFrom, _BandTo, lerp(uv.y, uv.x, _BandAxis));
                float t = _OchreWind.z * _Speed;
                float travel = _Rise > 0.5 ? (uv.y * _Freq - t) : (uv.x * _Freq * 0.7 + uv.y * _Freq * 0.5 - t);
                float wave = sin(travel * 6.2832) * 0.65 + sin(travel * 6.2832 * 2.13 + 1.7) * 0.35;
                float calmK = saturate(abs(input.gust) * 3.0);
                float a = _Amp * calmK * (0.55 + 0.45 * clamp(input.gust, 0.0, 2.5));
                uv.x += a * w * wave + _Rise * a * 0.6 * w * (input.gust - 1.0);              // smoke leans downwind in a gust
                uv.y += a * 0.35 * w * sin(travel * 6.2832 * 0.77 + 0.6) * (1.0 - _Rise);
                input.uv = uv;
                half4 o = CommonLitFragment(input, input.color);
                // apply OchreNightVision in un-premultiplied display space (matching WorldLit) so awnings and cloth never
                // crush or darken relative to the painted masonry behind them; 0 by day = exact identity
                if (_OchreNight > 0.0)
                {
                    half3 lin = _Premul > 0.5 ? o.rgb / max(o.a, 1e-3) : o.rgb;
                    half3 disp = OchreNightVision(ToDisplay(lin), input.lightingUV);
                    // smoke at night (round 4): the pale daylight plume stood out over the dark town like a lamp; at night it is a
                    // thinner, moonlit grey (0 by day: exactly as before)
                    if (_Rise > 0.5)
                    {
                        disp *= lerp(half3(1.0, 1.0, 1.0), half3(0.36, 0.40, 0.47), _OchreNight);
                        o.a *= lerp(1.0, 0.8, _OchreNight);
                    }
                    o.rgb = ToLinear(disp) * (_Premul > 0.5 ? o.a : 1.0);
                }
                return o;
            }
            ENDHLSL
        }
    }
}
