// The painted world round the title page: the loggia the page is seen from, the lane, the houses and the sky (ADR 2).
// The surfaces are real; the paint on them is never stretched. Each view of the menu has its own painting, laid on the
// surfaces from the very point it was painted from, so at that point the picture is the painting, pixel for pixel.
// Away from it, whatever that painting could not see comes from the atlas (near) or the sky's cube (far), both made from the
// same paintings. Night is the street's own night (NightVision.hlsl).
Shader "Ochrebound/Menu Shell"
{
    Properties
    {
        [NoScaleOffset] _Atlas("Paint, by surface", 2D) = "grey" {}
        [NoScaleOffset] _Sky("Far paint, by direction", CUBE) = "grey" {}
        [NoScaleOffset] _Titan("The giant who closes the street", 2D) = "black" {}
        [NoScaleOffset] _View0("Painting: Story", 2D) = "black" {}
        [NoScaleOffset] _View1("Painting: Options", 2D) = "black" {}
        [NoScaleOffset] _View2("Painting: Sound Folio", 2D) = "black" {}
        [NoScaleOffset] _View3("Painting: Films and Art", 2D) = "black" {}
        [NoScaleOffset] _Seen("What each painting surely sees (1 / depth)", 2DArray) = "black" {}
        [NoScaleOffset] _Span("What it may see close by (1 / depth, from and to)", 2DArray) = "black" {}
        [NoScaleOffset] _Drift("How freely the clouds go", CUBE) = "black" {}
        [NoScaleOffset] _Life("What stirs in each painting", 2DArray) = "black" {}
        [NoScaleOffset] _Tooth("The paper's own tooth, for walls close by (red); the shade of leaves (green)", 2D) = "grey" {}
        [NoScaleOffset] _Light("What each lamp gives, by surface, and in the room how much of the open air's light", 2D) = "black" {}
        _Page("Which part of that picture is this page's: so high, from there (its topmost quarter belongs to what stands out from the walls)", Vector) = (0.25, 0, 0, 0)
        [NoScaleOffset] _Eyes("The giant's eyes: shut, and on the player", 2D) = "black" {}
        [ToggleUI] _Far("Far", Float) = 0
        [ToggleUI] _Loggia("The masonry round the eye", Float) = 0
        [ToggleUI] _Fixed("Belongs to the street, not to the room", Float) = 0
        [ToggleUI] _Relief("What stands out from a wall: its corners say themselves where the lamps' light on them is kept, and how they stir", Float) = 0
        [NoScaleOffset] _Ripple("Small ripples, as slopes, for the lane's water", 2D) = "linearGrey" {}
        _Walk("Of the yard only the walkway: so deep (m, 0 is all of it)", Float) = 0
        [ToggleUI] _ZWrite("Depth write", Float) = 1
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Cull [_Cull]
        ZWrite [_ZWrite]
        ZTest LEqual
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Pass
        {
            Tags { "LightMode" = "Universal2D" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_local _ MENU_WATER MENU_CLOUD
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #define USE_SHAPE_LIGHT_TYPE_0 0
            #include "Assets/Ochrebound/Shaders/NightVision.hlsl"
            #include "Assets/Ochrebound/Shaders/OchreOrbit.hlsl"
            #include "Assets/Ochrebound/Shaders/MenuWorld.hlsl"
            #include "Assets/Ochrebound/Shaders/MenuGust.hlsl"
            #include "Assets/Ochrebound/Shaders/MenuWater.hlsl"

            TEXTURE2D(_Atlas); SAMPLER(sampler_Atlas); TEXTURE2D(_Light); SAMPLER(sampler_Light); TEXTURECUBE(_Sky); SAMPLER(sampler_Sky); TEXTURE2D(_Titan); SAMPLER(sampler_Titan);
            TEXTURE2D(_View0); TEXTURE2D(_View1); TEXTURE2D(_View2); TEXTURE2D(_View3); SAMPLER(sampler_View0);
            TEXTURE2D_ARRAY(_Seen); SAMPLER(sampler_Seen); TEXTURE2D_ARRAY(_Span); SAMPLER(sampler_Span);
            TEXTURECUBE(_Drift); SAMPLER(sampler_Drift); TEXTURE2D_ARRAY(_Life); SAMPLER(sampler_Life); TEXTURE2D(_Eyes); SAMPLER(sampler_Eyes); TEXTURE2D(_Tooth); SAMPLER(sampler_Tooth);
            CBUFFER_START(UnityPerMaterial)
                float4 _Seen_TexelSize, _Span_TexelSize;
                half _Far, _Cull, _Loggia, _Fixed, _Relief, _ZWrite; float _Walk; float4 _Page;
            CBUFFER_END
            float4x4 _MenuEye0, _MenuEye1, _MenuEye2, _MenuEye3;   // the room's own axes to each painting: u w, v w, w, 1
            float4 _MenuRest;                                       // 1 while the eye is on the very spot it was painted from
            float4 _MenuLine, _MenuSpot;                            // the same, let go of sooner: for a wall's painted outline, and sooner still for one before the sky
            float4x4 _MenuTitan;                                    // the world's axes to the giant's own painting: u w, v w, w

            struct A { float3 positionOS : POSITION; float2 uv : TEXCOORD0; float4 more : TEXCOORD1;
            #if MENU_WATER
                float3 tone : TEXCOORD2;
            #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float4 uv : TEXCOORD0; float3 p : TEXCOORD1; float3 q0 : TEXCOORD2; float3 q1 : TEXCOORD3; float3 q2 : TEXCOORD4; float3 q3 : TEXCOORD5;
            #if MENU_WATER
                half3 tone : TEXCOORD6;      // how much lighter or darker, and of what colour, the painted lane's own water is here than the strip
            #endif
                UNITY_VERTEX_OUTPUT_STEREO };

            #define CLOUD_WAY 7680.0                // from over one end of the land to over the other (m): half an hour of a light wind
            V Vert(A i)
            {
                V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            #if MENU_CLOUD
                // A cloud on its way down the street, six hundred metres up (more: how far round it begins, how far to the side it goes, half its width, its height).
                // It stands upright towards whoever looks, rises out of the haze at the street's first end and goes under in it at the other.
                float gone_ = frac(_MenuClock.z + i.more.x); float3 at_ = float3((gone_ - 0.5) * CLOUD_WAY, i.more.w, i.more.y), look_ = normalize(at_), right_ = normalize(cross(float3(0, 1, 0), look_));
                o.p = at_ + (right_ * i.positionOS.x + cross(look_, right_) * i.positionOS.y) * i.more.z; o.positionCS = TransformWorldToHClip(_WorldSpaceCameraPos + o.p);
                o.uv = float4(i.uv, 0.94 * smoothstep(0.02, 0.17, gone_) * smoothstep(0.98, 0.83, gone_) * lerp(0.6, 1.0, smoothstep(3800.0, 1500.0, length(at_))), 0.0);
                o.q0 = mul((float3x3)_MenuEye0, o.p); o.q1 = mul((float3x3)_MenuEye1, o.p); o.q2 = mul((float3x3)_MenuEye2, o.p); o.q3 = mul((float3x3)_MenuEye3, o.p);
                // nearer than the painted sky, further than anything that stands
                #if UNITY_REVERSED_Z
                    o.positionCS.z = 1e-6 * o.positionCS.w;
                #else
                    o.positionCS.z = (1.0 - 4e-6) * o.positionCS.w;
                #endif
                return o;
            #else
                // leaves and washing stir, each so far (m) and in its own time as its corners say; the paintings do not know of it
                float3 stir = 0.0; if (_Relief > 0.5) stir = MenuBlown(TransformObjectToWorld(i.positionOS), i.more.z, i.more.w, _MenuWind, _MenuAir.x);
                o.p = TransformObjectToWorld(i.positionOS + stir); o.positionCS = TransformWorldToHClip(o.p); o.uv = float4(i.uv, _Relief > 0.5 ? i.more.xy : float2(i.uv.x, i.uv.y * _Page.x + _Page.y));
            #if MENU_WATER
                o.uv.zw = float2(i.more.x, i.more.y * _Page.x + _Page.y); o.tone = i.tone;
            #endif
                // the far world stands so far off that a step to the side cannot move it: only the way you look matters
                float4 w = _Far > 0.5 ? float4(o.p - _WorldSpaceCameraPos, 0.0) : float4(i.positionOS, 1.0);   // the paintings belong to the room, wherever it stands
                if (_Far > 0.5) o.p = w.xyz;
                o.q0 = mul(_MenuEye0, w).xyz; o.q1 = mul(_MenuEye1, w).xyz; o.q2 = mul(_MenuEye2, w).xyz; o.q3 = mul(_MenuEye3, w).xyz;
                // the far world is behind every plane of the street, whatever its distance
                if (_Far > 0.5)
                {
                #if UNITY_REVERSED_Z
                    o.positionCS.z = o.positionCS.z / max(o.positionCS.w, 1e-5) * 1e-4 * o.positionCS.w;
                #else
                    o.positionCS.z = o.positionCS.w * (1.0 - 1e-4 * (1.0 - o.positionCS.z / max(o.positionCS.w, 1e-5)));
                #endif
                }
                return o;
            #endif
            }

            // How far to believe a painting here: it must have seen this surface. Four taps, each its own answer, blended:
            // a depth that is itself blended across an edge belongs to neither side. A painted outline never lies on the
            // surface's own to the pixel, so the map leaves out a narrow band along every outline (nothing is near enough to
            // match what it holds there). On the very spot the painting was made from that band is filled after all: whatever
            // depth is found close by will do. A step to the side and an outline kept there would stand beside its own edge like a ghost, so it is
            // let go of at once, the more so the further off what lies behind it is.
            // Along a wall seen at a slant the depth runs away fast, from one tap of the map to the next by more than the measure allows, and
            // the wall fell into bars, one painted, one not. But 1 / depth lies flat over a flat wall: what each tap should hold is known.
            half Seen(float3 q, float down, float2 uv, float2 gx, float2 gy, float2 gi, int view, half line_)
            {
                float2 t = uv * _Seen_TexelSize.zw - 0.5, f = frac(t); int2 o = int2(floor(t)), m = int2(_Seen_TexelSize.zw) - 1;
                float4 d = float4(LOAD_TEXTURE2D_ARRAY(_Seen, clamp(o, 0, m), view).r, LOAD_TEXTURE2D_ARRAY(_Seen, clamp(o + int2(1, 0), 0, m), view).r,
                                  LOAD_TEXTURE2D_ARRAY(_Seen, clamp(o + int2(0, 1), 0, m), view).r, LOAD_TEXTURE2D_ARRAY(_Seen, clamp(o + 1, 0, m), view).r);
                float inv = down / max(q.z, 1e-3), off = 0.014 * inv + 0.004 * inv * inv;     // the map holds 1 / depth
                float det = gx.x * gy.y - gy.x * gx.y; det = abs(det) < 1e-14 ? 1e14 : 1.0 / det;
                float2 run = clamp(float2(gi.x * gy.y - gi.y * gx.y, gi.y * gx.x - gi.x * gy.x) * det * _Seen_TexelSize.xy, -0.2 * inv, 0.2 * inv);      // how much 1 / depth changes from tap to tap
                float4 should = inv + run.x * float4(-f.x, 1.0 - f.x, -f.x, 1.0 - f.x) + run.y * float4(-f.y, -f.y, 1.0 - f.y, 1.0 - f.y);
                float4 k = _Far > 0.5 ? step(d, 0.012) : step(abs(d - should), off);
                half sure = lerp(lerp(k.x, k.y, f.x), lerp(k.z, k.w, f.x), f.y);
                [branch] if (line_ > 0.0 && sure < 0.999)
                {
                    int2 c = clamp(int2(uv * _Span_TexelSize.zw), 0, int2(_Span_TexelSize.zw) - 1); float2 s = LOAD_TEXTURE2D_ARRAY(_Span, c, view).rg;
                    half may = _Far > 0.5 ? step(s.x, 0.012) : step(s.x - off, inv) * step(inv, s.y + off);
                    sure = max(sure, may * line_);
                }
                return sure;
            }
            // The painting's own frame: soft, and softer still in the sky once the eye has left, where cloud has to turn into other cloud.
            // At rest it stays out of sight (MenuCameraRig, Inside) and may be narrow.
            half Edge(float2 uv, half rest) { float2 e = min(uv, 1.0 - uv) * float2(1.7778, 1.0); return smoothstep(0.0, lerp(_Far > 0.5 ? 0.12 : 0.035, 0.012, rest), min(e.x, e.y)); }
            // A painting that only saw a wall edge-on has next to nothing to say about it: thrown back on it, a hand's breadth of paint is
            // drawn out over metres. How far it is drawn out is the shorter side of a screen pixel laid into the painting, both measured in
            // their own heights (.7 where the eye stands in the painting's own place). Drawn out some three times it begins to give way, and at nine it has given way, to the paint
            // kept on the wall itself, which comes from whoever saw it best.
            half Drawn(float2 gx, float2 gy, half rest)
            {
                float2 k = float2(1.7778, 1.0) * _ScreenParams.y, a = gx * k, b = gy * k; float along = sqrt(max(dot(a, a) + dot(b, b), 1e-9)), side = abs(a.x * b.y - a.y * b.x) / along;
                // On the ways off the film in the children's room the eye stands much closer than any painting's, and everything is drawn out some. What counts
                // there is how much more one way than the other (.5 not at all): the arcade's inner side, which the Films painting only saw along itself, has paint of its own.
                half square = lerp(1.0, smoothstep(0.30, 0.46, side / along), _MenuIn.w);
                return _Far > 0.5 ? 1.0 : max(smoothstep(0.08, 0.26, side) * square, rest);
            }
            // (derivatives are taken before any branch: inside one they are undefined)
            // (The water lies lower than the slab the paintings were measured on. What the painter saw in this direction he saw where his look met that slab, so much nearer to him: `down`.)
            #define PLACE(q, uv, gx, gy, gi, down) float2 uv = q.xy / max(q.z, 1e-3), gx = ddx(uv), gy = ddy(uv); float gi##i = (down) / max(q.z, 1e-3); float2 gi = float2(ddx(gi##i), ddy(gi##i));
            #if MENU_WATER
            #define DOWN(k) ((_MenuHigh[k] - i.p.y) / (_MenuHigh[k] + 0.79))
            #else
            #define DOWN(k) 1.0
            #endif
            // Where the paint is read from is what moves (MenuAir.hlsl); what the painting may cover is asked at the place itself.
            // A painting's alpha is 1 where something stands before the giant and the sky.
            // The channel: the painter's own water goes down it (MenuWater.hlsl). The lights and shades that lie on it, far wider than a stroke, stay where they are:
            // only what a stroke differs from its own surroundings goes along. The mask says where there is water in the painting at the place it is read from.
            #if MENU_WATER
            #define RUNNING(k, q, uv, gx, gy, tex, eye) \
                    [branch] if (water > 0.0 && _MenuFlow.z > 0.0) \
                    { \
                        half3 flow = SAMPLE_TEXTURE2D_LOD(tex, sampler_View0, uv, 5).rgb; half g = 0.0; float3 along = float3(eye._m00, eye._m10, eye._m20); \
                        [unroll] for (int j = 0; j < 4; j++) \
                        { \
                            float3 o_ = q + along * (1.2 * stream.from[j] - 0.6 - stream.d[j] + ripple.x * 0.012); float2 t_ = o_.xy / max(o_.z, 1e-3); half in_ = all(t_ > 0.002) && all(t_ < 0.998) ? SAMPLE_TEXTURE2D_ARRAY_LOD(_Life, sampler_Life, t_, k, 0).g : 0.0; \
                            flow += (half)stream.w[j] * in_ * (SAMPLE_TEXTURE2D_GRAD(tex, sampler_View0, t_, gx * SHARP, gy * SHARP).rgb - SAMPLE_TEXTURE2D_LOD(tex, sampler_View0, t_, 5).rgb); g += (half)(stream.w[j] * stream.w[j]) * in_; \
                        } \
                        s.rgb = lerp(s.rgb, max(flow, 0.0), smoothstep(0.25, 0.9, g) * smoothstep(0.1, 0.6, m.g)); \
                    }
            // A puddle: what it mirrors trembles where the wind goes over it, and hangs still in a lull. The mask is the painter's own water, softer towards its rim.
            #else
            #define RUNNING(k, q, uv, gx, gy, tex, eye) \
                    [branch] if (m.g * tremble.z > 0.01) s.rgb = SAMPLE_TEXTURE2D_GRAD(tex, sampler_View0, st + tremble.xy * m.g, gx * SHARP, gy * SHARP).rgb;
            #endif
            // What stands before the sky in a painting: its alpha says so. The Sound Folio's leaves its hills out, and tells the clouds that go by where they stand
            // in the water's place in its map (it sees no water).
            #if MENU_CLOUD
            #define STANDS(k) (k == 2 ? max(m.g, s.a) : s.a)
            #else
            #define STANDS(k) s.a
            #endif
            // The paintings have their smaller sizes too, so that nothing in them glitters where they are seen small; half a size sharper than
            // the rule asks, which is what the eye takes for the painting's own edge.
            #define SHARP 0.71
            #define PAINTING(k, q, uv, gx, gy, gi, tex, eye, share, rest, line_) \
                [branch] if (share > 0.002 && q.z > 0.02 && all(uv > 0.0) && all(uv < 1.0)) \
                { \
                    half a = Seen(q, DOWN(k), uv, gx, gy, gi, k == 0 ? 4 : at + k, line_) * Edge(uv, rest) * smoothstep(0.0, 0.2, share) * Drawn(gx, gy, rest); \
                    half4 m = SAMPLE_TEXTURE2D_ARRAY_LOD(_Life, sampler_Life, uv, k, 0); float3 w = _Far > 0.5 ? q + mul((float3x3)eye, drift) : q; \
                    float2 st = w.xy / max(w.z, 1e-3) + MenuStir(m, uv, MenuEast[k]); half4 s = SAMPLE_TEXTURE2D_GRAD(tex, sampler_View0, st, gx * SHARP, gy * SHARP); \
                    RUNNING(k, q, uv, gx, gy, tex, eye) \
                    s.rgb *= (1.0 + m.a * _MenuAir.z) * MenuShine(m, uv); glow = lerp(glow, m.a, a); c = lerp(c, s.rgb, _Far > 0.5 ? a : a * s.a); before = lerp(before, STANDS(k), a); leaf = lerp(leaf, k == 2 ? s.a : 0.0, a); \
                }

            // The giant, from his own painting: he breathes, his lids come down over his eyes, and behind them his eyes turn.
            half4 Giant(float2 uv)
            {
                uv += MenuBreathe(uv); half4 g = SAMPLE_TEXTURE2D_LOD(_Titan, sampler_Titan, uv, 0);
                float2 e = float2((uv.x * 2504.0 - 1070.0) / 384.0, ((1.0 - uv.y) * 1668.0 - 226.0) / 128.0);
                [branch] if (_MenuGiant.z + _MenuGiant.w > 0.001 && all(e > 0.0) && all(e < 1.0))
                {
                    e.y = 1.0 - clamp(e.y, 0.004, 0.996);               // shut in the upper half, on the player in the lower
                    if (_MenuGiant.w > 0.5) { half iris = SAMPLE_TEXTURE2D_LOD(_Eyes, sampler_Eyes, float2(e.x, e.y * 0.5), 0).a; g.rgb = SAMPLE_TEXTURE2D_LOD(_Eyes, sampler_Eyes, float2(e.x, e.y * 0.5) - _MenuLook.xy * iris, 0).rgb; }
                    half4 shut = SAMPLE_TEXTURE2D_LOD(_Eyes, sampler_Eyes, float2(e.x, 0.5 + e.y * 0.5), 0); half lid = _MenuGiant.z * 1.24 - 0.12;
                    g.rgb = lerp(g.rgb, shut.rgb, smoothstep(shut.a - 0.12, shut.a + 0.12, lid));
                }
                return g;
            }

            half4 Frag(V i) : SV_Target
            {
            #if MENU_WATER
                // the strip: below, the water from the near stone (0) to the far one (shore); above, the far kerb's inner side
                const float shore = 1.0 - 54.0 / 256.0; float across = saturate(i.uv.y / shore); half water = step(i.p.y, WATER_LINE); Stream stream = MenuStream(across); float2 ripple = MenuRipples(i.p.xz, ddx(i.p.xz), ddy(i.p.xz)) * water, sx_ = ddx(i.uv.xy), sy_ = ddy(i.uv.xy), su_ = i.uv.xy + float2(0.0, ripple.y * 0.006);
                half4 paint = SAMPLE_TEXTURE2D_GRAD(_Atlas, sampler_Atlas, i.uv.xy, sx_, sy_);
                [branch] if (water > 0.0 && _MenuFlow.z > 0.0) { half3 sum = 0.0; [unroll] for (int n = 0; n < 4; n++) sum += (half)stream.w[n] * SAMPLE_TEXTURE2D_GRAD(_Atlas, sampler_Atlas, su_ + float2(stream.from[n] - stream.d[n] / WATER_LONG, 0.0), sx_, sy_).rgb; paint.rgb = max(sum, 0.0); }
                half3 c = paint.rgb * i.tone; half alpha = 1.0;
            #else
                half4 paint = SAMPLE_TEXTURE2D(_Atlas, sampler_Atlas, i.uv.xy); half3 c = paint.rgb; half alpha = paint.a;
            #endif
                // A wall within reach is seen finer than it was painted: there the painting's own grain goes on, two sizes of it, laid on in metres.
                float3 px = ddx(i.p), py = ddy(i.p), face = abs(cross(px, py)); float metre = max(length(px), length(py)); half close = _Far > 0.5 ? 0.0 : smoothstep(1.0 / 450.0, 1.0 / 1500.0, metre);
                float2 at_ = face.x > max(face.y, face.z) ? i.p.zy : face.y > face.z ? i.p.xz : i.p.xy, tx = ddx(at_), ty = ddy(at_);
                close *= saturate(abs(tx.x * ty.y - tx.y * ty.x) / max(metre * metre, 1e-12) * 2.5);      // seen along the wall the tooth would run together into streaks, like wood
            #if MENU_WATER
                close *= 1.0 - water;
            #endif
                [branch] if (close > 0.0)
                {
                    half g = SAMPLE_TEXTURE2D_GRAD(_Tooth, sampler_Tooth, at_ * 2.3, tx * 2.3, ty * 2.3).r + SAMPLE_TEXTURE2D_GRAD(_Tooth, sampler_Tooth, at_.yx * 5.9 + 0.37, tx.yx * 5.9, ty.yx * 5.9).r * 0.8 - 0.9;
                    c *= 1.0 + g * 0.34 * close;
                }
                PLACE(i.q0, uv0, gx0, gy0, gi0, DOWN(0)) PLACE(i.q1, uv1, gx1, gy1, gi1, DOWN(1)) PLACE(i.q2, uv2, gx2, gy2, gi2, DOWN(2)) PLACE(i.q3, uv3, gx3, gy3, gi3, DOWN(3))
                float3 tremble = 0.0;
            #if !MENU_WATER
                [branch] if (_Far < 0.5 && i.p.y < -0.70 && face.y > 0.9 * length(face) && _MenuFlow.z > 0.0)
                {
                    float2 r_ = MenuRipples(i.p.xz * 1.7, px.xz * 1.7, py.xz * 1.7); float paw = 0.5 + 0.5 * sin(i.p.x * 1.1 - i.p.z * 0.7 - _MenuWind.y * 3.0) * sin(i.p.z * 1.9 + _MenuWind.y * 2.0);      // the wind comes down on a puddle here and there
                    tremble = float3(float2(r_.x * 0.5625, r_.y) * (0.0135 * (0.12 + 0.88 * _MenuAir.w * smoothstep(0.15, 0.75, paw))), 1.0);
                }
            #endif
                half4 giant = 0; half before = 1.0, bank = 0.0, glow = 0.0, leaf = 0.0; float3 drift = 0;
                if (_Far > 0.5)
                {
                    float far = length(i.p); drift = MenuDrift(i.p / far, SAMPLE_TEXTURECUBE_LOD(_Drift, sampler_Drift, i.p, 0).r) * far;
                    half4 open_ = SAMPLE_TEXTURECUBE_LOD(_Sky, sampler_Sky, i.p + drift, 0); c = open_.rgb; alpha = 1.0; bank = before = 1.0 - open_.a;      // the far town past the gate stands on this sky too, in its mist
                    // The giant stands before the sky at his own place in the world, as far off as a mountain.
                    float3 t = mul((float3x3)_MenuTitan, i.p); float2 tuv = t.xy / max(t.z, 1e-3);
                    if (t.z > 0.0 && all(tuv > 0.0) && all(tuv < 1.0)) giant = Giant(tuv);
                    // He stands on the horizon like a mountain. Only where the street's own sky still hangs (OchreSkyEnd) would its painted top
                    // edge cut him, a line across the world: there the mist has already taken him.
                    if (i.p.z > 0.0)
                    {
                        half street = 1.0 - smoothstep(0.34, 0.62, i.p.x / i.p.z) * smoothstep(0.04, 0.30, dot(_MenuShare, 1.0));
                        giant.a *= lerp(1.0, smoothstep(_MenuFrame2.x, _MenuFrame2.x + lerp(1.5, 3.6, _OchreNight), i.p.y / i.p.z * _OchreOrbit.z), street);
                    }
                }
                // At the start of the street the painted backdrop stands where the yard is, 9.75 m off, and its foot is a wall of the lower town. The
                // walkway the children stand on is still stone, as deep as it is broad, up to that painted wall. It comes in with the turn.
                if (_Walk > 0.0) { alpha *= smoothstep(_Walk, _Walk - 0.03, i.p.z) * smoothstep(0.02, 0.20, dot(_MenuShare, 1.0)); c *= lerp(1.0, 0.52, smoothstep(_Walk - 0.55, _Walk, i.p.z)); }
                clip(alpha - 0.02);
                // Elsewhere along the street the room and its paintings have come along, and what those paintings show of the start
                // of the street has not. The second four maps know the room and the far world only: nothing of the street, of its
                // people or of the giant is taken from a painting there. They stand where they stand. The Story painting looks down
                // the whole street, so of it the street is never taken: from every step of the way it is the street itself.
                float4 share = _Walk > 0.0 ? 0.0 : _Fixed > 0.5 ? _MenuShare * _MenuHere : _MenuShare, rest = _MenuRest, line_ = _Far > 0.5 ? _MenuSpot : _MenuLine; int at = _MenuHere > 0.5 ? 0 : 4;
                // What stands out from a wall has paint of its own on every side. A painting only knows it as it looked from where he stood: there he
                // has it, to the pixel; as the eye leaves that spot he lets go, or his flat picture of it would lie on the wall behind.
                if (_Relief > 0.5) share = min(share, 0.2 * rest);
                PAINTING(0, i.q0, uv0, gx0, gy0, gi0, _View0, _MenuEye0, share.x, rest.x, line_.x)
                before = max(before, bank);                          // the mist at the giant's foot is in the cube alone
                half land = before;                                  // the far town: it is lit and it darkens like land, not like sky
                PAINTING(1, i.q1, uv1, gx1, gy1, gi1, _View1, _MenuEye1, share.y, rest.y, line_.y)
                PAINTING(2, i.q2, uv2, gx2, gy2, gi2, _View2, _MenuEye2, share.z, rest.z, line_.z)
                PAINTING(3, i.q3, uv3, gx3, gy3, gi3, _View3, _MenuEye3, share.w, rest.w, line_.w)
            #if MENU_CLOUD
                // A cloud goes by before the painted sky and behind all that stands before that sky: the giant, the far town, whatever the painters have in front of them.
                half there = paint.a * i.uv.z * (1.0 - before) * (1.0 - giant.a); clip(there - 0.004);
                return half4(MenuLit(paint.rgb, i.p, 1.0, 0.0, 0.0, 0.0, 0.0, 1.0, 0.0, 0.0), there);
            #endif
                // He stands before every sky, painted or not, and behind whatever the painting has in front of him. Between the leaves of a
                // crown that hangs before him there is no paint at all: there he is himself.
                if (_Far > 0.5) { half him = giant.a * (1.0 - before); c = lerp(c, giant.rgb, him); land = max(land, max(him, leaf)); MenuCloseHere = leaf; } else alpha *= before;
                half3 star = 0.0; [branch] if (_Far > 0.5 && _OchreNight > 0.0) star = MenuStars(i.p);
                [branch] if (_Far > 0.5) return half4(MenuLit(c, i.p, 1.0, glow, land, star, 0.0, 1.0, 0.0, 0.0), alpha);
                // The room is all that belongs to the loggia, sills and all. The lit wall and the lantern next door share one place in the map: inside it is
                // the wall that lights, at the front the lantern.
                bool room = _Page.y > 0.1 && i.p.z < -7.75 && i.p.y > 0.0; half3 warm = 0.0, air = 0.0; half open_ = 1.0, leaves = 0.0;
                [branch] if (_MenuLampMap[0].r > 0.0)
                {
                    half4 l = SAMPLE_TEXTURE2D_LOD(_Light, sampler_Light, i.uv.zw, 0); open_ = l.b;
                    warm = _MenuLampMap[0].rgb * l.r + lerp(_MenuLampMap[2].rgb, _MenuLampMap[1].rgb, (half)saturate((-7.80 - i.p.z) * 1.8)) * l.g + _MenuLampMap[3].rgb * (l.a * l.a);
                }
                [branch] if (room)
                {
                    air = MenuInAir(i.p);
                    [branch] if (_MenuSun.a > 0.0 && face.y > 0.9 * length(face))
                    {
                        // leaves between the sun and whatever lies open to it, floor, sill or ledge, three metres off: two depths of them, each in the wind for itself
                        float2 q = (i.p.xy - float2(_MenuRoom.x, 0.0) - i.p.z * MENU_SUN) / 2.6, w0 = float2(sin(_MenuWind.z + q.y * 5.0), sin(_MenuWind.w + q.x * 4.0)) * (0.010 * _MenuAir.x * (0.5 + _MenuAir.w)), w1 = float2(sin(_MenuWind.y * 6.0 + q.y * 3.0), sin(_MenuWind.z + 1.7)) * (0.014 * _MenuAir.x * (0.5 + _MenuAir.w));
                        half2 k = half2(SAMPLE_TEXTURE2D_LOD(_Tooth, sampler_Tooth, q + w0, 1).g, SAMPLE_TEXTURE2D_LOD(_Tooth, sampler_Tooth, q * 0.77 + 0.31 + w1, 1).g); leaves = saturate(1.25 * max(k.x, 0.8 * k.y));
                    }
                }
            #if MENU_WATER
                // along the stones a thin line of light where the water climbs them, broken and never quite still; above it the kerb is wet for a hand's breadth, a little higher
                // as each ripple passes; and on the water here and there the sun itself, where a ripple is tilted to throw it at the eye
                float lap = 0.5 + 0.5 * sin(i.p.x * 9.0 - _MenuWind.z) * sin(i.p.x * 3.7 + _MenuWind.y); float off_ = (1.0 - across) * WATER_WIDE;
                [branch] if (water > 0.0)
                {
                    half lum = dot(c, half3(0.3, 0.6, 0.1)); c *= 1.0 + 0.9 * (half)clamp(ripple.y * 0.55 + ripple.x * 0.25, -0.35, 0.35);
                    c *= 1.0 - 0.34 * smoothstep(0.085, 0.012, off_); c += (0.30 * lum + 0.02) * smoothstep(0.42, 0.75, 0.5 + ripple.x + 0.35 * lap) * exp(-pow((off_ - 0.016 - 0.012 * lap) / 0.006, 2.0));
                    float2 tilt = MenuStrokes(i.p.xz, px.xz, py.xz); float3 v = normalize(i.p - _WorldSpaceCameraPos), n = normalize(float3(-0.42 * tilt.x, 1.0, -0.42 * tilt.y)), back = v - 2.0 * dot(v, n) * n;
                    float shine = pow(saturate(dot(back, normalize(float3(MENU_SUN, 1.0)))), 260.0); c = lerp(c, half3(1.0, 0.95, 0.83), (half)(0.88 * smoothstep(0.55, 0.85, shine) * _MenuSun.a * smoothstep(0.03, 0.16, lum)));
                    air = MenuWet(i.p + float3(0.5 * ripple.x, 0.0, 0.5 * ripple.y), 0.6 + lum) * (0.7 + 1.6 * abs((half)ripple.x)); open_ = 1.0 - saturate(1.6 * air.r); MenuWetHere = 1.0;
                }
                else c *= lerp(1.0, 0.72, smoothstep(-0.895 + 0.012 * lap, -0.925 + 0.012 * lap, i.p.y));
            #else
                else [branch] if (i.p.y < -0.70 && face.y > 0.9 * length(face)) { air = MenuWet(i.p, dot(c, half3(0.3, 0.6, 0.1))); open_ = 1.0 - saturate(1.6 * air.r); }      // where a fire stands in the wet stone, the night's blue does not
            #endif
                c = MenuLit(c, i.p, 0.0, glow, land, star, warm, open_, air, leaves);
                return half4(c, alpha * MenuLet(i.p, _Loggia > 0.5));
            }
            ENDHLSL
        }
    }
}
