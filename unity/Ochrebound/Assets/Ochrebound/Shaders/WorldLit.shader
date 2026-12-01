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
        [HideInInspector] _Premul("Premultiplied (cut-outs: edge-bled, premultiplied in linear light)", Float) = 0
        [HideInInspector] _SrcBlend("Src blend", Float) = 5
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
        _CloudShadow("Dappled cloud shadow (0 = none)", Range(0, 0.3)) = 0
        _Warp("Heat haze (uv shimmer, 0 = none)", Range(0, 0.02)) = 0
        _WarpRect("Heat haze rect (uv min xy, max xy)", Vector) = (0, 0, 1, 1)
        // set per parallax plane at runtime (ParallaxLayer): x, y = the plane's factor, z = how much of the cloud
        // shadow the distance's haze takes away (0 near .. 1 none)
        [HideInInspector] _ParallaxF("Parallax plane (factor xy, cloud-shadow fade z)", Vector) = (0, 0, 0, 0)

        [HideInInspector] _Color("Tint", Color) = (1,1,1,1)
        [HideInInspector] _RendererColor("RendererColor", Color) = (1,1,1,1)
        [HideInInspector] _AlphaTex("External Alpha", 2D) = "white" {}
        [HideInInspector] _EnableExternalAlpha("Enable External Alpha", Float) = 0
    }

    SubShader
    {
        Tags {"Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Blend [_SrcBlend] OneMinusSrcAlpha, One OneMinusSrcAlpha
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
                float4 worldXY : TEXCOORD6;     // xy: world; zw: the fragment's place on its own parallax plane
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Lit2DCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color, _HazeColor, _MistColor;
                half _Saturation, _Contrast, _Lift, _Brightness, _Haze, _Mist;
                float _MistTop, _MistBottom;
                half _CloudShadow; float _Warp; float4 _WarpRect; float4 _ParallaxF;
             float _Premul; CBUFFER_END
            float _OchreCloudCut;   // global, not per material: the tier's share of the cloud shadows (0 = all, 1 = none; OchreShadowSystem)
            half4 _OchreHazeColor;  // global from SceneLighting: shifts distant haze & valley mist with Hour of the Quarter
            half _OchreHazeShift;   // 0 in authored Golden Afternoon (exact default), >0 in Morning / Dusk / Overcast

            Varyings LitVertex(Attributes input)
            {
                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);
                Varyings o = CommonLitVertex(input);
                o.color = input.color * _Color * unity_SpriteColor; o.color.rgb *= lerp(1.0, o.color.a, _Premul);
                // the plane's own coordinates: world minus the parallax the plane has travelled with the camera. A
                // cloud's shadow drawn in plain world space stood still while a far plane slid under it, so walking
                // swept dark blotches across the hills and the far city at street speed (owner, 24 Nov: "when walking
                // ahead the background ... burn/blur"); in plane space it rides with the hills it falls on
                float2 w = TransformObjectToWorld(input.positionOS).xy;
                o.worldXY = float4(w, w - _ParallaxF.xy * _WorldSpaceCameraPos.xy);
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

            // the world's slow sky (GlobalWindField): _OchreCloud = (scale per metre, drift x, drift y, clock);
            // _OchreCloudTex is a soft tileable noise (two octaves sampled here make the dapple)
            float4 _OchreCloud;
            TEXTURE2D(_OchreCloudTex); SAMPLER(sampler_OchreCloudTex);

            float2 Hash22(float2 p)
            {
                p = float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3)));
                return frac(sin(p) * 43758.5453);
            }
            // heat over a fire: Voronoi cells rising and churning; the offset is the vector to the nearest moving
            // feature, so the shimmer has the cellular wobble of hot air rather than a sine ripple
            float2 HeatOffset(float2 uv, float t)
            {
                float2 p = uv * float2(26.0, 18.0) + float2(0.0, -t * 1.6);
                float2 i = floor(p), f = frac(p);
                float best = 8.0; float2 vec = 0;
                [unroll] for (int y = -1; y <= 1; y++)
                [unroll] for (int x = -1; x <= 1; x++)
                {
                    float2 g = float2(x, y);
                    float2 o = Hash22(i + g);
                    o = 0.5 + 0.5 * sin(t * 2.3 + 6.2831 * o);
                    float2 r = g + o - f;
                    float d = dot(r, r);
                    if (d < best) { best = d; vec = r; }
                }
                return vec;
            }

            half4 LitFragment(Varyings input) : SV_Target
            {
                if (_Warp > 0.0)
                {
                    float2 q = (input.uv - _WarpRect.xy) / max(_WarpRect.zw - _WarpRect.xy, 1e-5);
                    float edge = smoothstep(0.0, 0.25, q.x) * smoothstep(1.0, 0.75, q.x) * smoothstep(0.0, 0.2, q.y) * smoothstep(1.0, 0.55, q.y);
                    input.uv += HeatOffset(q, _OchreCloud.w) * _Warp * edge * (0.55 + 0.45 * q.y);
                }
                half4 lit = CommonLitFragment(input, input.color);
                if (_Premul > 0.5) lit.rgb /= max(lit.a, 1e-3);          // grade the colour, not colour x coverage
                half3 c = ToDisplay(lit.rgb);
                half l = dot(c, half3(0.299, 0.587, 0.114));
                c = lerp(l.xxx, c, _Saturation);
                c = (c - 0.5) * _Contrast + 0.5 + _Lift;
                c *= _Brightness;
                half3 hazeCol = lerp(_HazeColor.rgb, _OchreHazeColor.rgb, _OchreHazeShift);
                c = lerp(c, hazeCol, _Haze);
                if (_CloudShadow > 0.0)
                {   // a cloud's shadow drifting over sunlit stone: dims, then the sun comes back a touch brighter
                    float2 cp = input.worldXY.zw * _OchreCloud.x + _OchreCloud.yz * _OchreCloud.w;
                    half n = SAMPLE_TEXTURE2D(_OchreCloudTex, sampler_OchreCloudTex, cp).r * 0.65
                           + SAMPLE_TEXTURE2D(_OchreCloudTex, sampler_OchreCloudTex, cp * 2.3 + 0.37).r * 0.35;
                    half shade = smoothstep(0.42, 0.7, n);
                    c *= 1.0 + _CloudShadow * (1.0 - _OchreCloudCut) * (1.0 - _ParallaxF.z) * (0.3 - shade);   // distance's haze softens it; the tier's share (OchreShadowSystem)
                }
                half m = _Mist * saturate((_MistTop - input.worldXY.y) / max(0.001, _MistTop - _MistBottom));
                half3 mistCol = lerp(_MistColor.rgb, _OchreHazeColor.rgb, _OchreHazeShift * 0.85);
                c = lerp(c, mistCol, m * m * (3.0 - 2.0 * m));
                return half4(ToLinear(c) * (_Premul > 0.5 ? lit.a : 1.0), lit.a);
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
                half _CloudShadow; float _Warp; float4 _WarpRect; float4 _ParallaxF;
             float _Premul; CBUFFER_END

            Varyings NormalsRenderingVertex(Attributes input)
            {
                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);
                Varyings o = CommonNormalsVertex(input);
                o.color = input.color * _Color * unity_SpriteColor; o.color.rgb *= lerp(1.0, o.color.a, _Premul);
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
                half _CloudShadow; float _Warp; float4 _WarpRect; float4 _ParallaxF;
             float _Premul; CBUFFER_END

            Varyings UnlitVertex(Attributes input)
            {
                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);
                Varyings o = CommonUnlitVertex(input);
                o.color = input.color * _Color * unity_SpriteColor; o.color.rgb *= lerp(1.0, o.color.a, _Premul);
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
