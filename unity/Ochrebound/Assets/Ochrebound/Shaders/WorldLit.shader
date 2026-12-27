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
        // the painted recesses (FacadeDepth sets these per plate; black = a wall everywhere, nothing moves)
        _ReliefTex("Facade relief (R depth, G place, B thin, A back plane)", 2D) = "black" {}
        [HideInInspector] _ReliefRect("Relief crop in plate uv (x0, y0, x1, y1)", Vector) = (0, 0, 0, 0)
        [HideInInspector] _ReliefUvPerM("Relief: plate uv per metre (xy), rmax metres (z)", Vector) = (0, 0, 0, 0)
        [HideInInspector] _ReliefStone("Relief: the frames' stone, linear rgb", Vector) = (0.6, 0.5, 0.4, 0)
        // the texture's own mip bias where the graphics API has no sampler bias (WebGL, GLES: ParallaxLayer sets it)
        [HideInInspector] _OpaquePlate("Verified source plane", Float) = 0
        [HideInInspector] _BackdropCover("Occluding plane (0 none, 1 press, 2 town, 3 ridge)", Float) = 0
        [HideInInspector] _MipBiasGL("Mip bias applied by gradient on GL (WebGL)", Float) = 0
        [HideInInspector] _ZWrite("Depth write (the standing street only, MenuStreet)", Float) = 0
        // Night of the Basin: the plate's own paint with the daylight sky painted inside its trees and ironwork taken out
        // (tools/art/night_sky_cut.py; NightOfTheBasin binds it per plate): up to three boxes of the plate (uv x0, y0, x1, y1)
        // and where each sits in the atlas. Swapped in by the night's weight only; by day nothing reads it
        [HideInInspector] _NightTex("Night paint atlas (the daylight sky cut)", 2D) = "black" {}
        [HideInInspector] _NightCut0("Night cut 0 (plate uv)", Vector) = (0, 0, 0, 0)
        [HideInInspector] _NightCut1("Night cut 1 (plate uv)", Vector) = (0, 0, 0, 0)
        [HideInInspector] _NightCut2("Night cut 2 (plate uv)", Vector) = (0, 0, 0, 0)
        [HideInInspector] _NightAt0("Night cut 0 (atlas uv)", Vector) = (0, 0, 0, 0)
        [HideInInspector] _NightAt1("Night cut 1 (atlas uv)", Vector) = (0, 0, 0, 0)
        [HideInInspector] _NightAt2("Night cut 2 (atlas uv)", Vector) = (0, 0, 0, 0)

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
            ZWrite [_ZWrite]

            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"
            #pragma vertex LitVertex
            #pragma fragment LitFragment
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/ShapeLightShared.hlsl"
            #pragma multi_compile_instancing
            #pragma shader_feature_local _ OCHRE_STAND          // the street as it is built (OchreStand.hlsl): the same paint, light and air on things that stand
            #pragma multi_compile _ DEBUG_DISPLAY

            struct Attributes
            {
                COMMON_2D_INPUTS
                half4 color : COLOR;
            #if defined(OCHRE_STAND)
                float4 stand : TEXCOORD1;       // how it comes to its place: dx, dy, stir, phase, over eight
            #endif
            };

            struct Varyings
            {
                COMMON_2D_LIT_OUTPUTS
                half4 color : COLOR;
                float4 worldXY : TEXCOORD6;     // xy: world; zw: the fragment's place on its own parallax plane
            #if defined(OCHRE_STAND)
                half4 local : TEXCOORD4;        // the paint round about it (linear), and the shade it stands in
                float3 stood : TEXCOORD5;       // where it stands now: the street's shadows are asked for there (OchreStreetShade.hlsl), and the morning's mist (MenuMist.hlsl)
            #endif
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Lit2DCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color, _HazeColor, _MistColor;
                half _Saturation, _Contrast, _Lift, _Brightness, _Haze, _Mist;
                float _MistTop, _MistBottom;
                half _CloudShadow; float _Warp; float4 _WarpRect; float4 _ParallaxF;
                float4 _ReliefRect, _ReliefUvPerM, _ReliefStone; float _MipBiasGL, _BackdropCover, _OpaquePlate;
                float4 _NightCut0, _NightCut1, _NightCut2, _NightAt0, _NightAt1, _NightAt2;
             float _Premul; CBUFFER_END
            float4 _OchreRidge, _OchreTown, _OchrePress;   // interiors checked at build time, in world metres
            float _OchreCloudCut;   // global, not per material: the tier's share of the cloud shadows (0 = all, 1 = none; OchreShadowSystem)
            half4 _OchreHazeColor;  // global from SceneLighting: shifts distant haze & valley mist with Hour of the Quarter
            half _OchreHazeShift;   // 0 in authored Golden Afternoon (exact default), >0 in Morning / Dusk / Overcast
            // Shader-local architectural relief & localized Forge/Oven heat shimmer (Dec 2026: zero URP 2D Normal RT pre-pass)
            half _OchreReliefScale; // 0 on Eco, 0.65 Laptop Cool, 0.85 Balanced, 1.0 Painterly High (PerformanceGovernor)
            half _OchreHeatScale;   // 0 on Eco / Reduced Motion, 1 otherwise
            half _OchreDelit;       // the night delit's strength by tier: 0 Eco, 0.65 Laptop Cool, 0.85 Balanced, 1 Painterly High
            half _OchreLightning;   // NightStorm distant sheet lightning pulse (0..1; 0 by day)
            half4 _OchreSunColor;
            float4 _OchreHearth0;                                      // the Door's warmth: xy = world pos, z = radius, w = intensity
            half4 _OchreHearthCol0;                                    // (the forge's and oven's fires and the sun's direction: RevealedFace.hlsl)
            float4 _OchreHeat0, _OchreHeat1;                           // xy = centre above fire, z = half-width, w = half-height
            #include "Assets/Ochrebound/Shaders/OchreOrbit.hlsl"
            #include "Assets/Ochrebound/Shaders/FacadeRelief.hlsl"
            #if defined(OCHRE_STAND)
            #include "Assets/Ochrebound/Shaders/OchreStand.hlsl"
            #include "Assets/Ochrebound/Shaders/OchreStreetShade.hlsl"
            #define _StandUv _ReliefRect                               // where a corner's paint is: scale and offset from its rest on a plate; x 0, its own place on the sheet of made paint
            #endif
            float _OchreTitleFocus;
            #include "Assets/Ochrebound/Shaders/NightVision.hlsl"   // _OchreNight and the moonlight's colour drain
            #include "Assets/Ochrebound/Shaders/NightAir.hlsl"      // at night the air is the night sky's own colour

            TEXTURE2D(_NightTex); SAMPLER(sampler_NightTex);
            // Night of the Basin, round 6: is this pixel inside one of the plate's night cuts? Returns the night's weight there
            // (0 outside, and always 0 by day), the atlas uv, the atlas uv per plate uv, and how far in from the box's edge
            // (0 at the edge .. 1 a twentieth of the box in), so the stone relief can step aside without a seam
            half NightCutLocate(float2 uv, out float2 at, out float2 scale, out half inner)
            {
                at = 0; scale = 0; inner = 0;
                if (_OchreNight <= 0.0) return 0;
                [unroll] for (int k = 0; k < 3; k++)
                {
                    float4 r = k == 0 ? _NightCut0 : (k == 1 ? _NightCut1 : _NightCut2);
                    float4 a = k == 0 ? _NightAt0 : (k == 1 ? _NightAt1 : _NightAt2);
                    float2 size = r.zw - r.xy;
                    if (size.x <= 0.0 || size.y <= 0.0) continue;
                    float2 q = (uv - r.xy) / size;
                    if (any(q < 0.0) || any(q > 1.0)) continue;
                    at = lerp(a.xy, a.zw, q); scale = (a.zw - a.xy) / size;
                    float2 e = saturate(min(q, 1.0 - q) * 20.0);
                    inner = e.x * e.y;
                    return _OchreNight;
                }
                return 0;
            }

            // CommonLitFragment (Lit2DCommon) with every texture read on the fragment's OWN uv gradients: the relief moves
            // the uv a pixel reads from, and an implicit-gradient read would take its mip from that jump (a blurred seam
            // along every recess). Same lighting otherwise.
            // paint / paintMix: a made face's or a shaded stone's own paint (FacadeRelief), given to the lights as the albedo,
            // so it is lit exactly as the painted stone around it (no ratio of light recovered from another texel)
            half4 OchreLitFragment(Varyings input, half4 color, float2 uv, float2 dUVdx, float2 dUVdy, half3 paint, half paintMix,
                                   half nightW, float2 nightUv, float2 nightScale, half4 maskThere, bool there)
            {
                half4 main = color * SAMPLE_TEXTURE2D_GRAD(_MainTex, sampler_MainTex, uv, dUVdx, dUVdy);
                // at night the plate's own paint with the daylight sky that was painted inside a canopy or an iron scrollwork
                // taken out (the gaps glowed a pale day-blue in a moonlit tree, round 6): the night sky shows through instead
                if (nightW > 0.0)
                    main = lerp(main, color * SAMPLE_TEXTURE2D_GRAD(_NightTex, sampler_NightTex, nightUv, dUVdx * nightScale, dUVdy * nightScale), nightW);
                // Same coverage rule as CombinedShapeLightShared. Empty parts of a
                // night cut need neither the local light estimate nor its normal.
                if (main.a == 0.0) discard;
                main.rgb = lerp(main.rgb, paint * color.rgb, paintMix);
                // night delit (M2, 9 Dec 2026): the plates were painted in the afternoon, so under the moon their sunlit
                // patches (a wall's lit face, a sun-struck sill) still glowed brighter and warmer than the stone beside them,
                // as if the sun had stayed. At night a texel brighter than its painting's own surroundings (a low mip of the
                // same paint, about a metre across on a plate) is brought down toward them, the warmer the more, so the stone
                // reads evenly moonlit; shadows, edges and the brushwork's small marks are left exactly as painted. Plates
                // only (a texture 2048+ wide): a figure's low mip is the whole figure. 0 by day and on Eco
                // the painting's width from the texture itself (11 Dec 2026): a _TexelSize in the material's constant buffer
                // is refused by the 2D SRP Batcher, which then stopped batching every sprite drawn with this shader
            #if defined(OCHRE_STAND)
                if (_OchreNight > 0.001 && _OchreDelit > 0.0)
                {
                    half3 near = input.local.rgb;                          // on the sheet of made paint a low mip is other things' paint
                    if (_StandUv.x > 0.0) near = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, uv, 7.0).rgb;
            #else
                uint mainW, mainH; _MainTex.GetDimensions(mainW, mainH);
                if (_OchreNight > 0.001 && _OchreDelit > 0.0 && mainW >= 2048u)
                {
                    half3 near = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, uv, 7.0).rgb * color.rgb;
            #endif
                    half L = dot(main.rgb, half3(0.299, 0.587, 0.114));
                    half Lm = max(dot(near, half3(0.299, 0.587, 0.114)), 0.03);
                    half r = L / Lm;
                    half warm = saturate((main.r - main.b) * 3.0);
                    half w = _OchreNight * _OchreDelit * smoothstep(1.02, 1.4, r) * (0.35 + 0.65 * warm);
                    main.rgb *= pow(max(r, 1.0), -0.6 * w);
                }
                half4 mask = maskThere;                                   // the caller has it already, unless the paint is read from somewhere else here
                [branch] if (!there) mask = SAMPLE_TEXTURE2D_GRAD(_MaskTex, sampler_MaskTex, uv, dUVdx, dUVdy);
                // the children's rim light (blend style 3, mask G) is theirs alone: a figure drawn without a mask (a worker on
                // the night shift, a prop) read its default white G and took a pale halo whenever they stood near (round 4,
                // the reader on her bench). At night no painted thing takes it; by day exactly as before
                mask.g *= 1.0 - _OchreNight;
            #if defined(OCHRE_STAND)
                const half3 normalTS = half3(0.0, 0.0, 1.0);                // the lights have met the flat street's own
            #else
                const half3 normalTS = UnpackNormal(SAMPLE_TEXTURE2D_GRAD(_NormalMap, sampler_NormalMap, uv, dUVdx, dUVdy));
            #endif
                SurfaceData2D surfaceData;
                InputData2D inputData;
                InitializeSurfaceData(main.rgb, main.a, mask, normalTS, surfaceData);
                InitializeInputData(uv, input.lightingUV, inputData);
            #if defined(DEBUG_DISPLAY)
                SETUP_DEBUG_TEXTURE_DATA_2D_NO_TS(inputData, input.positionWS, input.positionCS, _MainTex);
                surfaceData.normalWS = input.normalWS;
            #endif
                return CombinedShapeLightShared(surfaceData, inputData);
            }

            #if !defined(OCHRE_STAND)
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
                float2 w = OchreStreetXY(TransformObjectToWorld(input.positionOS));
                o.worldXY = float4(w, w - _ParallaxF.xy * OchreEyeXY());
                return o;
            }
            #endif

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
            #if defined(OCHRE_STAND)
            Varyings LitVertex(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                const OchreStood s = OchreStandUp(input.positionOS, input.stand, input.color.a);
                o.positionCS = s.clip;
                o.uv = _StandUv.x > 0.0 ? s.rest * _StandUv.xy + _StandUv.zw : input.uv;
                o.worldXY = s.rest.xyxy;                                    // the street's own plane goes with nothing
                o.color = half4(_Color.rgb, _Color.a * s.there);
                o.local = half4(ToLinear(input.color.rgb) * _Color.rgb, s.shade);
                o.stood = s.here;
                return o;
            }
            #endif

            // the world's slow sky (GlobalWindField): _OchreCloud = (scale per metre, drift x, drift y, clock);
            // _OchreCloudTex is a soft tileable noise (two octaves sampled here make the dapple)
            float4 _OchreCloud;
            TEXTURE2D(_OchreCloudTex); SAMPLER(sampler_OchreCloudTex);
            #include "Assets/Ochrebound/Shaders/MenuMist.hlsl"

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

            // The far paintings were made for a level lens, whose frame ends at the street's own height (y 0): under it they hold
            // only a smeared margin. The turned lens looks down through the viaduct's arches and sees it, so there the painted
            // hillside goes on instead: the same painting from 1.75 m higher and a little to the side, folded back at its edge.
            // The street's own picture never asks for it (_OchreOrbit.w is 0).
            void OchreBelow(inout float2 uv, inout half3 paint, inout half paintMix, float y, float f, float uvPerM, float2 dx, float2 dy)
            {
                if (_OchreOrbit.w < 0.5 || f < 0.6 || y > 0.45) return;
                float x = uv.x + 0.118;
                const float2 on = float2(x < 0.88 ? x : 1.76 - x, uv.y + 1.75 * uvPerM);
                if (y < 0.01) { uv = on; return; }
                const half m = smoothstep(0.45, 0.01, y);
                paint = lerp(paint, SAMPLE_TEXTURE2D_GRAD(_MainTex, sampler_MainTex, on, dx, dy).rgb, m);
                paintMix = max(paintMix, m);
            }

            half4 LitFragment(Varyings input) : SV_Target
            {
            #if defined(OCHRE_STAND)
                input.lightingUV = OchreStoodLight(input.worldXY.xy);
                const half there = input.color.a; input.color.a = 1.0;      // how far it is there at all comes last, after everything that asks how much of it is paint
            #else
                input.lightingUV = OchreLightUV(input.lightingUV, input.positionCS);
            #endif
                // every derivative first, while control flow is uniform (each branch below is per pixel, and a gradient
                // taken inside one is undefined on D3D and WebGL)
                const float2 uv0 = input.uv;
                const float2 dUVdx = ddx(uv0), dUVdy = ddy(uv0);
                // the painted planes are sampled half a mip sharper (Texture.mipMapBias -0.5, ParallaxLayer). D3D, Vulkan and
                // Metal put that bias in the sampler; WebGL and GLES have no sampler bias and Unity drops it there, so the web
                // drew every plate half a mip softer than the editor (owner, 3 Dec 2026: "the same crisp raw ... on web"). On
                // those the same bias is applied here, by scaling the gradients the reads take (2^bias): one image everywhere
            #if defined(SHADER_API_GLES3) || defined(SHADER_API_GLES) || defined(SHADER_API_WEBGPU)
                const float texScale = exp2(_MipBiasGL);
            #else
                const float texScale = 1.0;
            #endif
                // Defocus the horizon with the existing mip chain. No full-screen blur or extra sampler.
                const float focusScale = texScale * (1.0 + 1.8 * _OchreTitleFocus * smoothstep(0.60, 0.88, _ParallaxF.x));
                const float2 tUVdx = dUVdx * focusScale, tUVdy = dUVdy * focusScale;
                const float pxM = max(length(ddx(input.worldXY.xy)), 1e-6);           // world metres per screen pixel
                const float2 dY = float2(ddx(input.worldXY.y), ddy(input.worldXY.y));
                const float uvPerM = dot(float2(dUVdx.y, dUVdy.y), dY) / max(dot(dY, dY), 1e-12);   // plate uv per metre up
                const half4 maskHere = SAMPLE_TEXTURE2D_GRAD(_MaskTex, sampler_MaskTex, uv0, tUVdx, tUVdy);
                const half maskFront = maskHere.r;
                const half maskEdge = fwidth(maskFront);                              // a painted cast shadow's edge
                // where a turned view lets the plane's outermost paint go there is nothing to light (1 everywhere in the street's own picture)
            #if defined(OCHRE_STAND)
                const half ends = OchreEdge(input.worldXY.xy, 0.0);
            #else
                const half ends = OchreEdge(input.worldXY.xy, _ParallaxF.x) * OchreEnds(uv0.x, _ParallaxF.x) * OchreUnderWash(input.worldXY.xy, _ParallaxF.x, _OchreNight);
            #endif
                if (ends <= 0.0) discard;
                // The solid press wall hides every plane behind it. The town
                // hides the ridge, which also hides the sky. Zero boxes are inert.
                if (_BackdropCover > 0.5 && all(input.worldXY.xy > _OchrePress.xy)
                    && all(input.worldXY.xy < _OchrePress.zw)) discard;
                if (_BackdropCover > 1.5)
                {
                    float4 box = _BackdropCover > 2.5 ? _OchreRidge : _OchreTown;
                    if (all(input.worldXY.xy > box.xy) && all(input.worldXY.xy < box.zw)) discard;
                }
                // This is the opaque inner margin, never the feathered edge. The
                // window restores relief while the page still covers the stone.
            #if defined(OCHRE_STAND)
                const bool covered = false;                                 // the page has let go by then
            #else
                const bool covered = _OchreTitleFocus > 0.5 && input.positionCS.x < _ScreenParams.x * 0.18;
            #endif
                float2 warp = 0;
            #if !defined(OCHRE_STAND)
                // The menu's camera lifts off, and what shimmers or is sunk into the flat street has come to rest before the street stands up (MenuStreet)
                const float still = _OchreOrbit.w > 0.5 ? 1.0 - smoothstep(0.02, 0.09, dot(_MenuShare, 1.0)) : 1.0;
                if (!covered && _Warp > 0.0)
                {
                    float2 q = (uv0 - _WarpRect.xy) / max(_WarpRect.zw - _WarpRect.xy, 1e-5);
                    float edge = smoothstep(0.0, 0.25, q.x) * smoothstep(1.0, 0.75, q.x) * smoothstep(0.0, 0.2, q.y) * smoothstep(1.0, 0.55, q.y);
                    warp += HeatOffset(q, _OchreCloud.w) * (_Warp * still) * edge * (0.55 + 0.45 * q.y);
                }
                // Localized Voronoi convective heat shimmer rising strictly above Forge & Oven hearths (auto-off on Eco / Reduced Motion)
                if (!covered && _OchreHeatScale > 0.01 && _ParallaxF.z < 0.25)
                {
                    float2 wp = input.worldXY.xy;
                    float2 q0 = (wp - _OchreHeat0.xy) / max(_OchreHeat0.zw, 0.01);
                    float m0 = _OchreHeat0.z > 0.01 ? saturate(1.0 - dot(q0, q0)) : 0.0;
                    float2 q1 = (wp - _OchreHeat1.xy) / max(_OchreHeat1.zw, 0.01);
                    float m1 = _OchreHeat1.z > 0.01 ? saturate(1.0 - dot(q1, q1)) : 0.0;
                    float hm = max(m0 * m0, m1 * m1) * (_OchreHeatScale * still);
                    if (hm > 0.005)
                    {
                        float2 hUv = wp * float2(0.18, 0.22);
                        warp += HeatOffset(hUv, _OchreCloud.w * 1.15) * (0.0019 * hm);
                    }
                }
                // the painted recesses: where the eye sees into a door's reveal, a firebox, an arch (FacadeRelief.hlsl)
                OchreRelief rel = FacadeReliefMarch(uv0, input.worldXY.xy, pxM);
                float2 uv = rel.uv + warp;
                half3 paint = FacadeReliefPaint(rel); half paintMix = FacadeReliefPaintMix(rel);
                OchreBelow(uv, paint, paintMix, input.worldXY.y, _ParallaxF.x, uvPerM, tUVdx, tUVdy);
            #else
                // The air over the forge's and the oven's fire shakes here too. On the sheet of made paint, where each thing has another beside it, by no more than the rim round each (two of its pixels)
                if (_OchreHeatScale > 0.01)
                {
                    float2 q0 = (input.worldXY.xy - _OchreHeat0.xy) / max(_OchreHeat0.zw, 0.01), q1 = (input.worldXY.xy - _OchreHeat1.xy) / max(_OchreHeat1.zw, 0.01);
                    float m0 = _OchreHeat0.z > 0.01 ? saturate(1.0 - dot(q0, q0)) : 0.0, m1 = _OchreHeat1.z > 0.01 ? saturate(1.0 - dot(q1, q1)) : 0.0, hm = max(m0 * m0, m1 * m1) * _OchreHeatScale * _OchreStand.x;
                    [branch] if (hm > 0.005)
                    {
                        uint wide, high; _MainTex.GetDimensions(wide, high);
                        warp = HeatOffset(input.worldXY.xy * float2(0.18, 0.22), _OchreCloud.w * 1.15) * (_StandUv.x > 0.0 ? float2(0.0019, 0.0019) : 2.6 / float2(wide, high)) * hm;
                    }
                }
                OchreRelief rel = (OchreRelief)0; const float2 uv = uv0 + warp; const half3 paint = 0.0; const half paintMix = 0.0;      // its doors and ovens are deep as they stand
            #endif
                float2 nightUv, nightScale; half nightInner;
                const half nightW = NightCutLocate(uv, nightUv, nightScale, nightInner);
                half4 lit = OchreLitFragment(input, input.color, uv, tUVdx, tUVdy, paint, paintMix, nightW, nightUv, nightScale, maskHere, all(uv == uv0));
                if (rel.moved > 0.5)
                {
                    half sunHere = SAMPLE_TEXTURE2D_LOD(_MaskTex, sampler_MaskTex, uv, 0).r;
                    lit.rgb = FacadeReliefShade(lit.rgb, rel, sunHere);
                }
                if (_Premul > 0.5) lit.rgb /= max(lit.a, 1e-3);          // grade the colour, not colour x coverage
                half3 c = ToDisplay(lit.rgb);
                half l = dot(c, half3(0.299, 0.587, 0.114));
                c = lerp(l.xxx, c, _Saturation);
                half nk = 1.0 - 0.85 * _OchreNight;                       // at night the band's lift and pivot sink with the light
                c = (c - 0.5 * nk) * _Contrast + 0.5 * nk + _Lift * nk;
                c *= _Brightness;
                c = OchreNightVision(c, input.lightingUV);
                // A single cross in the paint supplies both the raking stone light
                // and the moon rim. The upper tap carries its own silhouette alpha.
                const bool relief = _OchreReliefScale > 0.01 && _ParallaxF.z < 0.42 && lit.a > 0.15;
                const bool moon = _OchreNight > 0.001 && _ParallaxF.z < 0.45 && lit.a > 0.20;
                if (!covered && rel.moved < 0.5 && (relief || moon))
                {
                    const half3 weights = half3(0.299, 0.587, 0.114);
                    const float2 du = float2(length(dUVdx), length(dUVdy));
                    const float2 stepUv = moon ? max(du * 1.5, 0.00015) : max(du * 1.4, 0.0001);
                    half hL = dot(SAMPLE_TEXTURE2D_GRAD(_MainTex, sampler_MainTex, uv - float2(stepUv.x, 0), tUVdx, tUVdy).rgb, weights);
                    half hR = dot(SAMPLE_TEXTURE2D_GRAD(_MainTex, sampler_MainTex, uv + float2(stepUv.x, 0), tUVdx, tUVdy).rgb, weights);
                    half hD = dot(SAMPLE_TEXTURE2D_GRAD(_MainTex, sampler_MainTex, uv - float2(0, stepUv.y), tUVdx, tUVdy).rgb, weights);
                    half4 up = SAMPLE_TEXTURE2D_GRAD(_MainTex, sampler_MainTex, uv + float2(0, stepUv.y), tUVdx, tUVdy);
                    half hU = dot(up.rgb, weights);
                    if (relief)
                    {
                        float2 grad = float2(hL - hR, hD - hU);
                        // matte smooth plaster -> 0, carved stone/cobbles -> 1; a painted cast shadow's edge is light, not stone
                        half stoneRough = smoothstep(0.014, 0.095, length(grad)) * saturate(1.0 - maskEdge * 24.0);
                        stoneRough *= 1.0 - nightW * nightInner;     // its heights are the day paint's: a cut gap's edge would take a rim
                        [branch] if (stoneRough > 0.0)                                    // smooth plaster takes none of it
                        {
                            float3 n = normalize(float3(grad * 3.1, 1.0));
                            half maskSun = maskFront;
                            float2 sDir = OchreSafeNormalize(_OchreSunDir.xy, float2(0.0, 1.0));
                            half graze = lerp(0.55, 1.35, saturate(1.0 - _OchreSunDir.y * 0.95));
                            half sunRelief = dot(n.xy, sDir) * maskSun * stoneRough * graze * _OchreReliefScale * (1.0 - _ParallaxF.z * 2.0);
                            half midPin = 4.0 * saturate(l) * (1.0 - saturate(l));          // pinned in mid-tones so highlights never clip & darks never crush
                            half3 daySunTint = lerp(half3(1.0, 0.92, 0.80), saturate(_OchreSunColor.rgb * 1.45 + 0.25), 0.65);
                            half3 sunTint = lerp(daySunTint, half3(0.68, 0.80, 1.04), _OchreNight);
                            c += sunTint * (sunRelief * lerp(0.085, 0.135, _OchreNight) * midPin);
                            // Nearby Door / Forge / Oven hearths raking across carved stone arches and cobbles
                            float2 wp = input.worldXY.xy;
                            half3 hAccum = 0;
                            float2 d0 = wp - _OchreHearth0.xy; float a0 = _OchreHearth0.z > 0.01 ? smoothstep(_OchreHearth0.z, 0.25, length(d0)) * _OchreHearth0.w : 0.0;
                            hAccum += _OchreHearthCol0.rgb * (max(0.0, dot(n.xy, OchreSafeNormalize(-d0, float2(0.0, 1.0))) + 0.18) * a0);
                            float2 d1 = wp - _OchreHearth1.xy; float a1 = _OchreHearth1.z > 0.01 ? smoothstep(_OchreHearth1.z, 0.25, length(d1)) * _OchreHearth1.w : 0.0;
                            hAccum += _OchreHearthCol1.rgb * (max(0.0, dot(n.xy, OchreSafeNormalize(-d1, float2(0.0, 1.0))) + 0.18) * a1);
                            float2 d2 = wp - _OchreHearth2.xy; float a2 = _OchreHearth2.z > 0.01 ? smoothstep(_OchreHearth2.z, 0.25, length(d2)) * _OchreHearth2.w : 0.0;
                            hAccum += _OchreHearthCol2.rgb * (max(0.0, dot(n.xy, OchreSafeNormalize(-d2, float2(0.0, 1.0))) + 0.18) * a2);
                            c += hAccum * (stoneRough * _OchreReliefScale * 0.11 * midPin);
                        }
                    }
                    if (moon)
                    {
                        // Catch upward-facing ledges, roof ridges, foliage crowns, and stone coping toward the high-right moon
                        half topEdge = saturate((hD - hU) * 2.6 + (hD - hR) * 0.8) * smoothstep(0.10, 0.65, l);
                        half silTop = saturate(lit.a - up.a) * (1.0 - nightW * nightInner);
                        half moonRim = saturate(topEdge * 0.72 + silTop * 0.65) * (1.0 - _ParallaxF.z * 1.5);
                        c += half3(0.56, 0.68, 0.94) * (moonRim * 0.16 * _OchreNight);
                    }
                }
                // the hour's air; at night the luminous Prussian-indigo to periwinkle-violet valley air (NightAir.hlsl),
                // matching Midnight Watch Over the Aqueduct (0 by day: exact identity)
                half3 airCol = lerp(_OchreHazeColor.rgb, OchreNightAir(input.worldXY.y, _OchreHazeColor.rgb), _OchreNight);
                // On the High Parapet vista at night, keep terracotta roofs, stone coping and olive trees luminous and clear
                // under moonlight with subtle cool shadow depth so lit village windows bloom against crisp moonlit stone.
                if (_OchreNight > 0.001 && _OchreNightStreet < 0.5 && _ParallaxF.x < 0.62)
                {
                    half vistaNight = _OchreNight * (1.0 - _OchreNightStreet);
                    half shV = (1.0 - saturate(l)) * (1.0 - saturate(l));
                    c = lerp(c, c * half3(0.92, 0.95, 1.06), 0.35 * vistaNight);
                    c += half3(0.020, 0.042, 0.105) * (shV * vistaNight);
                }
                half3 hazeCol = lerp(_HazeColor.rgb, airCol, _OchreHazeShift);
                c = lerp(c, hazeCol, _Haze);
                // Dry ochre air by day, a cooler wash across the distant piers at night.
                half distanceWash = 0.06 * _OchreTitleFocus * smoothstep(0.60, 0.88, _ParallaxF.x);
                c = lerp(c, lerp(half3(0.95, 0.87, 0.76), half3(0.26, 0.35, 0.55), _OchreNight), distanceWash);
                // At night, distant layers sit gracefully in luminous periwinkle-indigo nocturnal air so the moonlit
                // mountains, aqueduct piers, and mid-town hillside stay crystal-clear and richly separated in depth
                // (never crushed into muddy dark navy).
                half farShare = max(smoothstep(0.52, 0.92, _ParallaxF.x) * 0.58, 0.52 * smoothstep(0.32, 0.62, _ParallaxF.x) * _OchreNightStreet);
                c = lerp(c, airCol, 0.48 * _OchreNight * farShare);
                // Layered indigo-violet nocturnal valley mist pooling softly behind the lower street terraces (L3) and
                // beneath the lower aqueduct piers (L2) so every parallax plane separates crisply in depth.
                if (_OchreNight > 0.001 && _ParallaxF.x > 0.25 && _ParallaxF.x < 0.82)
                {
                    half valleyY = smoothstep(5.6, 2.0, input.worldXY.y);
                    half mistL = valleyY * smoothstep(0.25, 0.50, _ParallaxF.x) * 0.30 * _OchreNight;
                    c = lerp(c, half3(0.26, 0.35, 0.55), mistL);
                }
                if (_CloudShadow > 0.0)
                {   // a cloud's shadow drifting over sunlit stone: dims, then the sun comes back a touch brighter
                    float2 cp = input.worldXY.zw * _OchreCloud.x + _OchreCloud.yz * _OchreCloud.w;
                    half n = SAMPLE_TEXTURE2D(_OchreCloudTex, sampler_OchreCloudTex, cp).r * 0.65
                           + SAMPLE_TEXTURE2D(_OchreCloudTex, sampler_OchreCloudTex, cp * 2.3 + 0.37).r * 0.35;
                    half shade = smoothstep(0.42, 0.7, n);
                    c *= 1.0 + _CloudShadow * (1.0 - _OchreCloudCut) * (1.0 - _ParallaxF.z) * (0.3 - shade);   // distance's haze softens it; the tier's share (OchreShadowSystem)
                }
                half m = _Mist * saturate((_MistTop - input.worldXY.y) / max(0.001, _MistTop - _MistBottom));
                half3 mistCol = lerp(_MistColor.rgb, airCol, _OchreHazeShift * 0.85);
                c = lerp(c, mistCol, m * m * (3.0 - 2.0 * m));
                c += rel.moved * OchreDither(input.positionCS.xy) * (1.0 / 255.0);     // no banding in a recess's dark gradients
                // at night the painted edges against the sky (round 4: a pale line round every roof): a plate's soft outer
                // texels hold the daylight haze it was painted against (light grey at a third to two thirds coverage), a
                // halo on the night sky. On the near planes (street, middle town, foreground) that faint rim goes; what keeps
                // the object's own colour (about three quarters covered and more) stays. The far planes keep their soft
                // edges (they sink into the night air anyway); by day exactly as before
                // BC7 can decode a source alpha of 255 as 254, exposing a trace
                // of the background. Restore the verified interior only. A held,
                // fading or replaced plate has an empty rectangle.
                half aOut = lit.a;
            #if defined(OCHRE_STAND)
                if (_OpaquePlate > 0.5) aOut = 1.0;                         // whole paint all over
            #else
                if (_OpaquePlate > 0.5)
                {
                    float4 paint = _OpaquePlate > 2.5 ? _OchreRidge : (_OpaquePlate > 1.5 ? _OchreTown : _OchrePress);
                    if (all(input.worldXY.xy > paint.xy) && all(input.worldXY.xy < paint.zw)) aOut = 1.0;
                }
            #endif
                half nearPlane = 1.0 - smoothstep(0.60, 0.75, _ParallaxF.x);
                aOut = lerp(aOut, aOut * smoothstep(0.62, 0.95, aOut), _OchreNight * nearPlane);
                aOut *= ends;
            #if defined(OCHRE_STAND)
                c *= input.local.a;
                aOut *= there; clip(aOut - 0.02);
                [branch] if (_MenuMist.x > 0.0) c = lerp(c, _MenuMistColor.rgb, MENU_MIST(input.stood));
                const half3 lin = ToLinear(c) * OchreStreetShade(input.stood.xy);  // the street's shadows and the fig's leaf light, where it stands now
            #else
                aOut *= OchreSpare(uv0, _ParallaxF.x);
                [branch] if (_MenuMist.x > 0.0 && _ParallaxF.x < 0.01) c = lerp(c, _MenuMistColor.rgb, MENU_MIST(float3(input.worldXY.xy, 0.0)));      // the quay's own wall, while the title page is turned
                const half3 lin = ToLinear(c);
            #endif
                return half4(lin * (_Premul > 0.5 ? aOut : 1.0), aOut);
            }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode" = "NormalsRendering"}
            // NormalsRenderingShared outputs straight (un-premultiplied) normalRGB with main.a, so this pass MUST use
            // SrcAlpha blending (never inheriting SubShader _SrcBlend = One from premultiplied sprites, which otherwise
            // adds +(0.5, 0.5, 1.0) onto transparent quad regions and corrupts the 2D normal RT under Point Light2Ds).
            Blend SrcAlpha OneMinusSrcAlpha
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
                float4 _ReliefRect, _ReliefUvPerM, _ReliefStone; float _MipBiasGL, _BackdropCover, _OpaquePlate;
                float4 _NightCut0, _NightCut1, _NightCut2, _NightAt0, _NightAt1, _NightAt2;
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
                half4 n = CommonNormalsFragment(input, input.color);
                if (n.a <= 0.001) discard;
                return n;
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
                float4 _ReliefRect, _ReliefUvPerM, _ReliefStone; float _MipBiasGL, _BackdropCover, _OpaquePlate;
                float4 _NightCut0, _NightCut1, _NightCut2, _NightAt0, _NightAt1, _NightAt2;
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
