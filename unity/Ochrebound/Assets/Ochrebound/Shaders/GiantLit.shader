// The giants of the upper city and the Titan (owner, 24 Nov 2026): WorldLit's light and plane grade, plus
//  - motion-vector flipbook blending: frames are 12 fps keys; _FlowTex holds the optical flow from this key to the next
//    (RG, 0.5 = still, scaled by _FlowScale in uv); the key is pushed forward along the flow and the next one pulled back,
//    and the two are mixed by _Blend, so the motion is continuous at any frame rate with half the drawings;
//  - a look: the body above the parapet (uv.y > _LookDeck) turns and leans toward a live target (_LookAngle radians
//    round _LookPivot, _LookShift in uv), easing in over the band above the deck so the part the stone hides never moves;
//  - a veil: the far air laid over (the Titan sits in it until it laughs).
//
// (from WorldLit:) The painted world under the one sun (owner's Painterly 2D Environment Revamp). URP 2D Sprite-Lit, so every light
// in the scene reaches it the same way it reaches Ishia and Kai: the Global ambient (blend style 0, Multiply) and the
// Global sun (blend style 2, Multiply with Mask R), where _MaskTex R is the sun term painted from the bake (a cast
// shadow or a face turned from the sun reads 0), plus the lanterns and door lamps, normal-mapped where a tile has a
// normal map. After the light, each depth plane takes its value band (art/spec/world/plane_looks.json): saturation,
// contrast around mid-grey, lift, brightness, a lift toward the dusty amber air, and mist pooling at its base in world
// height ("misty separators"). The band is worked in display space so it matches tools/art/plane_preview.py.
// No outlines and no textures beyond the sprite's own three: SRP-batcher friendly and WebGL-safe.
Shader "Ochrebound/GiantLit"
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
        _NextTex("Next key", 2D) = "white" {}
        _FlowTex("Flow to the next key (RG, 0.5 = still)", 2D) = "gray" {}
        _Blend("Blend toward the next key", Range(0, 1)) = 0
        _FlowScale("Flow scale (uv per unit)", Vector) = (0, 0, 0, 0)
        _LookPivot("Look pivot (uv)", Vector) = (0.5, 0.5, 0, 0)
        _LookAngle("Look angle (rad)", Float) = 0
        _LookShift("Look shift (uv)", Vector) = (0, 0, 0, 0)
        _LookDeck("Look from (uv y)", Float) = 0
        _LookAspect("Texture aspect (w / h)", Float) = 1
        _LookRadius("Look reach round the pivot (height units, 0 = whole body)", Float) = 0
        _ReliefTex("Relief (Depth Anything V2, near = 1)", 2D) = "black" {}
        _Relief("Relief parallax (uv)", Float) = 0
        _ReliefShift("Camera offset (-1..1)", Float) = 0
        _ReliefTexel("Relief texel (xy)", Vector) = (0.002, 0.004, 0, 0)
        _Rim("Warm rim", Float) = 0
        _RimColor("Rim colour", Color) = (1, 0.86, 0.62, 1)
        _Breath("Breathing (fraction of height)", Float) = 0
        _Veil("Veil", Range(0, 1)) = 0
        _VeilColor("Veil colour", Color) = (0.82, 0.86, 0.92, 1)
        _Solid("Solid body (pull a soft matte interior to opaque)", Range(0, 1)) = 0
        _Reveal("Reveal (the Titan: 0 = mist closed over it, 1 = clear)", Range(0, 1)) = 1
        _MistEdge("Mist waist (uv y from, to; off when equal)", Vector) = (0, 0, 0, 0)
        _VideoTex("Video frame (packed: colour over alpha)", 2D) = "black" {}
        _VideoMix("Video over the rest drawing", Range(0, 1)) = 0
        _VideoTexel("Video texel (xy)", Vector) = (0.002, 0.001, 0, 0)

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
                float2 worldXY : TEXCOORD6;
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Lit2DCommon.hlsl"
            #include "Assets/Ochrebound/Shaders/OchreOrbit.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color, _HazeColor, _MistColor;
                half _Saturation, _Contrast, _Lift, _Brightness, _Haze, _Mist;
                float _MistTop, _MistBottom;
                half _CloudShadow; float _Warp; float4 _WarpRect;
             float _Premul;
                float _Blend; float4 _FlowScale; float4 _LookPivot; float _LookAngle; float4 _LookShift; float _LookDeck;
                float _LookAspect; float _LookRadius; half _Veil; half4 _VeilColor; half _Solid, _Reveal; float4 _MistEdge;
                float _Relief, _ReliefShift, _Rim, _Breath; float4 _ReliefTexel; half4 _RimColor;
                half _VideoMix; float4 _VideoTexel;
             CBUFFER_END

            Varyings LitVertex(Attributes input)
            {
                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);
                Varyings o = CommonLitVertex(input);
                o.color = input.color * _Color * unity_SpriteColor; o.color.rgb *= lerp(1.0, o.color.a, _Premul);
                o.worldXY = OchreStreetXY(TransformObjectToWorld(input.positionOS));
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
            half _OchreNight;       // SceneLighting's night weight (0 by day: exact identity)
            half _OchreReliefScale; // the tier's share of shader-local relief (0 on Eco; PerformanceGovernor)
            half _OchreLightning;   // NightStorm distant sheet lightning pulse (0..1; 0 by day)
            float _OchreLightningX; // World x of active distant storm cell
            // Luminous midnight Purkinje eye on a giant/Titan (calibrated to Midnight Watch Over the Aqueduct):
            // preserves King's slate-blue & gold damask, Queen's ochre-crimson & gold brocade, and Orom-Bael's sculpted moonlit stone!
            half3 GiantMoonlit(half3 c)
            {
                half mono = lerp(dot(c, half3(0.299, 0.587, 0.114)), dot(c, half3(0.06, 0.50, 0.44)), 0.48);
                half3 rod = mono.xxx * half3(0.72, 0.84, 1.18);
                half3 coolPaint = c * half3(0.88, 0.90, 1.10);
                return lerp(rod, coolPaint, 0.56);
            }
            half4 _OchreHazeColor;  // the hour's air (at night, moonlit blue)
            #include "Assets/Ochrebound/Shaders/NightAir.hlsl"      // at night the air is the night sky's own colour
            float _OchreWorldTime;                // the world's clock (WorldPauseClock): stops with the pause
            TEXTURE2D(_OchreCloudTex); SAMPLER(sampler_OchreCloudTex);
            TEXTURE2D(_NextTex); SAMPLER(sampler_NextTex);
            TEXTURE2D(_FlowTex); SAMPLER(sampler_FlowTex);
            TEXTURE2D(_ReliefTex); SAMPLER(sampler_ReliefTex);
            TEXTURE2D(_VideoTex); SAMPLER(sampler_VideoTex);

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

            // coverage at a point of the frame (the clip's own when it plays, else the drawing's): midline-clamped
            half CovAt(float2 uv)
            {
                half inBox = step(0.0, uv.x) * step(uv.x, 1.0) * step(0.0, uv.y) * step(uv.y, 1.0);
                float uClamped = clamp(uv.x, 1.5 * _VideoTexel.x, 1.0 - 1.5 * _VideoTexel.x);
                float yBot = clamp(0.5 * uv.y, 1.5 * _VideoTexel.y, 0.5 - 1.5 * _VideoTexel.y);
                half va = SAMPLE_TEXTURE2D_LOD(_VideoTex, sampler_VideoTex, float2(uClamped, yBot), 0).g;
                half a = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, uv, 0).a;
                half m = (half)saturate(_VideoMix);           // the same see-through-free union as the colour pass
                return max(a * saturate(2.0h * (1.0h - m)), va * saturate(2.0h * m)) * inBox;
            }
            // the least coverage on a ring r clip texels round a point (six taps): near the matte's outline it falls
            half CoverRing(float2 uv, float r)
            {
                float2 t = r * float2(max(_VideoTexel.x, 1.0 / 2048.0), 2.0 * max(_VideoTexel.y, 1.0 / 4096.0));
                half m = CovAt(uv + float2(t.x, 0.0));
                m = min(m, CovAt(uv - float2(t.x, 0.0)));
                m = min(m, CovAt(uv + float2(0.5 * t.x, 0.866 * t.y)));
                m = min(m, CovAt(uv + float2(-0.5 * t.x, 0.866 * t.y)));
                m = min(m, CovAt(uv + float2(0.5 * t.x, -0.866 * t.y)));
                m = min(m, CovAt(uv + float2(-0.5 * t.x, -0.866 * t.y)));
                return m;
            }

            half4 LitFragment(Varyings input) : SV_Target
            {
                if (_Warp > 0.0)
                {
                    float2 q = (input.uv - _WarpRect.xy) / max(_WarpRect.zw - _WarpRect.xy, 1e-5);
                    float edge = smoothstep(0.0, 0.25, q.x) * smoothstep(1.0, 0.75, q.x) * smoothstep(0.0, 0.2, q.y) * smoothstep(1.0, 0.55, q.y);
                    input.uv += HeatOffset(q, _OchreCloud.w) * _Warp * edge * (0.55 + 0.45 * q.y);
                }
                // the look: the body above the parapet turns about its neck and leans toward the target
                float2 uv = input.uv;
                float wl = smoothstep(_LookDeck, _LookDeck + 0.12, uv.y);
                float2 d = uv - _LookPivot.xy; d.x *= _LookAspect;
                // the Titan (25 Nov 2026): only his head turns; the massif of his shoulders (a mountain) never tilts
                if (_LookRadius > 0.0) wl *= exp(-dot(d, d) / (_LookRadius * _LookRadius));
                float sn, cs; sincos(-_LookAngle * wl, sn, cs);
                d = float2(cs * d.x - sn * d.y, sn * d.x + cs * d.y); d.x /= _LookAspect;
                uv = _LookPivot.xy + d - _LookShift.xy * wl;
                // the Titan: a slow heave of the shoulders (10 s), and a 2.5D shift of what is near (brow, nose, the
                // forward hand) as the camera passes, from Depth Anything V2's relief
                half dep = 0;
                if (_Relief > 0.0)
                {
                    uv.y -= sin(_OchreWorldTime * 0.6283) * _Breath * uv.y;
                    dep = SAMPLE_TEXTURE2D(_ReliefTex, sampler_ReliefTex, uv).r;
                    // the relief is the REST drawing's depth: over a clip's frame (another pose) it would bend the wrong
                    // places, so it gives way as the video comes in (25 Nov 2026, the live audit D-01)
                    uv.x += (dep - 0.5) * _Relief * _ReliefShift * (1.0 - _VideoMix);
                }
                // motion-vector blending between this key and the next
                half4 tex = 0;
                [branch] if (_VideoMix < 1.0)                            // the same for the whole giant: at 1 the clip is all there is
                {
                    float2 f = (SAMPLE_TEXTURE2D(_FlowTex, sampler_FlowTex, uv).rg * 2.0 - 1.0) * _FlowScale.xy;
                    half4 ka = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv - f * _Blend);
                    half4 kb = SAMPLE_TEXTURE2D(_NextTex, sampler_NextTex, uv + f * (1.0 - _Blend));
                    tex = _Blend > 0.0 ? lerp(ka, kb, (half)_Blend) : ka;
                }
                // the clip's own frame (owner, 24-25 Nov: the original video's motion and quality, nothing in between):
                // a packed video frame, straight colour on top, sRGB-encoded coverage below; the GPU decodes both to
                // linear, so colour x coverage is exactly the rest drawing's premultiplied convention
                if (_VideoMix > 0.0)
                {
                    // the Titan's box top IS the screen's top edge (StreetFraming pins the camera's height), so his
                    // crown may breathe a hair past it without a cut line ever being on screen
                    float topEdge = _MistEdge.y > _MistEdge.x ? 1.03 : 1.0;
                    float inBox = step(0.0, uv.x) * step(uv.x, 1.0) * step(0.0, uv.y) * step(uv.y, topEdge);
                    // Strict half-texel midline clamping guarantees top RGB and bottom Alpha halves NEVER bleed into each other!
                    float uClamped = clamp(uv.x, 1.5 * _VideoTexel.x, 1.0 - 1.5 * _VideoTexel.x);
                    float yTop = clamp(0.5 + 0.5 * uv.y, 0.5 + 1.5 * _VideoTexel.y, 1.0 - 1.5 * _VideoTexel.y);
                    float yBot = clamp(0.5 * uv.y, 1.5 * _VideoTexel.y, 0.5 - 1.5 * _VideoTexel.y);
                    half3 vc = SAMPLE_TEXTURE2D(_VideoTex, sampler_VideoTex, float2(uClamped, yTop)).rgb;
                    half va = SAMPLE_TEXTURE2D(_VideoTex, sampler_VideoTex, float2(uClamped, yBot)).g * (half)inBox;
                    // a fade between the rest drawing and a clip never goes see-through (9 Dec 2026: mid-fade the Queen's
                    // face and basket let the aqueduct and the mountains through, because a plain lerp of two coverages
                    // that do not line up exactly is half coverage wherever only one of them covers). Each silhouette
                    // comes in over its own half of the fade and the two are joined by their maximum, so at any moment
                    // whatever either drawing covers is as solid as that drawing; the colour is mixed un-premultiplied,
                    // weighted by how much each covers, so a shared face blends smoothly and a part only one has keeps
                    // its own colour. At 0 and 1 this is exactly the rest drawing and exactly the clip.
                    half m = (half)saturate(_VideoMix);
                    half aR = tex.a, aV = va;
                    half sR = saturate(2.0h * (1.0h - m)), sV = saturate(2.0h * m);
                    half aU = max(aR * sR, aV * sV);
                    half kR = aR * sR * (1.0h - m), kV = aV * sV * m;
                    half3 cR = tex.rgb / max(aR, (half)1e-3), cV = vc;     // straight colour of each
                    half3 cU = (cR * kR + cV * kV) / max(kR + kV, (half)1e-4);
                    tex = half4(cU * aU, aU);
                }
                // solid bodies (24 Nov, walk frames): the twin matte goes soft wherever a robe is close to the haze
                // behind it, and a soft interior read as a see-through ghost (the mountains showed through the Queen's
                // skirt and the Titan's shoulders). Coverage is pulled to solid; only the outermost edge stays soft.
                half a0 = tex.a;
                half acov = lerp(a0, smoothstep(0.05, 0.45, a0), _Solid);
                if (_MistEdge.y > _MistEdge.x || _Reveal < 0.999)
                {
                    // the Titan in the valley's mist: its waist dissolves along cloud noise (never a straight fade), and
                    // while it is hidden the mist is closed over it; laughing, the mist parts from its thinnest places
                    float2 nuv = uv * float2(2.4, 1.2) + float2(_OchreWorldTime * 0.004, 0.0);
                    half n = SAMPLE_TEXTURE2D(_OchreCloudTex, sampler_OchreCloudTex, nuv).r * 0.7
                           + SAMPLE_TEXTURE2D(_OchreCloudTex, sampler_OchreCloudTex, nuv * 2.7 + 0.31).r * 0.3;
                    // the mist's big shapes (25 Nov 2026): one low octave, so the air parts in soft banks, never in a
                    // fine camouflage dapple, and the drawing's box never shows (its matte is the massif it is painted into)
                    half nb = SAMPLE_TEXTURE2D(_OchreCloudTex, sampler_OchreCloudTex, uv * float2(1.1, 0.55) + float2(0.17 + _OchreWorldTime * 0.003, 0.61)).r;
                    // the sides: every jitter only pulls the edge INWARD, so coverage is exactly 0 on the box's own
                    // border columns (25 Nov: a +-jitter let 10-40 % through at the very edge, a straight line in the sky).
                    // No top margin: the box's top is the screen's top edge, and a fade there only hazed his crown.
                    float2 e = min(uv, 1.0 - uv) - 0.03 + (nb - 0.5) * 0.06;
                    half box = smoothstep(0.0, 0.14, e.x);
                    acov *= box;
                    if (_MistEdge.y > _MistEdge.x)
                    {   // the drifting valley mist at his waist (the video's own matte already dissolves him into an
                        // uneven cloud bank below his hands): 0 on the box's bottom rows whatever the noise, and fully
                        // clear by 0.265 of his height at worst (0.22 typical); his roaring mouth's lowest row is at
                        // 0.316 (measured on the packed laugh_roar), so a laughing mouth is never touched
                        half w = smoothstep(_MistEdge.x, _MistEdge.y, uv.y - 0.05 + (nb - 0.5) * 0.06 + (n - 0.5) * 0.03);
                        acov *= w;
                    }
                    half nr = nb * 0.75 + n * 0.25;
                    half r = smoothstep(nr - 0.28, nr + 0.28, _Reveal * 1.56 - 0.28);
                    acov *= r;
                }
                // Isolated chroma-screen RGB+Alpha videos carry clean despilled edge-dilated pigment, so no silhouette erosion is needed!
                // Simply zero out microscopic H.264 <2% quantization floor dust without chewing a single pixel off real brushwork.
                if (_OchreNight > 0.0)
                {
                    half dustClean = smoothstep(0.02, 0.08, a0);
                    acov *= lerp(1.0, dustClean, (half)_OchreNight);
                }
                if (_Premul > 0.5) tex.rgb *= acov / max(a0, 1e-3);
                tex.a = acov;
                const half edgeHere = fwidth(acov);                      // for the wash's edge below: taken here, before anything is let go
                if (acov <= 0.0) discard;                                // the empty part of the frame round him
                const half4 mainc = input.color * tex;
                const half4 mask = SAMPLE_TEXTURE2D(_MaskTex, sampler_MaskTex, uv);
                const half3 normalTS = UnpackNormal(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, uv));
                SurfaceData2D surfaceData; InputData2D inputData;
                InitializeSurfaceData(mainc.rgb, mainc.a, mask, normalTS, surfaceData);
                InitializeInputData(uv, OchreLightUV(input.lightingUV, input.positionCS), inputData);
                half4 lit = CombinedShapeLightShared(surfaceData, inputData);
                if (_Premul > 0.5) lit.rgb /= max(lit.a, 1e-3);          // grade the colour, not colour x coverage
                half3 c = ToDisplay(lit.rgb);
                half l = dot(c, half3(0.299, 0.587, 0.114));
                c = lerp(l.xxx, c, _Saturation);
                half nk = 1.0 - 0.85 * _OchreNight;                       // at night the band sinks with the light, the haze turns to moonlit air
                c = (c - 0.5 * nk) * _Contrast + 0.5 * nk + _Lift * nk;
                c *= _Brightness;
                // the air: the hour's, and at night the night sky's own colour at this height (NightAir.hlsl; exactly the
                // hour's haze by day)
                half3 air = lerp(_OchreHazeColor.rgb, OchreNightAir(input.worldXY.y, _OchreHazeColor.rgb), _OchreNight);
                c = lerp(c, lerp(_HazeColor.rgb, air, _OchreNight), _Haze);
                if (_CloudShadow > 0.0)
                {   // a cloud's shadow drifting over sunlit stone: dims, then the sun comes back a touch brighter
                    float2 cp = input.worldXY * _OchreCloud.x + _OchreCloud.yz * _OchreCloud.w;
                    half n = SAMPLE_TEXTURE2D(_OchreCloudTex, sampler_OchreCloudTex, cp).r * 0.65
                           + SAMPLE_TEXTURE2D(_OchreCloudTex, sampler_OchreCloudTex, cp * 2.3 + 0.37).r * 0.35;
                    half shade = smoothstep(0.42, 0.7, n);
                    c *= 1.0 + _CloudShadow * (0.3 - shade);
                }
                half m = _Mist * saturate((_MistTop - input.worldXY.y) / max(0.001, _MistTop - _MistBottom));
                c = lerp(c, lerp(_MistColor.rgb, air, 0.85 * _OchreNight), m * m * (3.0 - 2.0 * m));
                if (_Rim > 0.0 && _VideoMix < 1.0)
                {   // warm rim where the relief faces the sun (upper left): the slope of the depth toward the light. The
                    // rest drawing's relief only: over a clip's frame its slopes lie under other features (25 Nov 2026,
                    // the live audit D-01: red-orange lines across the Titan's chin and beard), so it goes with the video
                    half dl = SAMPLE_TEXTURE2D(_ReliefTex, sampler_ReliefTex, uv - float2(_ReliefTexel.x, 0)).r;
                    half dr = SAMPLE_TEXTURE2D(_ReliefTex, sampler_ReliefTex, uv + float2(_ReliefTexel.x, 0)).r;
                    half du = SAMPLE_TEXTURE2D(_ReliefTex, sampler_ReliefTex, uv + float2(0, _ReliefTexel.y)).r;
                    half dd = SAMPLE_TEXTURE2D(_ReliefTex, sampler_ReliefTex, uv - float2(0, _ReliefTexel.y)).r;
                    half facing = saturate(((dr - dl) * 0.8 + (dd - du) * 0.6) * -6.0);
                    half3 rimCol = _RimColor.rgb * lerp(half3(1.0, 1.0, 1.0), half3(0.30, 0.36, 0.52), _OchreNight);   // the moon's rim at night
                    c = lerp(c, max(c, rimCol), facing * _Rim * saturate(dep * 2.0) * (1.0 - _VideoMix));
                }
                // the far air's even haze only: edges and the waist thin out in coverage, never in a pale tint (a
                // tinted half-transparent edge read as a pale band with a straight lower line, 25 Nov 2026)
                c = lerp(c, lerp(_VeilColor.rgb, air, _OchreNight), _Veil);
                // the town's hand on the giants (9 Dec 2026, owner: "the King and Queen should match the town's hand-inked
                // gouache"): the colour deepening just inside a crisp silhouette, as a wash darkens where its pigment pools, and the
                // smooth gradients of a filmed body gathered softly into painted value steps (a gouache wash, not a
                // posterised band: each step has a soft shoulder and only part of the way is taken). Night has its own look below.
                {
                    // the ring (four coverage reads, eight texture reads) runs only within about a pixel of the
                    // silhouette, where the coverage changes between neighbouring pixels: the giants fill much of the frame
                    // and their solid interiors need none of it. Off on Eco (the relief's tier scale)
                    // (edgeHere: how fast the coverage changes, taken above in uniform control flow, before the branch)
                    if (_OchreReliefScale > 0.0 && acov > 0.88 && edgeHere > 0.004)
                    {
                        float2 t = 2.2 * float2(max(_VideoTexel.x, 1.0 / 2048.0), 2.0 * max(_VideoTexel.y, 1.0 / 4096.0));
                        half ring = min(min(CovAt(uv + float2(t.x, 0.0)), CovAt(uv - float2(t.x, 0.0))),
                                        min(CovAt(uv + float2(0.0, t.y)), CovAt(uv - float2(0.0, t.y))));
                        // only a crisp edge is inked: solid here and next to nothing two texels out. A soft matte (fur, the
                        // haze about a head) is left soft, or the line would outline a cloud
                        half inkEdge = smoothstep(0.88, 0.98, acov) * (1.0 - smoothstep(0.08, 0.3, ring));
                        // watercolour's own edge: the pigment pools at the rim of a wash and deepens the colour already there
                        c = lerp(c, c * 0.74, inkEdge * 0.45 * (1.0 - 0.6 * _OchreNight));
                    }
                    half Lg = dot(c, half3(0.299, 0.587, 0.114));
                    half x = Lg * 7.0;
                    half q = (floor(x) + smoothstep(0.3, 0.7, frac(x))) / 7.0;
                    c *= lerp(1.0h, q / max(Lg, (half)1e-3), (half)(0.14 * (1.0 - _OchreNight)) * smoothstep(0.04, 0.12, Lg));
                }
                // Luminous moonlit monumental presence (calibrated to Midnight Watch Over the Aqueduct):
                // keeps King's blue-and-gold damask, Queen's crimson-gold brocade, and both Titans' stone relief crisp and
                // legible across BOTH aqueduct tiers, brushed with a silver-blue moonlit upper rim, with only the lowest ~24%
                // of their robes dissolving naturally into the glowing periwinkle-indigo valley mist above the village roofs.
                // Exact identity at _OchreNight == 0.
                if (_OchreNight > 0.0)
                {
                    half topLit = lerp(0.82, 1.12, smoothstep(0.10, 0.86, uv.y));
                    half3 ng = GiantMoonlit(c) * topLit;
                    // Crisp painterly silver-blue moonlit glaze along upper-right crown, brow, and shoulder silhouettes
                    float2 rimStep = float2(max(_VideoTexel.x, 1.0 / 2048.0), 2.0 * max(_VideoTexel.y, 1.0 / 4096.0)) * 3.6;
                    half covMoon = CovAt(uv + float2(rimStep.x * 0.72, rimStep.y * 0.74));
                    half upperMask = smoothstep(0.28, 0.76, uv.y);
                    half silEdge = saturate(acov - covMoon) * upperMask;
                    ng += half3(0.46, 0.58, 0.86) * silEdge * 0.38;
                    // Soft periwinkle-indigo valley mist pooling gently over the lowest fifth above the village roofs
                    half3 valleyMist = lerp(air, half3(0.27, 0.36, 0.55), 0.65);
                    half lowerMist = lerp(0.54, 0.14, smoothstep(0.04, 0.36, uv.y));
                    ng = lerp(ng, valleyMist, lowerMist);
                    c = lerp(c, ng, _OchreNight);
                }
                return half4(ToLinear(c) * (_Premul > 0.5 ? lit.a : 1.0), lit.a);
            }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode" = "NormalsRendering"}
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
                half _CloudShadow; float _Warp; float4 _WarpRect;
             float _Premul;
                float _Blend; float4 _FlowScale; float4 _LookPivot; float _LookAngle; float4 _LookShift; float _LookDeck;
                float _LookAspect; float _LookRadius; half _Veil; half4 _VeilColor; half _Solid, _Reveal; float4 _MistEdge;
                float _Relief, _ReliefShift, _Rim, _Breath; float4 _ReliefTexel; half4 _RimColor;
                half _VideoMix; float4 _VideoTexel;
             CBUFFER_END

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
                half _CloudShadow; float _Warp; float4 _WarpRect;
             float _Premul;
                float _Blend; float4 _FlowScale; float4 _LookPivot; float _LookAngle; float4 _LookShift; float _LookDeck;
                float _LookAspect; float _LookRadius; half _Veil; half4 _VeilColor; half _Solid, _Reveal; float4 _MistEdge;
                float _Relief, _ReliefShift, _Rim, _Breath; float4 _ReliefTexel; half4 _RimColor;
                half _VideoMix; float4 _VideoTexel;
             CBUFFER_END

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
