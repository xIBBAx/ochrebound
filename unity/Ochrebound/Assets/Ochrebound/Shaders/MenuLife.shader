// What flies and falls round the title page: birds on real wings about the giant's head and over the belfry, leaves on their way
// down and where they come to lie, dust in the loggia's light, the drops under the aqueduct, butterflies at the flowers, and by night the moths at the lamps and the fireflies. One small mesh; every path is worked out here from the menu's one
// clock (whole rounds of it, so it never jumps), and each is a thing in space: it passes behind and in front as you turn.
//  at:  a bird's stroke: how far out along the wing (-1..1, 0 the body), which side of the stroke, how far along the body; else a corner
//  uv0: kind (0 bird, 1 dust, 2 leaf, 3 drop, 4 and 5 a red and a blue pennant, 6 their cord, 7 a leaf on the channel's water, 8 a wing of a butterfly or a moth, 9 a firefly), its own number 0..1 (a pennant's: which cord), then a bird's (is it the giant's, how much air before it), else the corner 0..1
//  uv1: where (m, the room's axes), how wide it goes      uv2: rounds, how high, how big, wing beats (all per round of the clock); a pennant's: along the cord, how deep it hangs;
//       a drop's: rounds, how high it lands, how big, which piece of it (0 the drop, 1 to 6 what it breaks into, 7 the ring round that, 8 the wet stone); a carried leaf's: rounds, how far it goes, how big;
//       a wing's: rounds, which kind (0 yellow, 1 red, 2 blue, 3 a moth), how long, beats; a firefly's: rounds, how often it shines, how big
Shader "Ochrebound/Menu Life"
{
    Properties { [NoScaleOffset] _Leaf("A fallen leaf", 2D) = "black" {} }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Cull Off ZWrite Off ZTest LEqual
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Pass
        {
            Tags { "LightMode" = "Universal2D" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #define USE_SHAPE_LIGHT_TYPE_0 0
            #include "Assets/Ochrebound/Shaders/NightVision.hlsl"
            #include "Assets/Ochrebound/Shaders/OchreOrbit.hlsl"
            #include "Assets/Ochrebound/Shaders/MenuWorld.hlsl"
            #include "Assets/Ochrebound/Shaders/MenuGust.hlsl"
            TEXTURE2D(_Leaf); SAMPLER(sampler_Leaf);
            float4 _MenuFlock;                  // how far the giant, and the birds about him, have moved from where he was painted

            struct A { float3 at : POSITION; float4 what : TEXCOORD0; float4 place : TEXCOORD1; float4 way : TEXCOORD2; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 p : TEXCOORD1; half4 tint : TEXCOORD2; nointerpolation half kind : TEXCOORD3; UNITY_VERTEX_OUTPUT_STEREO };

            float3 Round(float th, float r, float h, float n) { return float3(r * (cos(th) + 0.16 * sin(3.0 * th + n * 40.0)), h * (sin(2.0 * th + n * 31.0) + 0.35 * sin(5.0 * th + n * 17.0)), r * (0.72 * sin(th) + 0.12 * cos(2.0 * th + n * 23.0))); }

            // Here and there round one place, up and down, and never twice the same way within the clock's round: where a butterfly is, of `wide` metres
            float3 Flit(float t, float n, float rounds)
            {
                const float turn = 6.2831853; float a = turn * (rounds * t + n), b = turn * (floor(rounds * 1.63) * t + n * 7.0), c = turn * (floor(rounds * 2.41) * t + n * 3.0);
                return float3(0.60 * sin(a) + 0.34 * sin(b) + 0.10 * sin(c), 0.30 * sin(b + 1.3) + 0.22 * sin(a + n * 9.0) + 0.09 * sin(turn * floor(rounds * 5.3) * t), 0.52 * cos(a + n * 5.0) + 0.30 * cos(c));
            }

            V Vert(A i)
            {
                V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                const float turn = 6.2831853; float t = _MenuClock.x, n = i.what.y; float3 c = i.place.xyz, p; o.kind = i.what.x; o.uv = i.what.zw; o.tint = 1;
                float3 right = UNITY_MATRIX_V[0].xyz, up = UNITY_MATRIX_V[1].xyz;
                if (i.what.x < 0.5)
                {
                    // round and round, never the same circle; it leans into the turn, beats its wings in bursts and glides between
                    float th = turn * (i.way.x * t + n), go = sign(i.way.x); float3 p0 = Round(th, i.place.w, i.way.y, n), p1 = Round(th + go * 0.03, i.place.w, i.way.y, n);
                    float3 f = normalize(p1 - p0), in_ = normalize(float3(-p0.x, 0.0, -p0.z) + 1e-4), u = normalize(float3(0, 1, 0) + in_ * 0.55), r = normalize(cross(u, f)); u = cross(f, r);
                    float beat = turn * i.way.w * t + n * 50.0, burst = smoothstep(-0.25, 0.45, sin(turn * round(i.way.w * 0.11) * t + n * 90.0));
                    float a1 = 0.16 + burst * 0.72 * sin(beat), a2 = a1 - 0.10 + burst * 0.55 * sin(beat - 1.0), s = abs(i.at.x), e = min(s, 0.45), w = max(s - 0.45, 0.0), g = sign(i.at.x);
                    // each wing is two strokes and the body one, as a painter puts them down: as broad as the wing looks from here, never thinner than a hair
                    float3 q = c + p0 + (r * (g * (e * cos(a1) + w * cos(a2))) + u * (e * sin(a1) + w * sin(a2)) + f * i.at.z) * i.way.z; p = TransformObjectToWorld(q) + (i.what.z > 0.5 ? _MenuFlock.xyz : 0.0);
                    float3 look = p - _WorldSpaceCameraPos, along = s > 0.001 ? r * (g * cos(s > 0.451 ? a2 : a1)) + u * sin(s > 0.451 ? a2 : a1) : f, thin = normalize(cross(look, along) + 1e-5); float hair = length(look) * 1.5 / (abs(UNITY_MATRIX_P[1][1]) * _ScreenParams.y);
                    float chord = s > 0.001 ? lerp(0.135, 0.018, smoothstep(0.25, 1.0, s)) : (i.at.z > 0.0 ? 0.045 : 0.075); float3 broad = s > 0.001 ? f * (chord * i.way.z) : thin * (chord * i.way.z); thin *= dot(thin, broad) < 0.0 ? -1.0 : 1.0;
                    p += (broad + thin * hair) * i.at.y; o.uv = float2(i.at.y, 0.0);
                    half light = saturate(0.35 + 0.65 * dot(normalize(u + r * g * -sin(a1)), normalize(float3(-0.5, 0.75, -0.4))));
                    o.tint = half4(lerp(half3(0.030, 0.022, 0.026), half3(0.115, 0.072, 0.052), light), 1.0 - _OchreNight); o.tint.rgb = lerp(o.tint.rgb, half3(0.36, 0.45, 0.72), i.what.w);
                }
                else if (i.what.x < 1.5)
                {
                    float3 d = float3(sin(turn * (i.way.x * t + n)), 0.7 * sin(turn * ((i.way.x + 2.0) * t + n * 7.0)), cos(turn * ((i.way.x + 1.0) * t + n * 3.0))) * i.place.w; float3 m = TransformObjectToWorld(c + d);
                    float far = length(m - _WorldSpaceCameraPos), wink = 0.5 + 0.5 * sin(turn * (i.way.w * t + n * 11.0));
                    p = m + (right * i.at.x + up * i.at.y) * i.way.z; o.tint = half4(1.0, 0.86, 0.60, 0.62 * wink * wink * smoothstep(0.5, 1.1, far) * smoothstep(9.0, 5.0, far) * (1.0 - 0.8 * _OchreNight));
                }
                else if (i.what.x < 2.5)
                {
                    // down, and with the wind, a metre a second; there it lies on the stones, stirring when a gust goes over it, until one takes it on
                    float each = _MenuClock.y / i.way.x, s = frac(i.way.x * t + n) * each, down = c.y - i.way.y, u = saturate(s / down), a = turn * (3.0 * u + n), b = turn * (2.0 * u + n * 5.0), air = smoothstep(1.0, 0.92, u), off = max(s - each + 2.6, 0.0);
                    float3 q = float3(c.x + abs(i.place.w) * (u * 1.4 + 0.30 * sin(a) * air) + 0.42 * off * off, max(c.y - s, i.way.y) + 0.12 * sin(2.0 * a) * air + 0.05 * off, c.z + i.place.w * 0.4 * sin(b) * air);
                    float h = turn * (n * 3.0) + 0.9 * off + (1.0 - air) * 0.10 * sin(_MenuWind.z + n * 20.0) * MenuGust(q.x); float3 x = float3(cos(a), 0.35 * sin(b), sin(a)), y = cross(float3(sin(b), 0.25, cos(b)), x);
                    x = normalize(lerp(float3(cos(h), 0.05, sin(h)), x, air)); y = normalize(lerp(float3(-sin(h), 0.05, cos(h)), normalize(y), air));
                    p = TransformObjectToWorld(q) + (x * i.at.x + y * i.at.y * 0.62) * (i.way.z * smoothstep(0.0, 0.7, s) * smoothstep(2.6, 1.7, off)); half l = 0.72 + 0.42 * abs(dot(normalize(cross(x, y)), normalize(float3(-0.5, 0.75, -0.4)))); o.tint = half4(l, l, l, 1.0); if (u >= 1.0) o.kind = 2.2;
                }
                else if (i.what.x > 8.5)
                {
                    // a firefly: slowly about its place, a breath of light now and then
                    float3 d = Flit(t, n, i.way.x) * i.place.w; float shine = pow(saturate(sin(turn * (i.way.y * t + n * 13.0))), 2.5) * _OchreNight;
                    p = TransformObjectToWorld(c + d) + (right * i.at.x + up * i.at.y) * (i.way.z * step(0.01, shine)); o.tint = half4(0.80, 1.0, 0.34, shine);
                }
                else if (i.what.x > 7.5)
                {
                    // a butterfly, and by night a moth at the lamp: two wings on one hinge. It beats them a few times and sails, and every beat lifts it
                    bool moth = i.way.y > 2.5; float here = smoothstep(0.35, 0.65, moth ? _OchreNight : 1.0 - _OchreNight), g = sign(i.at.x), big = i.way.z * here;
                    float3 p0 = Flit(t, n, i.way.x), p1 = Flit(t + 0.10 / _MenuClock.y, n, i.way.x), f = (p1 - p0) * i.place.w; f.y *= 0.5; f = normalize(f + float3(1e-4, 0.0, 0.0)); float3 r = normalize(cross(float3(0, 1, 0), f)), u = cross(f, r);
                    float beat = sin(turn * (i.way.w * t + n * 5.0)), on = moth ? 1.0 : smoothstep(-0.5, 0.2, sin(turn * (floor(i.way.x * 3.7) * t + n * 11.0))), a = lerp(0.42, 0.24 + 1.05 * beat, on);
                    float3 q = c + p0 * i.place.w - float3(0.0, 0.22 * on * beat * i.way.z, 0.0) + (r * (g * abs(i.at.x) * cos(a)) + u * (abs(i.at.x) * sin(a)) + f * (0.72 * i.at.y)) * big; p = TransformObjectToWorld(q);
                    half light = 0.80 + 0.32 * abs(dot(normalize(u * cos(a) - r * (g * sin(a))), normalize(float3(-0.5, 0.75, -0.4))));
                    o.tint = half4((moth ? half3(0.46, 0.36, 0.25) : i.way.y > 1.5 ? half3(0.16, 0.27, 0.66) : i.way.y > 0.5 ? half3(0.72, 0.17, 0.030) : half3(0.90, 0.62, 0.13)) * light, moth ? 0.3 : 1.0);
                }
                else if (i.what.x > 6.5)
                {
                    // down the lane with the channel's water (MenuWater.hlsl), now nearer to one stone and now to the other, turning as the water turns it
                    float gone = 0.40 * frac(i.way.x * t + n) * _MenuClock.y / i.way.x, x = c.x + gone, a = n * 40.0 + 0.16 * x + 0.9 * sin(0.37 * x + n * 25.0), rock = turn * round(_MenuClock.y * 0.45) * t + n * 9.0;
                    float3 q = float3(x, c.y + 0.0015 * sin(rock), lerp(-3.966, -4.030, smoothstep(13.6, 28.4, x)) + i.place.w * sin(0.83 * x + n * 31.0));      // the channel's middle (tools/water.py)
                    float3 along = normalize(float3(cos(a), 0.05 * sin(rock), sin(a))), over = normalize(float3(-sin(a), 0.05 * cos(rock * 2.0), cos(a)));
                    p = TransformObjectToWorld(q) + (along * i.at.x + over * i.at.y * 0.62) * (i.way.z * smoothstep(0.0, 2.0, gone) * smoothstep(i.way.y, i.way.y - 3.0, x));
                }
                else if (i.what.x > 3.5)
                {
                    // the cord sways as one, each pennant swings from it and flaps the more the further down; the one to the house is only strung where the house is
                    float k = i.at.z, run = i.what.y; float3 d = i.way.xyz, out_ = normalize(cross(d, float3(0, 1, 0)) + 1e-5); out_ *= out_.x < 0.0 ? -1.0 : 1.0; float gust = 0.30 + 0.70 * _MenuAir.w;      // out_: the side the wind takes them to
                    float3 q = c + (out_ * sin(turn * (round(_MenuClock.y * 0.31) * t + run * 0.41)) + float3(0, 0.45, 0) * sin(turn * (round(_MenuClock.y * 0.23) * t + run * 0.77))) * (0.055 * gust * 4.0 * k * (1.0 - k)); half shade = 1.0;
                    if (i.what.x < 5.5)
                    {
                        float v = i.at.y, w0 = turn * (round(_MenuClock.y * 0.83) * t + k * 1.9 + run * 0.3), w1 = turn * (round(_MenuClock.y * 1.57) * t + k * 3.1);
                        float swing = (0.05 + 0.50 * gust + 0.30 * gust * sin(w0)) * v, flap = 0.10 * gust * v * sin(w1 - 4.2 * v + 1.3 * i.at.x); float3 down = float3(0, -cos(swing), 0) + out_ * sin(swing);
                        q += d * (i.at.x * i.place.w) + down * (v * i.way.w) + out_ * (flap * i.way.w * 1.4) + d * (0.06 * i.way.w * v * sin(w0 + 1.1)); shade = 0.97 + 0.16 * sin(swing) + 0.55 * gust * v * 0.3 * cos(w1 - 4.2 * v + 1.3 * i.at.x);
                    }
                    p = TransformObjectToWorld(q); if (i.what.x > 5.5) { float3 look = p - _WorldSpaceCameraPos; p += normalize(cross(look, d) + 1e-5) * (i.at.y * max(i.place.w, length(look) * 0.75 / (abs(UNITY_MATRIX_P[1][1]) * _ScreenParams.y * 0.5))); }
                    if (run > 0.5 && run < 1.5 && _MenuHere < 0.5) p = TransformObjectToWorld(c);
                    o.tint = half4(shade, i.place.w, i.way.w, run);
                }
                else
                {
                    // a drop hangs from its leaf and swells, lets go, falls as things fall and breaks on the lane. How long it waits is new every time; s is 0 as it lets go
                    float r = i.way.x * t + n, k = fmod(floor(r + 1e-4), i.way.x), each = _MenuClock.y / i.way.x; float3 h = frac(sin(float3(k * 12.99 + n * 78.2, k * 39.3 + n * 11.1, k * 73.2 + n * 52.2)) * 43758.5453);
                    float deep = c.y - i.way.y, fall = sqrt(deep / 4.905), swell = lerp(0.7, 2.3, h.x), s = frac(r) * each - swell - h.y * max(each - swell - fall - 0.5, 0.0), piece = i.way.w; float3 land = float3(c.x, i.way.y + 0.004, c.z); o.tint = half4(0.80, 0.88, 1.0, 0.85);
                    float pixel = length(c + float3(0.0, -4.905 * s * s, 0.0) - _WorldSpaceCameraPos + TransformObjectToWorld(float3(0, 0, 0))) / (abs(UNITY_MATRIX_P[1][1]) * _ScreenParams.y);
                    if (piece < 0.5)
                    {
                        float down = s > 0.0 ? 4.905 * s * s : 0.0, big = i.way.z * smoothstep(-swell, -0.1, s) * step(down, deep), wide = max(big, pixel), len = max(wide, min(0.07 * max(s, 0.0), 0.075));
                        float3 q = TransformObjectToWorld(c - float3(0.0, down + big, 0.0)), side = normalize(cross(float3(0, 1, 0), q - _WorldSpaceCameraPos)); p = q + (side * (i.at.x * wide) + float3(0, i.at.y * len, 0)) * step(1e-5, big); o.tint.a *= big / wide;
                    }
                    else if (piece < 6.5)
                    {
                        s -= fall; float a = 1.05 * piece + turn * h.z, high = (0.8 + 0.9 * frac(h.z * 7.0 + piece * 0.37)) * s - 4.905 * s * s, out_ = (0.25 + 0.45 * frac(h.x * 5.0 + piece * 0.61)) * s, big = i.way.z * 0.36 * step(0.0, s) * step(0.0, high), wide = max(big, pixel);
                        p = TransformObjectToWorld(land + float3(cos(a) * out_, high, sin(a) * out_)) + (right * i.at.x + up * i.at.y) * (wide * step(1e-5, big)); o.tint.a *= big / wide;
                    }
                    else if (piece < 7.5) { s -= fall; p = TransformObjectToWorld(land) + float3(i.at.x, 0.0, i.at.y) * ((0.015 + 0.30 * s) * step(0.0, s) * step(s, 0.4)); o.tint.a = 0.55 * saturate(1.0 - s / 0.4); o.kind = 3.2; }
                    else { p = TransformObjectToWorld(land - float3(0.0, 0.001, 0.0)) + float3(i.at.x, 0.0, 0.8 * i.at.y) * 0.19; o.tint = half4(0.035, 0.022, 0.026, 0.42); o.kind = 3.4; }
                }
                o.p = p; o.positionCS = TransformWorldToHClip(p); return o;
            }

            half4 Frag(V i) : SV_Target
            {
                half4 c = i.tint; float2 q = i.uv * 2.0 - 1.0; half4 leaf = SAMPLE_TEXTURE2D(_Leaf, sampler_Leaf, i.uv);
                if (i.kind > 3.5 && i.kind < 6.5)
                {
                    float fine = max(length(fwidth(i.p)), 1e-4) * 0.7, cloth = 0.955 + 0.045 * sin(i.uv.x * 9.0 + i.uv.y * 5.0 + i.tint.a * 7.0) * sin(i.uv.y * 11.0 - i.uv.x * 4.0) + 0.03 * sin(i.uv.x * 41.0) * sin(i.uv.y * 57.0);
                    half3 dye = SRGBToLinear(i.kind > 5.5 ? half3(0.56, 0.40, 0.25) : i.kind > 4.5 ? half3(0.32, 0.36, 0.63) : half3(0.81, 0.32, 0.16)), ink = SRGBToLinear(half3(0.20, 0.11, 0.10));
                    float away_ = i.kind > 5.5 ? (1.0 - abs(i.uv.x)) * 0.017 : min((1.0 - i.uv.y - abs(i.uv.x)) * i.tint.g, i.uv.y * i.tint.b), line_ = i.kind > 5.5 ? 0.004 : 0.0085;
                    return half4(MenuLit(lerp(ink, dye * i.tint.r * cloth, smoothstep(line_ - fine, line_ + fine, away_)), i.p, 0.0, 0.0), 1.0);
                }
                if (i.kind > 8.5)
                {
                    // its light is its own: a small bright heart, and round it what the air has of it
                    float r = dot(q, q); half a = (half)((exp(-90.0 * r) + 0.20 * exp(-7.0 * r)) * saturate(1.0 - r)) * c.a; clip(a - 0.004); return half4(MenuLit(lerp(c.rgb, half3(1.0, 1.0, 0.72), (half)exp(-160.0 * r)), i.p, 0.0, 1.0), a);
                }
                if (i.kind > 7.5)
                {
                    // the fore wing, long and swept forward, over the round hind wing; a dark hem on both, the body between them
                    float2 w0 = i.uv - float2(0.50, 0.70), w1 = i.uv - float2(0.38, 0.32); w0 = float2(0.90 * w0.x + 0.43 * w0.y, -0.43 * w0.x + 0.90 * w0.y); float d0 = length(w0 / float2(0.55, 0.23)) - 1.0, d1 = length(w1 / float2(0.40, 0.30)) - 1.0, d = min(d0 * 0.30, d1 * 0.34), fine = max(fwidth(d), 1e-4);
                    half hem = smoothstep(-0.055 - fine, -0.035 + fine, d0 < d1 ? d0 * 0.30 : d1 * 0.34) * c.a, body = smoothstep(0.075 + fine, 0.055, i.uv.x) * step(abs(i.uv.y - 0.52), 0.40), spot = smoothstep(0.10, 0.06, length(i.uv - float2(0.62, 0.74))) * c.a;
                    half3 wing = lerp(c.rgb, half3(0.035, 0.022, 0.020), max(max(hem * 0.85, 0.6 * spot), body)); half a = max((half)smoothstep(fine, -fine, d), body); clip(a - 0.02); return half4(MenuLit(wing, i.p, 0.0, 0.0), a);
                }
                if (i.kind > 6.5 || (i.kind > 2.1 && i.kind < 2.5))
                {
                    // the leaf, and the dark it keeps from the water (or the stones) under its edge
                    half under = 0.5 * SAMPLE_TEXTURE2D(_Leaf, sampler_Leaf, i.uv + float2(0.03, 0.07)).a * (1.0 - leaf.a), whole = leaf.a + under; c = half4(lerp(i.kind > 6.5 ? half3(0.012, 0.018, 0.045) : half3(0.030, 0.016, 0.020), leaf.rgb * 0.92 * i.tint.rgb, leaf.a / max(whole, 1e-3)), whole);
                }
                float ring = length(q), about = atan2(q.y, q.x);
                if (i.kind > 3.3 && i.kind < 3.5) c.a *= smoothstep(1.0, 0.72, ring / (0.80 + 0.10 * sin(3.0 * about + 1.0) + 0.07 * sin(5.0 * about + 2.0)));
                else if (i.kind > 3.1 && i.kind < 3.3) c.a *= exp(-pow((ring - 0.82) / 0.13, 2.0));
                float edge = max(fwidth(i.uv.x), 1e-4); if (i.kind < 0.5) c.a *= saturate((1.0 - abs(i.uv.x)) / (1.4 * edge));
                else if (i.kind > 2.5) c.a *= i.kind < 3.05 ? saturate(1.0 - q.x * q.x) * saturate(1.0 - q.y * q.y) : 1.0;
                else if (i.kind > 1.5 && i.kind < 2.1) { c.rgb *= leaf.rgb; c.a *= leaf.a; }
                else if (i.kind > 0.5 && i.kind < 1.5) c.a *= exp(-4.5 * dot(q, q)) * saturate(2.0 - 2.0 * dot(q, q));
                clip(c.a - 0.004);
                return half4(MenuLit(c.rgb, i.p, i.kind < 0.5 ? 1.0 : 0.0, 0.0, 1.0, 0.0), c.a);
            }
            ENDHLSL
        }
    }
}
