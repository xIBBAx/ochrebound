// Night of the Basin: a street window's lit glass (10 Dec 2026). A quad a little larger than the window's painted
// opening; light only where the painting under it is dark (the glass, the holes in a lattice, the gaps round closed
// shutters), so the frame, the bars and the shutter boards stay unlit and the light takes the window's own shape. The
// painting is the window's panel (_PlateTex); _PlateUV is the quad's rect in that panel's uv (x0, y0, width, height).
// _Open.xy is the opening's brightness ramp, display 0..1 (lit below x, unlit above y), measured on the painting by
// StreetWindows; _Open.z is the kind: 0 a window or shutters, 1 a door (light round its edges only, most under it).
// Additive like NightGlow, faded and tinted by the renderer's colour. Used by NightOfTheBasin.BuildStreetWindows, which
// keeps the old rectangle panes if this shader cannot run.
// Someone in the room (10 Dec 2026, TownNight): _Figure is a person between the lamp and the glass, a soft dark shape
// (head, shoulders, body) that takes light out of the opening: x their centre from the quad's centre, y the bob of their
// step (plane units), z how much of them shows (0: no one). _FigureQuad is the quad's size, the person's height and where
// their head is above the quad's bottom (plane units), set once for each window.
Shader "Hidden/Ochrebound/NightPane"
{
    Properties { [PerRendererData] _MainTex ("Sprite", 2D) = "white" {} _Intensity ("Intensity", Range(0, 4)) = 1 }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Blend One One
        Cull Off ZWrite Off
        Pass
        {
            Tags { "LightMode" = "Universal2D" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"
            CBUFFER_START(UnityPerMaterial) half _Intensity; CBUFFER_END
            // per window, from a MaterialPropertyBlock
            TEXTURE2D(_PlateTex); SAMPLER(sampler_PlateTex);
            float4 _PlateUV, _Open, _Figure, _FigureQuad;
            struct A { float3 positionOS : POSITION; half4 c : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 p : SV_POSITION; half4 c : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            V vert(A v)
            {
                V o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                SetUpSpriteInstanceProperties();
                v.positionOS = UnityFlipSprite(v.positionOS, unity_SpriteProps.xy);
                o.p = TransformObjectToHClip(v.positionOS);
                o.c = v.c * unity_SpriteColor;
                o.uv = v.uv;
                return o;
            }
            // the painting's colour as it was measured (display values): the panels are sRGB and the project is linear
            half3 ToDisplay(half3 c)
            {
            #if defined(UNITY_COLORSPACE_GAMMA)
                return c;
            #else
                c = max(c, 0);
                return lerp(1.055 * pow(c, 1.0 / 2.4) - 0.055, c * 12.92, step(c, 0.0031308));
            #endif
            }
            // a person seen through the glass, p from the centre of their head, h their height: 1 inside, 0 outside, soft
            // between (the room's light wraps them a little); the head joins the shoulders by a smooth union (the neck)
            half Someone(float2 p, float h)
            {
                float head = length(p * float2(1.12, 0.92)) - 0.066 * h;          // a little taller than wide
                float2 c = float2(0.0, -0.56 * h), b = float2(0.145 * h, 0.45 * h);  // shoulders, and the body below them
                float r = 0.08 * h;
                float2 q = abs(p - c) - (b - r);
                float body = length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - r;
                float k = 0.05 * h;
                float m = saturate(0.5 + 0.5 * (body - head) / k);
                float d = lerp(body, head, m) - k * m * (1.0 - m);
                float soft = 0.025 * h;
                return (half)(1.0 - smoothstep(-soft, soft, d));
            }
            half4 frag(V i) : SV_Target
            {
                float2 q = _PlateUV.xy + i.uv * _PlateUV.zw;
                half4 p = SAMPLE_TEXTURE2D(_PlateTex, sampler_PlateTex, q);
                half lum = dot(ToDisplay(p.rgb), half3(0.299, 0.587, 0.114));
                half open = (1.0 - smoothstep(_Open.x, max(_Open.y, _Open.x + 1e-3), lum)) * p.a;
                // soft at the quad's edges, so no line ever shows where the quad ends
                half edge = smoothstep(0.0, 0.08, i.uv.x) * smoothstep(0.0, 0.08, 1.0 - i.uv.x)
                          * smoothstep(0.0, 0.08, i.uv.y) * smoothstep(0.0, 0.08, 1.0 - i.uv.y);
                if (_Open.z > 0.5)       // a door: light only through the cracks round it, most along the sill
                    edge *= max(1.0 - smoothstep(0.0, 0.16, i.uv.y), max(1.0 - smoothstep(0.0, 0.22, i.uv.x), 1.0 - smoothstep(0.0, 0.22, 1.0 - i.uv.x)));
                if (_Figure.z > 0.001)
                {
                    float2 at = float2((i.uv.x - 0.5) * _FigureQuad.x - _Figure.x, i.uv.y * _FigureQuad.y - _FigureQuad.w - _Figure.y);
                    open *= 1.0 - 0.82 * (half)_Figure.z * Someone(at, _FigureQuad.z);
                }
                return half4(i.c.rgb * i.c.a * open * edge * _Intensity, 0);
            }
            ENDHLSL
        }
    }
}
