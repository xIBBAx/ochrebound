// The thimbles' stitch (2 Dec 2026, owner: "a teleportation speed power ... as if the pixels of their body are
// deteriorating and then coming back"). A child's drawing cut into square cells (StitchPixels builds the mesh from the
// live sprite), drawn with the children's own paint: the same dyes as Sprite-Lit-Dye (formula copied verbatim) and the
// same 2D lights, so at rest the cells ARE the drawing and the swap to and from the sprite cannot be seen.
//   Out (_Stitch.y = 0): the drawing's resolution steps down (full, then blocks of a quarter, a half and a whole cell:
//   about 2, 4 and 8 px at 1080p), then the cells leave along the stitch, leading edge first, thinning as they go.
//   In  (_Stitch.y = 1): cells come in from behind along the stitch, leading edge first, settle into place as whole
//   blocks, and the resolution steps back up to the full drawing.
//   After (_Stitch.y = 2, a rapid press: 3 Dec 2026): the cells stay put at full resolution (they ARE the drawing) and
//   fade from opacity _Stitch.z, an afterimage where the child stood; never blocks. _StitchMove.w scales every mode's opacity (a cloud still on
//   its way when a rapid press comes fades out by it).
// Mesh: POSITION = the cell's corner (world), TEXCOORD0 = the corner's uv, TEXCOORD1 = (centre uv, centre world xy),
// TEXCOORD2 = (order along the stitch 0 = leading edge .. 1 = trailing, seed 0..1, corner in the cell 0/1, 0/1),
// TEXCOORD3 = the cell's uv step across it along its own x and y (du.xy, dv.xy).
Shader "Ochrebound/Stitch"
{
    Properties
    {
        _MainTex("Diffuse", 2D) = "white" {}
        _MaskTex("Mask", 2D) = "white" {}
        _NormalMap("Normal Map", 2D) = "bump" {}
        _ClassTex("Paint classes (R = class id)", 2D) = "black" {}
        [HideInInspector] _Color("Tint", Color) = (1,1,1,1)
    }

    HLSLINCLUDE
    // x: progress (0 .. ~1.15), y: 0 out / 1 in, z: out: the grain already shown when it began (0..1); in: 1 when this
    // arrival follows another stitch at once (chained presses: whole cells, no block grain, so they stay legible), w: cell size (m)
    float4 _Stitch;
    // xy: the stitch (world, from where they stood to where they stand), z: share of the way the leaving cells travel,
    // w: opacity scale (1 = as drawn)
    float4 _StitchMove;

    // the block count across a cell for a grain (0 = the full drawing: no blocks)
    float StitchBlocks(float grain) { return grain >= 0.75 ? 1.0 : grain >= 0.5 ? 2.0 : grain >= 0.25 ? 4.0 : 0.0; }

    // uv of a fragment: exact, or the centre of its block (n blocks across the cell)
    float2 StitchUv(float2 uv, float2 f, float4 cellUv, float4 duv, float n)
    {
        if (n < 0.5) return uv;
        float2 q = (floor(saturate(f) * n - 1e-4) + 0.5) / n - 0.5;
        return cellUv.xy + q.x * duv.xy + q.y * duv.zw;
    }

    void StitchCell(inout float3 positionOS, float4 c1, float4 c2, out half alpha, out float blocks)
    {
        float P = _Stitch.x, k = c2.x, seed = c2.y;
        float2 trav = _StitchMove.xy;
        float len = max(length(trav), 1e-4);
        float2 dir = trav / len, perp = float2(-dir.y, dir.x);
        float2 centre = c1.zw;
        float2 corner = positionOS.xy;
        float seed2 = frac(seed * 7.31 + 0.17), seed3 = frac(seed * 13.7 + 0.53);
        float grain, scale;
        float2 off;
        if (_Stitch.y > 1.5)
        {
            grain = 0.0; off = float2(0.0, 0.0); scale = 1.0;
            alpha = (half)(_Stitch.z * (1.0 - smoothstep(0.0, 1.0, P)));        // z: the afterimage's opacity at first
        }
        else if (_Stitch.y < 0.5)
        {
            grain = saturate(_Stitch.z + P / 0.34);
            float t0 = 0.34 + 0.4 * k + 0.1 * seed;             // the leading edge goes first, once all is blocks
            float q = saturate((P - t0) / 0.3);
            float e = q * q;                                    // gathering speed as it goes
            // a held breath before leaving: each cell trembles by a fraction of itself
            float shiver = saturate((P - 0.25) / 0.1) * (1.0 - q) * 0.3 * _Stitch.w;
            off = trav * _StitchMove.z * e
                + perp * (seed2 - 0.5) * (0.22 + 0.08 * len) * q
                + float2(sin(P * 61.0 + seed * 40.0), cos(P * 53.0 + seed * 29.0)) * shiver;
            scale = lerp(1.0, 0.42, q);
            alpha = (half)(1.0 - smoothstep(0.5, 1.0, q));
        }
        else
        {
            float t1 = 0.08 + 0.4 * k + 0.1 * seed;             // the leading edge arrives first
            float q = saturate((P - (t1 - 0.3)) / 0.3);
            float e = 1.0 - (1.0 - q) * (1.0 - q);              // easing into its place
            off = -trav * (1.0 - _StitchMove.z) * (1.0 - e)
                + perp * (seed3 - 0.5) * (0.22 + 0.08 * len) * (1.0 - e);
            scale = lerp(0.42, 1.0, e);
            alpha = (half)smoothstep(0.0, 0.35, q);
            grain = (1.0 - saturate(_Stitch.z)) * (1.0 - saturate((P - 0.62) / 0.33));
        }
        alpha *= (half)saturate(_StitchMove.w);
        float2 c = centre + off;
        positionOS.xy = c + (corner - centre) * scale;
        blocks = StitchBlocks(grain);
    }
    ENDHLSL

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

            struct Attributes
            {
                COMMON_2D_INPUTS
                half4 color        : COLOR;
                float4 cell        : TEXCOORD1;
                float4 order       : TEXCOORD2;
                float4 duv         : TEXCOORD3;
            };

            struct Varyings
            {
                COMMON_2D_LIT_OUTPUTS
                half4 color        : COLOR;
                float4 cellUv      : TEXCOORD2;   // xy: the cell's centre uv, zw: the fragment's place in the cell (0..1)
                float4 duv         : TEXCOORD3;
                float blocks       : TEXCOORD4;
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Lit2DCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
            CBUFFER_END

            Varyings LitVertex(Attributes input)
            {
                half a; float n;
                StitchCell(input.positionOS, input.cell, input.order, a, n);
                Varyings o = CommonLitVertex(input);
                o.color = input.color * _Color;
                o.color.a *= a;
                o.cellUv = float4(input.cell.xy, input.order.zw);
                o.duv = input.duv;
                o.blocks = n;
                return o;
            }

            // Sprite-Lit-Dye's wardrobe, unchanged (tools/qa/dye_check.py checks the formula there)
            TEXTURE2D(_ClassTex); SAMPLER(sampler_ClassTex);
            float4 _DyeClass;
            half4 _DyeRatio0, _DyeRatio1, _DyeRatio2;
            half4 _DyeInk;
            float4 _DyeTexel;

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
                if (dot(_DyeClass, float4(1, 1, 1, 1)) < 0.5) return c;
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

            half4 LitFragment(Varyings input) : SV_Target
            {
                input.uv = StitchUv(input.uv, input.cellUv.zw, input.cellUv, input.duv, input.blocks);
                half4 main = input.color * SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                main.rgb = ApplyDye(main.rgb, input.uv, input.color.rgb);
                const half4 mask = SAMPLE_TEXTURE2D(_MaskTex, sampler_MaskTex, input.uv);
                const half3 normalTS = UnpackNormal(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, input.uv));
                SurfaceData2D surfaceData;
                InputData2D inputData;
                InitializeSurfaceData(main.rgb, main.a, mask, normalTS, surfaceData);
                InitializeInputData(input.uv, input.lightingUV, inputData);
                return CombinedShapeLightShared(surfaceData, inputData);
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

            struct Attributes
            {
                COMMON_2D_NORMALS_INPUTS
                float4 color        : COLOR;
                float4 cell         : TEXCOORD1;
                float4 order        : TEXCOORD2;
                float4 duv          : TEXCOORD3;
            };

            struct Varyings
            {
                COMMON_2D_NORMALS_OUTPUTS
                half4   color           : COLOR;
                float4 cellUv           : TEXCOORD4;
                float4 duv              : TEXCOORD5;
                float blocks            : TEXCOORD6;
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Normals2DCommon.hlsl"

            CBUFFER_START( UnityPerMaterial )
                half4 _Color;
            CBUFFER_END

            Varyings NormalsRenderingVertex(Attributes input)
            {
                half a; float n;
                StitchCell(input.positionOS, input.cell, input.order, a, n);
                Varyings o = CommonNormalsVertex(input);
                o.color = input.color * _Color;
                o.color.a *= a;
                o.cellUv = float4(input.cell.xy, input.order.zw);
                o.duv = input.duv;
                o.blocks = n;
                return o;
            }

            half4 NormalsRenderingFragment(Varyings input) : SV_Target
            {
                input.uv = StitchUv(input.uv, input.cellUv.zw, input.cellUv, input.duv, input.blocks);
                return CommonNormalsFragment(input, input.color);
            }
            ENDHLSL
        }
    }
}
