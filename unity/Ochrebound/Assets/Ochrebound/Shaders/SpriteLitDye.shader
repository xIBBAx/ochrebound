Shader "Ochrebound/Sprite-Lit-Dye"
{
    Properties
    {
        _MainTex("Diffuse", 2D) = "white" {}
        _MaskTex("Mask", 2D) = "white" {}
        _NormalMap("Normal Map", 2D) = "bump" {}
        _ClassTex("Paint classes (R = class id)", 2D) = "black" {}
        [MaterialToggle] _ZWrite("ZWrite", Float) = 0

        // Legacy properties. They're here so that materials using this shader can gracefully fallback to the legacy sprite shader.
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
        ZWrite [_ZWrite]

        Pass
        {
            Tags { "LightMode" = "Universal2D" }

            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

            #pragma vertex LitVertex
            #pragma fragment LitFragment

            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/ShapeLightShared.hlsl"

            // GPU Instancing
            #pragma multi_compile_instancing
            #pragma multi_compile _ DEBUG_DISPLAY
            #pragma multi_compile _ SKINNED_SPRITE

            struct Attributes
            {
                COMMON_2D_INPUTS
                half4 color        : COLOR;
                UNITY_SKINNED_VERTEX_INPUTS
            };

            struct Varyings
            {
                COMMON_2D_LIT_OUTPUTS
                half4 color        : COLOR;
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Lit2DCommon.hlsl"
            #include "Assets/Ochrebound/Shaders/OchreOrbit.hlsl"
            #include "Assets/Ochrebound/Shaders/NightVision.hlsl"   // _OchreNight and the moonlit eye

            // NOTE: Do not ifdef the properties here as SRP batcher can not handle different layouts.
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
            CBUFFER_END

            Varyings LitVertex(Attributes input)
            {
                UNITY_SKINNED_VERTEX_COMPUTE(input);
                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);

                Varyings o = CommonLitVertex(input);
                o.color = input.color * _Color * unity_SpriteColor;

                return o;
            }


            // Ochrebound wardrobe: re-dye up to three paint classes (scarf, tunic, coat...) before lighting.
            // Value transfer: the gouache under the line keeps its painted values (and a share, beta, of its painted hue
            // variation) but takes the dye's real colour, so a red scarf dyed indigo is indigo, not a dark red. A plain
            // per-channel multiply cannot do that: a red cloth has almost no blue to scale up.
            // paint.py composited c = p*(1-k) + ink*k, so with W = (dye - beta*class) / Y(class) the dyed colour is
            //     c' = W * (Y(c) - Y(ink)*k) + beta * (c - ink*k) + ink*k        (exact, no division; the line stays ink)
            // _ClassTex: R = class id (point sampled), G = ink coverage k. Four taps over the bilinear footprint give the
            // dye boundary the same soft edge the colour texture has, so dyed garments never shimmer in motion.
            // tools/qa/dye_check.py runs this same formula on every drawing for every dye.
            TEXTURE2D(_ClassTex); SAMPLER(sampler_ClassTex);
            float4 _DyeClass;                    // class ids for slots x, y, z (0 = unused)
            half4 _DyeRatio0, _DyeRatio1, _DyeRatio2;   // W per slot (rgb)
            half4 _DyeInk;                       // rgb: the line colour (linear); a: beta, the painted variation kept
            float4 _DyeTexel;                    // 1 / class page size

            half3 DyeTap(half2 s, half3 c, half yc, half3 inkC, half yi)
            {
                half id = round(s.r * 255.0);
                half3 w;
                if (id < 0.5) return c;
                if (abs(id - _DyeClass.x) < 0.5) w = _DyeRatio0.rgb;
                else if (abs(id - _DyeClass.y) < 0.5) w = _DyeRatio1.rgb;
                else if (abs(id - _DyeClass.z) < 0.5) w = _DyeRatio2.rgb;
                else return c;
                half k = s.g;
                return max(w * (yc - yi * k) + _DyeInk.a * (c - inkC * k) + inkC * k, 0);
            }

            half3 ApplyDye(half3 c, float2 uv, half3 tint)
            {
                if (dot(_DyeClass, float4(1, 1, 1, 1)) < 0.5) return c;          // nothing dyed: no taps
                const half3 lum = half3(0.2126, 0.7152, 0.0722);
                half3 inkC = tint * _DyeInk.rgb;
                half yi = dot(inkC, lum), yc = dot(c, lum);
                float2 o = _DyeTexel.xy * 0.5;
                half3 acc = DyeTap(SAMPLE_TEXTURE2D(_ClassTex, sampler_ClassTex, uv + float2(-o.x, -o.y)).rg, c, yc, inkC, yi);
                acc += DyeTap(SAMPLE_TEXTURE2D(_ClassTex, sampler_ClassTex, uv + float2( o.x, -o.y)).rg, c, yc, inkC, yi);
                acc += DyeTap(SAMPLE_TEXTURE2D(_ClassTex, sampler_ClassTex, uv + float2(-o.x,  o.y)).rg, c, yc, inkC, yi);
                acc += DyeTap(SAMPLE_TEXTURE2D(_ClassTex, sampler_ClassTex, uv + float2( o.x,  o.y)).rg, c, yc, inkC, yi);
                return acc * 0.25;
            }
            half3 DyeToDisplay(half3 c) { c = max(c, 0); return lerp(1.055 * pow(c, 1.0 / 2.4) - 0.055, c * 12.92, step(c, 0.0031308)); }
            half3 DyeToLinear(half3 c) { c = saturate(c); return lerp(pow((c + 0.055) / 1.055, 2.4), c / 12.92, step(c, 0.04045)); }
            half4 LitFragment(Varyings input) : SV_Target
            {
                input.lightingUV = OchreLightUV(input.lightingUV, input.positionCS);
                half4 main = input.color * SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                main.rgb = ApplyDye(main.rgb, input.uv, input.color.rgb);
                const half4 mask = SAMPLE_TEXTURE2D(_MaskTex, sampler_MaskTex, input.uv);
                const half3 normalTS = UnpackNormal(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, input.uv));
                SurfaceData2D surfaceData;
                InputData2D inputData;
                InitializeSurfaceData(main.rgb, main.a, mask, normalTS, surfaceData);
                InitializeInputData(input.uv, input.lightingUV, inputData);
                half4 lit = CombinedShapeLightShared(surfaceData, inputData);
                // Luminous nocturnal readability on Ishia & Kai (works cleanly on BOTH Painterly High and Eco):
                // preserves Ishia's crimson scarf & teal tunic and Kai's deep-indigo coat while adding a subtle crisp
                // silver-blue moonlit rim along their top-right silhouette facing the crescent moon. Exact 0 by day.
                if (_OchreNight > 0.0)
                {
                    half3 d = DyeToDisplay(lit.rgb);
                    d = lerp(d, OchreNightVision(d, input.lightingUV), 0.32);
                    float2 rOff = float2(max(length(ddx(input.uv)), 1.5e-4), max(length(ddy(input.uv)), 1.5e-4)) * 2.1;
                    half aMoon = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv + float2(rOff.x * 0.65, rOff.y * 0.85)).a;
                    half rim = saturate(main.a - aMoon);
                    d += half3(0.62, 0.74, 0.98) * (rim * 0.34 * _OchreNight);
                    lit.rgb = DyeToLinear(d);
                }
                return lit;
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

            // GPU Instancing
            #pragma multi_compile_instancing
            #pragma multi_compile _ SKINNED_SPRITE

            struct Attributes
            {
                COMMON_2D_NORMALS_INPUTS
                float4 color        : COLOR;
                UNITY_SKINNED_VERTEX_INPUTS
            };

            struct Varyings
            {
                COMMON_2D_NORMALS_OUTPUTS
                half4   color           : COLOR;
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Normals2DCommon.hlsl"

            // NOTE: Do not ifdef the properties here as SRP batcher can not handle different layouts.
            CBUFFER_START( UnityPerMaterial )
                half4 _Color;
            CBUFFER_END

            Varyings NormalsRenderingVertex(Attributes input)
            {
                UNITY_SKINNED_VERTEX_COMPUTE(input);
                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);

                Varyings o = CommonNormalsVertex(input);
                o.color = input.color * _Color * unity_SpriteColor;

                return o;
            }

            half4 NormalsRenderingFragment(Varyings input) : SV_Target
            {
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
                UNITY_SKINNED_VERTEX_INPUTS
            };

            struct Varyings
            {
                COMMON_2D_OUTPUTS
                half4 color : COLOR;
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/2DCommon.hlsl"
          
            // GPU Instancing
            #pragma multi_compile_instancing
            #pragma multi_compile _ DEBUG_DISPLAY SKINNED_SPRITE

            // NOTE: Do not ifdef the properties here as SRP batcher can not handle different layouts.
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
            CBUFFER_END

            Varyings UnlitVertex(Attributes input)
            {
                UNITY_SKINNED_VERTEX_COMPUTE(input);
                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);

                Varyings o = CommonUnlitVertex(input);
                o.color = input.color *_Color * unity_SpriteColor;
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
