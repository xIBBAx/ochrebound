// The valley seen THROUGH the far aqueduct's arches (2 Dec 2026, owner: "a mixture of an actual 2d and 3d blend so
// that it realistically looks like 2.5D ... the bridge especially should look all over the same").
//
// The sprite is a window mask that lives on the aqueduct's own plane (Plane L2): its alpha is the arch openings, so the
// windows never slide against the stone. What shows inside them is a separate painting, the land behind the aqueduct,
// sampled as if it lay on a deeper plane: world = F_view * (camera - ref) + local. Seen from the aqueduct's plane that is
// a shift of (F_view - F_plane) * (camera - ref), so as the children walk the valley slides behind the piers at its own
// depth, like a real view through a real arcade. One texture fetch for the mask, one for the view: WebGL-safe.
//
// After the shift, the fragment is lit and graded exactly as Ochrebound/WorldLit lights a painted plane (URP 2D lights,
// the neutral value band, the drifting cloud shadow at the view's own depth), so every Hour of the Quarter reaches the
// valley the same way it reaches the stone around it.
Shader "Ochrebound/ArchView"
{
    Properties
    {
        _MainTex("Window mask (alpha = the arch openings)", 2D) = "white" {}
        _ViewTex("The land behind (RGB)", 2D) = "white" {}
        _ArchRect("Mask rect on its plane (x0, y0, w, h metres)", Vector) = (0, 0, 1, 1)
        _ViewRect("View rect at the reference camera (x0, y0, w, h metres, the plane's local space)", Vector) = (0, 0, 1, 1)
        _ViewParallax("x, y = F_view - F_plane; z, w = reference camera", Vector) = (0.12, 0.12, 0, 0)
        _ViewFade("Cloud-shadow fade of the view's depth (0 near .. 1 none)", Range(0, 1)) = 0.65
        _CloudShadow("Dappled cloud shadow (0 = none)", Range(0, 0.3)) = 0.075
        [HideInInspector] _ParallaxF("Parallax plane (factor xy, cloud-shadow fade z)", Vector) = (0, 0, 0, 0)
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
            #pragma vertex ViewVertex
            #pragma fragment ViewFragment
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/ShapeLightShared.hlsl"
            #pragma multi_compile_instancing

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

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/CombinedShapeLightShared.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_ViewTex); SAMPLER(sampler_ViewTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float4 _ArchRect, _ViewRect, _ViewParallax, _ParallaxF;
                half _ViewFade, _CloudShadow;
            CBUFFER_END
            float _OchreCloudCut;
            float _OchreWorldTime;
            float _OchreAtmoScale;
            float _OchreAtmoMotion;
            half4 _OchreHazeColor;
            half4 _OchreSunColor;
            half _OchreLightning;
            float _OchreRainAmount;     // Silver Overcast's far shower (MountainAtmosphere: 0 in every other hour and on Eco)
            float _OchreVistaRise;      // the High Parapet crane's rise (VistaOverlookZone): planes drop (1 - f) R, so the view shifts by its depth's share
            float4 _OchreCloud;
            TEXTURE2D(_OchreCloudTex); SAMPLER(sampler_OchreCloudTex);
            #include "Assets/Ochrebound/Shaders/OchreOrbit.hlsl"
            #include "Assets/Ochrebound/Shaders/NightVision.hlsl"   // _OchreNight and the moonlit eye
            #include "Assets/Ochrebound/Shaders/NightAir.hlsl"      // at night the air is the night sky's own colour

            Varyings ViewVertex(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);
                o.positionCS = TransformObjectToHClip(input.positionOS);
                o.uv = input.uv;
                o.lightingUV = half2(ComputeScreenPos(o.positionCS / o.positionCS.w).xy);
                o.color = input.color * _Color * unity_SpriteColor;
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

            half4 ViewFragment(Varyings input) : SV_Target
            {
                half win = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv).a * input.color.a;
                clip(win - 0.002);
                // the fragment on the aqueduct's plane, then the point of the land behind that lines up with it now
                float2 local = _ArchRect.xy + input.uv * _ArchRect.zw;
                float2 cam = OchreEyeThrough(input.worldXY, OchreEyeXY(), 1.0 - _ParallaxF.x) + float2(0.0, _OchreVistaRise) - _ViewParallax.zw;
                float2 q = local - _ViewParallax.xy * cam;
                float2 vuv = saturate((q - _ViewRect.xy) / _ViewRect.zw);
                half3 view = SAMPLE_TEXTURE2D(_ViewTex, sampler_ViewTex, vuv).rgb * input.color.rgb;

                SurfaceData2D surfaceData;
                InputData2D inputData;
                // the planes' own light mask (mask_r: R = in the sun, G = 0 so the heroes' rim light never washes the far land)
                InitializeSurfaceData(view, win, half4(1, 0, 0, 1), half3(0, 0, 1), surfaceData);
                InitializeInputData(input.uv, OchreLightUV(input.lightingUV, input.positionCS), inputData);
                half4 lit = CombinedShapeLightShared(surfaceData, inputData);

                half3 c = ToDisplay(lit.rgb);
                // Intermediate-depth Kharuvethal valley mist (Factor 0.82, halfway between distant valley 0.88 and stone piers 0.76):
                // creates three distinct 2.5D depth planes inside every upper and lower aqueduct arch at zero extra draw calls.
                if (_OchreAtmoScale > 0.01)
                {
                    float2 midQ = local - (_ViewParallax.xy * 0.5) * cam;
                    float mt = _OchreWorldTime * _OchreAtmoMotion;
                    float2 mu1 = midQ * float2(0.055, 0.19) + float2(-mt * 0.0085, sin(mt * 0.05) * 0.018);
                    float2 mu2 = midQ * float2(0.115, 0.34) + float2(-mt * 0.014 + 0.37, 0.19);
                    half m1 = SAMPLE_TEXTURE2D(_OchreCloudTex, sampler_OchreCloudTex, mu1).r;
                    half m2 = SAMPLE_TEXTURE2D(_OchreCloudTex, sampler_OchreCloudTex, mu2).r;
                    half wisp = smoothstep(0.28, 0.86, m1 * 0.65 + m2 * 0.35);
                    // Pools softly in the deep valley (lower arches) and ribbons gently up into the upper arches; clears near the sky
                    half lowBand = smoothstep(0.74, 0.18, vuv.y);
                    half midRibbon = smoothstep(0.84, 0.52, vuv.y) * smoothstep(0.16, 0.44, vuv.y) * 0.48;
                    half mistAmt = saturate((lowBand * 0.30 + midRibbon * 0.22) * (0.42 + 0.58 * wisp) * _OchreAtmoScale);
                    half3 dayMist = lerp(_OchreHazeColor.rgb, saturate(_OchreSunColor.rgb * 1.35 + half3(0.36, 0.34, 0.30)), 0.26 * wisp);
                    half3 nightMist = lerp(half3(0.22, 0.31, 0.51), half3(0.36, 0.45, 0.65), wisp);
                    half3 mistTint = lerp(dayMist, nightMist, _OchreNight);
                    half nightMistGain = lerp(1.0, 1.55, _OchreNight);
                    c = lerp(c, mistTint, saturate(mistAmt * nightMistGain));
                }
                // Silver Overcast: showers falling in the far valley, drawn in the view's own space (q), so a shaft slides behind
                // the piers at the valley's depth like the land it falls on (2 Dec 2026; a curtain on Plane L1 was covered by
                // this very painting wherever the arches are). Slanted shafts every ~9 m drifting with the clouds, each its own
                // width and weight; full through both tiers, thinning only at the valley floor; long falling streaks.
                if (_OchreRainAmount > 0.001)
                {
                    float rt = _OchreWorldTime * _OchreAtmoMotion;
                    const float P = 9.0, Slant = 0.22;
                    float yTop = _ViewRect.y + _ViewRect.w;
                    float sx = q.x - Slant * (q.y - yTop) + rt * 0.045;       // shafts drift west with the cloud layer
                    float u = sx / P + 0.5;
                    float cell = floor(u);
                    float h = frac(sin(cell * 12.9898 + 4.1) * 43758.5453);
                    float d = abs(frac(u) - 0.5) * P;                           // metres from this shaft's axis
                    float halfW = lerp(0.9, 1.7, h);
                    half shaft = smoothstep(halfW + 1.1, halfW * 0.35, d) * lerp(0.55, 1.0, frac(h * 7.31));
                    // full through both tiers (upper arcade ~0.58-0.92 of the view, lower ~0.16-0.49), thinning only at the
                    // valley floor: a shaft seen in an upper arch carries on in the arch below it
                    half vert = smoothstep(0.02, 0.24, vuv.y);
                    float2 su = float2(sx * 1.9, q.y * 0.16 + rt * 0.065);      // ~0.4 m/s down: a far shower falls slowly to the eye
                    half sn = SAMPLE_TEXTURE2D(_OchreCloudTex, sampler_OchreCloudTex, su).r * 0.6
                            + SAMPLE_TEXTURE2D(_OchreCloudTex, sampler_OchreCloudTex, su * float2(2.3, 1.7) + 0.41).r * 0.4;
                    half streak = smoothstep(0.34, 0.74, sn);
                    half rainAmt = saturate(_OchreRainAmount * shaft * vert * (0.4 + 0.6 * streak) * 0.85);
                    half3 rainTint = lerp(_OchreHazeColor.rgb, half3(0.44, 0.50, 0.58), 0.55);
                    c = lerp(c, rainTint, rainAmt);
                }
                if (_CloudShadow > 0.0)
                {   // the same drifting dapple WorldLit lays on a plane, riding with the view at its own depth
                    float2 planeXY = input.worldXY - (_ParallaxF.xy + _ViewParallax.xy) * OchreEyeXY();
                    float2 cp = planeXY * _OchreCloud.x + _OchreCloud.yz * _OchreCloud.w;
                    half n = SAMPLE_TEXTURE2D(_OchreCloudTex, sampler_OchreCloudTex, cp).r * 0.65
                           + SAMPLE_TEXTURE2D(_OchreCloudTex, sampler_OchreCloudTex, cp * 2.3 + 0.37).r * 0.35;
                    half shade = smoothstep(0.42, 0.7, n);
                    c *= 1.0 + _CloudShadow * (1.0 - _OchreCloudCut) * (1.0 - _ViewFade) * (0.3 - shade);
                }
                // Luminous moonlit midnight valley behind the aqueduct arches (calibrated to Midnight Watch Over the Aqueduct):
                // deep royal-indigo distant hills in the upper arches transitioning into glowing periwinkle-indigo valley mist
                // pooling richly through the lower arches above the village roofs. Exact identity at _OchreNight == 0.
                if (_OchreNight > 0.0)
                {
                    half3 nAir = OchreNightAir(input.worldXY.y, _OchreHazeColor.rgb);
                    c = lerp(c, OchreMoonlit(c) * 0.88, 0.82 * _OchreNight);
                    half lowPool = smoothstep(0.56, 0.06, vuv.y);
                    half3 valleyGlow = lerp(nAir, half3(0.27, 0.36, 0.56), lowPool * 0.72);
                    half airShare = lerp(0.38, 0.54, lowPool);
                    c = lerp(c, valleyGlow, airShare * _OchreNight);
                }
                return half4(ToLinear(c), lit.a);
            }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" "Queue"="Transparent" "RenderType"="Transparent"}
            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"
            #pragma vertex UnlitViewVertex
            #pragma fragment UnlitViewFragment
            #pragma multi_compile_instancing

            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_ViewTex); SAMPLER(sampler_ViewTex);
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float4 _ArchRect, _ViewRect, _ViewParallax, _ParallaxF;
                half _ViewFade, _CloudShadow;
            CBUFFER_END
            float _OchreVistaRise;

            Varyings UnlitViewVertex(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);
                o.positionCS = TransformObjectToHClip(input.positionOS);
                o.uv = input.uv;
                o.color = input.color * _Color * unity_SpriteColor;
                return o;
            }

            half4 UnlitViewFragment(Varyings input) : SV_Target
            {
                half win = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv).a * input.color.a;
                float2 local = _ArchRect.xy + input.uv * _ArchRect.zw;
                float2 q = local - _ViewParallax.xy * (_WorldSpaceCameraPos.xy + float2(0.0, _OchreVistaRise) - _ViewParallax.zw);
                float2 vuv = saturate((q - _ViewRect.xy) / _ViewRect.zw);
                return half4(SAMPLE_TEXTURE2D(_ViewTex, sampler_ViewTex, vuv).rgb * input.color.rgb, win);
            }
            ENDHLSL
        }
    }
}
