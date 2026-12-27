// What flies and falls round the title page: birds on real wings about the giant's head and over the belfry, leaves on their way
// down, dust in the loggia's light, the drops under the aqueduct. One small mesh; every path is worked out here from the menu's one
// clock (whole rounds of it, so it never jumps), and each is a thing in space: it passes behind and in front as you turn.
//  at:  a bird's stroke: how far out along the wing (-1..1, 0 the body), which side of the stroke, how far along the body; else a corner
//  uv0: kind (0 bird, 1 dust, 2 leaf, 3 drop, 4 and 5 a red and a blue pennant, 6 their cord), its own number 0..1 (a pennant's: which cord), then a bird's (is it the giant's, how much air before it), else the corner 0..1
//  uv1: where (m, the room's axes), how wide it goes      uv2: rounds, how high, how big, wing beats (all per round of the clock); a pennant's: along the cord, how deep it hangs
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
            TEXTURE2D(_Leaf); SAMPLER(sampler_Leaf);
            float4 _MenuClock;                  // x 0..1 round the clock, y its length in seconds
            float4 _MenuFlock;                  // how far the giant, and the birds about him, have moved from where he was painted

            struct A { float3 at : POSITION; float4 what : TEXCOORD0; float4 place : TEXCOORD1; float4 way : TEXCOORD2; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 p : TEXCOORD1; half4 tint : TEXCOORD2; nointerpolation half kind : TEXCOORD3; UNITY_VERTEX_OUTPUT_STEREO };

            float3 Round(float th, float r, float h, float n) { return float3(r * (cos(th) + 0.16 * sin(3.0 * th + n * 40.0)), h * (sin(2.0 * th + n * 31.0) + 0.35 * sin(5.0 * th + n * 17.0)), r * (0.72 * sin(th) + 0.12 * cos(2.0 * th + n * 23.0))); }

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
                    o.tint = half4(lerp(half3(0.030, 0.022, 0.026), half3(0.115, 0.072, 0.052), light), 1.0); o.tint.rgb = lerp(o.tint.rgb, half3(0.36, 0.45, 0.72), i.what.w);
                }
                else if (i.what.x < 1.5)
                {
                    float3 d = float3(sin(turn * (i.way.x * t + n)), 0.7 * sin(turn * ((i.way.x + 2.0) * t + n * 7.0)), cos(turn * ((i.way.x + 1.0) * t + n * 3.0))) * i.place.w; float3 m = TransformObjectToWorld(c + d);
                    float far = length(m - _WorldSpaceCameraPos), wink = 0.5 + 0.5 * sin(turn * (i.way.w * t + n * 11.0));
                    p = m + (right * i.at.x + up * i.at.y) * i.way.z; o.tint = half4(1.0, 0.86, 0.60, 0.62 * wink * wink * smoothstep(0.5, 1.1, far) * smoothstep(9.0, 5.0, far) * (1.0 - 0.8 * _OchreNight));
                }
                else if (i.what.x < 2.5)
                {
                    float u = frac(i.way.x * t + n), a = turn * (3.0 * u + n), b = turn * (2.0 * u + n * 5.0), show = smoothstep(0.0, 0.06, u) * smoothstep(1.0, 0.95, u);
                    float3 q = c + float3(i.place.w * (u * 1.4 + 0.30 * sin(a)), -i.way.y * u + 0.12 * sin(2.0 * a), i.place.w * 0.4 * sin(b));
                    float3 x = float3(cos(a), 0.35 * sin(b), sin(a)), y = normalize(cross(float3(sin(b), 0.25, cos(b)), x)); x = normalize(x);
                    p = TransformObjectToWorld(q) + (x * i.at.x + y * i.at.y * 0.62) * (i.way.z * show); half l = 0.72 + 0.42 * abs(dot(normalize(cross(x, y)), normalize(float3(-0.5, 0.75, -0.4)))); o.tint = half4(l, l, l, 1.0);
                }
                else if (i.what.x > 3.5)
                {
                    // the cord sways as one, each pennant swings from it and flaps the more the further down; the one to the house is only strung where the house is
                    float k = i.at.z, run = i.what.y; float3 d = i.way.xyz, out_ = normalize(cross(d, float3(0, 1, 0)) + 1e-5); float gust = 0.55 + 0.45 * sin(turn * (round(_MenuClock.y * 0.071) * t + run * 0.37));
                    float3 q = c + (out_ * sin(turn * (round(_MenuClock.y * 0.31) * t + run * 0.41)) + float3(0, 0.45, 0) * sin(turn * (round(_MenuClock.y * 0.23) * t + run * 0.77))) * (0.055 * gust * 4.0 * k * (1.0 - k)); half shade = 1.0;
                    if (i.what.x < 5.5)
                    {
                        float v = i.at.y, w0 = turn * (round(_MenuClock.y * 0.83) * t + k * 1.9 + run * 0.3), w1 = turn * (round(_MenuClock.y * 1.57) * t + k * 3.1);
                        float swing = (0.22 + 0.34 * gust * sin(w0)) * v, flap = 0.10 * gust * v * sin(w1 - 4.2 * v + 1.3 * i.at.x); float3 down = float3(0, -cos(swing), 0) + out_ * sin(swing);
                        q += d * (i.at.x * i.place.w) + down * (v * i.way.w) + out_ * (flap * i.way.w * 1.4) + d * (0.06 * i.way.w * v * sin(w0 + 1.1)); shade = 0.97 + 0.16 * sin(swing) + 0.55 * gust * v * 0.3 * cos(w1 - 4.2 * v + 1.3 * i.at.x);
                    }
                    p = TransformObjectToWorld(q); if (i.what.x > 5.5) { float3 look = p - _WorldSpaceCameraPos; p += normalize(cross(look, d) + 1e-5) * (i.at.y * max(i.place.w, length(look) * 0.75 / (abs(UNITY_MATRIX_P[1][1]) * _ScreenParams.y * 0.5))); }
                    if (run > 0.5 && run < 1.5 && _MenuHere < 0.5) p = TransformObjectToWorld(c);
                    o.tint = half4(shade, i.place.w, i.way.w, run);
                }
                else
                {
                    float u = frac(i.way.x * t + n), s = u * _MenuClock.y / i.way.x, len = i.way.z * (2.0 + 9.0 * u); float3 q = TransformObjectToWorld(c - float3(0.02 * sin(n * 90.0) * u, 4.9 * s * s, 0.02 * cos(n * 70.0) * u)), side = normalize(cross(float3(0, 1, 0), q - _WorldSpaceCameraPos));
                    p = q + side * (i.at.x * i.way.z) + float3(0, i.at.y * len, 0); o.tint = half4(0.80, 0.88, 1.0, 0.80 * smoothstep(1.0, 0.7, u));
                }
                o.p = p; o.positionCS = TransformWorldToHClip(p); return o;
            }

            half4 Frag(V i) : SV_Target
            {
                half4 c = i.tint; float2 q = i.uv * 2.0 - 1.0; half4 leaf = SAMPLE_TEXTURE2D(_Leaf, sampler_Leaf, i.uv);
                if (i.kind > 3.5)
                {
                    float fine = max(length(fwidth(i.p)), 1e-4) * 0.7, cloth = 0.955 + 0.045 * sin(i.uv.x * 9.0 + i.uv.y * 5.0 + i.tint.a * 7.0) * sin(i.uv.y * 11.0 - i.uv.x * 4.0) + 0.03 * sin(i.uv.x * 41.0) * sin(i.uv.y * 57.0);
                    half3 dye = SRGBToLinear(i.kind > 5.5 ? half3(0.56, 0.40, 0.25) : i.kind > 4.5 ? half3(0.32, 0.36, 0.63) : half3(0.81, 0.32, 0.16)), ink = SRGBToLinear(half3(0.20, 0.11, 0.10));
                    float away_ = i.kind > 5.5 ? (1.0 - abs(i.uv.x)) * 0.017 : min((1.0 - i.uv.y - abs(i.uv.x)) * i.tint.g, i.uv.y * i.tint.b), line_ = i.kind > 5.5 ? 0.004 : 0.0085;
                    return half4(MenuLit(lerp(ink, dye * i.tint.r * cloth, smoothstep(line_ - fine, line_ + fine, away_)), i.p, 0.0, 0.0), 1.0);
                }
                float edge = max(fwidth(i.uv.x), 1e-4); if (i.kind < 0.5) c.a *= saturate((1.0 - abs(i.uv.x)) / (1.4 * edge));
                else if (i.kind > 2.5) c.a *= saturate(1.0 - q.x * q.x) * saturate(1.0 - q.y * q.y);
                else if (i.kind > 1.5) { c.rgb *= leaf.rgb; c.a *= leaf.a; }
                else if (i.kind > 0.5) c.a *= exp(-4.5 * dot(q, q)) * saturate(2.0 - 2.0 * dot(q, q));
                clip(c.a - 0.004);
                return half4(MenuLit(c.rgb, i.p, i.kind < 0.5 ? 1.0 : 0.0, 0.0, 1.0, 0.0), c.a);
            }
            ENDHLSL
        }
    }
}
