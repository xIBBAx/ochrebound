// A soundtrack jacket that is alive (Sound Folio). The picture is one flat painting and a depth map of it; this moves the
// view a hair inside it, so near things slide over far ones, then works in the spaces between: smoke behind the figures,
// sparks behind, between and in front of them (a spark is hidden by whatever the depth map says stands nearer), the
// picture's own lights breathing with the bass. The lettering is a separate sheet floating in front, never warped, with a
// slow glint of foil across it. Everything is worked out here: no particles, no render textures, nothing per frame but a
// few numbers (SoundFolioJacket.cs). _Live = 0 is the plain printed jacket (Reduced Motion, the Eco tier, the shelf).
Shader "Ochrebound/UI/LivingJacket"
{
    Properties
    {
        [PerRendererData] _MainTex ("Picture", 2D) = "white" {}
        _Depth ("Depth (R, near = 1), lights (G), cloth (B)", 2D) = "gray" {}
        _Type ("Lettering", 2D) = "black" {}
        _Live ("Alive", Range(0, 1)) = 1
        _Look ("Where the view has moved (xy)", Vector) = (0, 0, 0, 0)
        _Beat ("Low, mid, high, all", Vector) = (0, 0, 0, 0)
        _Clock ("Seconds", Float) = 0
        _Spark ("Spark colour, amount", Color) = (1, 0.55, 0.18, 1)
        _Smoke ("Smoke colour, amount", Color) = (0.85, 0.62, 0.36, 0.5)
        _Rise ("Spark drift (xy)", Vector) = (0.02, 0.10, 0, 0)
        _Foil ("Foil glint", Range(0, 1)) = 0.6
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderType" = "Transparent" "PreviewType" = "Plane" "CanUseSpriteAtlas" = "True" }
        Stencil { Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask] }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode] Blend SrcAlpha OneMinusSrcAlpha ColorMask [_ColorMask]
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT

            sampler2D _MainTex, _Depth, _Type;
            float4 _ClipRect, _Look, _Beat, _Rise;
            fixed4 _Spark, _Smoke;
            float _Live, _Clock, _Foil;

            struct A { float4 p : POSITION; float4 c : COLOR; float2 uv : TEXCOORD0; };
            struct V { float4 p : SV_POSITION; fixed4 c : COLOR; float2 uv : TEXCOORD0; float4 w : TEXCOORD1; };
            V vert(A v) { V o; o.w = v.p; o.p = UnityObjectToClipPos(v.p); o.uv = v.uv; o.c = v.c; return o; }

            float hash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float noise(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x), lerp(hash(i + float2(0, 1)), hash(i + float2(1, 1)), f.x), f.y);
            }
            float fbm(float2 p) { return noise(p) * 0.55 + noise(p * 2.03 + 17.1) * 0.29 + noise(p * 4.1 + 5.7) * 0.16; }

            // one sheet of sparks: a spark to a cell, its own size, sway, speed and life, drawn out along the way it flies
            float sparks(float2 uv, float cells, float t, float seed, float most)
            {
                float2 g = uv * cells - _Rise.xy * cells * t; float2 id = floor(g), f = frac(g) - 0.5;
                float h = hash(id + seed), h2 = hash(id * 1.7 + seed + 3.1), h3 = hash(id * 2.3 + seed + 9.2);
                if (h > 0.62) return 0;
                float2 o = float2(sin(t * (0.7 + h2) + h * 40.0) * 0.16 + (h2 - 0.5) * 0.5, (h3 - 0.5) * 0.5);
                float2 dir = normalize(_Rise.xy + float2(cos(t * (0.7 + h2) + h * 40.0) * 0.05, 0.001)), q = f - o;
                float along = dot(q, dir), across = dot(q, float2(-dir.y, dir.x)), size = lerp(0.012, most, h3 * h3 * h3);
                float d = length(float2(across, along * 0.42));
                float life = saturate(sin(t * (0.6 + h * 1.9) + h2 * 6.28) * 0.9 + 0.35); life *= life;
                return (1.35 * smoothstep(size, size * 0.15, d) + 0.16 * smoothstep(size * 5.0, 0, d)) * life;
            }

            fixed4 frag(V i) : SV_Target
            {
                float live = _Live, t = _Clock;
                // the view: leaning in a little, never quite still
                float2 p = (i.uv - 0.5) * (1.0 - live * (0.045 + 0.008 * sin(t * 0.19))) + 0.5;
                float2 lean = _Look.xy * live, q = p;
                float d = tex2D(_Depth, q).r;
                q = p + lean * (d - 0.5); d = tex2D(_Depth, q).r;                  // three looks are enough for a lean this small
                q = p + lean * (d - 0.5); d = tex2D(_Depth, q).r;
                q = p + lean * (d - 0.5);
                float far01 = 1.0 - d;
                // the wind in the cloth: two crossing ripples running down the scarves, stronger where more of it hangs free
                float cl = tex2D(_Depth, q).b * live;
                float2 rip = float2(sin(q.x * 26.0 + q.y * 11.0 - t * 2.3) + 0.6 * sin(q.x * 47.0 - t * 3.7), sin(q.x * 22.0 - q.y * 17.0 - t * 2.0) + 0.5 * sin(q.y * 41.0 + t * 3.1));
                q += cl * rip * float2(0.0022, 0.0046) * (0.75 + 0.5 * _Beat.w);
                // far things shimmer in the heat
                q += live * far01 * far01 * 0.0022 * (float2(noise(q * 9.0 + t * 0.35), noise(q * 9.0 + 31.0 - t * 0.30)) - 0.5) * 2.0;
                fixed4 c = tex2D(_MainTex, saturate(q));
                float3 dg = tex2D(_Depth, saturate(q)).rgb;

                // the picture's own lights breathe: the bass, and a flame's flicker over it
                float flick = 0.85 + 0.15 * noise(float2(t * 5.0, floor(q.x * 6.0) + floor(q.y * 6.0) * 7.0));
                c.rgb += c.rgb * dg.g * live * (0.10 + 0.85 * _Beat.x) * flick;

                // smoke behind whatever stands near
                float2 s = q * float2(2.2, 2.9) + float2(-t * 0.030, -t * 0.055);
                float m = fbm(s + 0.8 * fbm(q * 3.0 + t * 0.04)); m = smoothstep(0.46, 0.92, m);
                m *= smoothstep(0.72, 0.28, dg.r) * _Smoke.a * live * (0.55 + 0.45 * _Beat.y);
                c.rgb = lerp(c.rgb, 1.0 - (1.0 - c.rgb) * (1.0 - _Smoke.rgb * 0.75), m);

                // sparks: far ones behind the figures, middle ones between, a few large ones in front of everything
                float e = 0;
                e += sparks(q + lean * 0.10, 22.0, t * 0.7, 1.0, 0.055) * 0.75 * smoothstep(0.55, 0.40, dg.r);
                e += sparks(q + lean * 0.35, 12.0, t * 0.95, 7.0, 0.060) * 0.95 * smoothstep(0.80, 0.62, dg.r);
                e += sparks(i.uv + lean * 0.9, 6.0, t * 1.30, 13.0, 0.040);
                c.rgb += (_Spark.rgb + 0.25 * e) * e * _Spark.a * live * (0.75 + 0.8 * _Beat.z);

                // the lettering, floating in front
                float2 tu = i.uv - lean * 0.30;
                fixed4 ty = tex2D(_Type, tu);
                float sh = tex2D(_Type, tu + float2(-0.004, 0.005) - lean * 0.25).a;
                c.rgb *= 1.0 - 0.55 * sh * (1.0 - ty.a);
                float sweep = frac(t * 0.085) * 3.2 - 0.9, band = (i.uv.x + i.uv.y * 0.35) - sweep;
                // a glint takes the colour of what it falls on: foil flashes gold, and the wax only reddens
                float3 glint = lerp(ty.rgb, float3(1.0, 0.92, 0.74), smoothstep(0.75, 0.25, ty.r - ty.g));
                ty.rgb += _Foil * live * exp(-band * band * 90.0) * (0.65 + 0.5 * _Beat.x) * glint * smoothstep(0.0, 0.45, ty.g);
                c.rgb = lerp(c.rgb, ty.rgb, ty.a);

                c.a = 1; c *= i.c;
                #ifdef UNITY_UI_CLIP_RECT
                c.a *= UnityGet2DClipping(i.w.xy, _ClipRect);
                #endif
                return c;
            }
            ENDHLSL
        }
    }
}
