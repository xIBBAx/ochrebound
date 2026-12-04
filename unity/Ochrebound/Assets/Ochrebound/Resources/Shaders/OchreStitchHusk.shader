// The stitch's husk (4 Dec 2026, World.StitchInk): where a child stood, the very drawing the player saw, drained to a
// lifeless ink-and-ochre shell, slumping for a frame or two, then yanked toward where the child landed: it leans (its top leads), is
// drawn out along the stitch and squeezed into one line at its chest while its back is eaten forward, until nothing is
// left. It never fades: it only gets thinner and shorter.
// One quad over the drawing, reaching along the stitch. Every fragment maps back into the drawing's own pixels on ITS
// sheet page (the drawing's measured local -> uv map) and nothing outside that rectangle is ever sampled (a neighbouring
// drawing never bleeds in). The level of detail follows the squeeze (a squeezed line is minified: it would shimmer at
// LOD 0), capped at 2.5 so the filter never reaches the next drawing on the sheet (about 8 texels away).
//   The shell: luminance mapped from the street's ink (darks) to a lifeless ochre (lights); the drawing's ink lines (the
//   class page's G: ink coverage) darkest; going to ink as it is pulled into a line.
// Mesh: POSITION world, TEXCOORD0 the drawing's own local units (unflipped).
Shader "Ochrebound/StitchHusk"
{
    Properties
    {
        _MainTex("Drawing", 2D) = "white" {}
        _ClassTex("Paint classes (G = ink coverage)", 2D) = "black" {}
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        Pass
        {
            Tags { "LightMode" = "Universal2D" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float3 positionOS : POSITION; float2 local : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 local : TEXCOORD0; };

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_ClassTex); SAMPLER(sampler_ClassTex);
            float4 _HuskU, _HuskV;      // uv = (x, y, 1) . (U.x, U.y, U.z), likewise v
            float4 _HuskRect;           // the drawing's own pixels on its page: uv min xy, max zw
            float4 _HuskDir;            // the stitch's direction (local, unit) xy, a seed z, the farthest pull w (times the drawing's length)
            float4 _HuskC;              // the chest point (local) xy, the drawing's back and front along the stitch from it zw
            float4 _HuskP;              // age 0..1, opacity
            float4 _HuskInk, _HuskPaper;

            Varyings Vert(Attributes i)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(i.positionOS);
                o.local = i.local;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float t = _HuskP.x;
                // a gentle slump for its first frames, then yanked: whipped away and gone by 85 % of its life (4 Dec 2026, live:
                // a pull that only bit late left the husk standing for 8 frames like a grey ghost)
                float e = 0.12 * smoothstep(0.0, 0.25, t) + 0.88 * smoothstep(0.18, 0.85, t);
                float2 dir = _HuskDir.xy, perp = float2(-dir.y, dir.x);
                float2 rel = i.local - _HuskC.xy;
                float along = dot(rel, dir), across = dot(rel, perp);
                float k = max(1.0 - e, 1e-3);                        // the share of its height left
                float acrossSrc = across / k;                        // squeezed toward the line through its chest
                float alongLean = along - 0.55 * e * acrossSrc;      // the top leads
                float back = _HuskC.z, front = _HuskC.w;
                float pull = 1.0 + _HuskDir.w * e;                   // drawn out toward the landing (still inside the quad)
                float alongSrc = back + (alongLean - back) / pull;
                // the back eaten forward, a soft wave along its edge (the paper tearing, not a ruler)
                float bite = back + (front - back) * 0.9 * e + 0.018 * sin(acrossSrc * 21.0 + _HuskDir.z * 6.0) * e;
                float kept = step(bite, alongSrc);
                float2 src = _HuskC.xy + alongSrc * dir + acrossSrc * perp;
                float2 uv = float2(dot(_HuskU.xy, src) + _HuskU.z, dot(_HuskV.xy, src) + _HuskV.z);
                float inside = step(_HuskRect.x, uv.x) * step(uv.x, _HuskRect.z) * step(_HuskRect.y, uv.y) * step(uv.y, _HuskRect.w);
                float2 uvc = clamp(uv, _HuskRect.xy, _HuskRect.zw);
                float lod = clamp(log2(max(pull, 1.0 / k)), 0.0, 2.5);
                half4 c = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, uvc, lod);
                half ink = SAMPLE_TEXTURE2D_LOD(_ClassTex, sampler_ClassTex, uvc, 0).g;
                half lum = dot(c.rgb, half3(0.2126, 0.7152, 0.0722));
                half3 shell = lerp(_HuskInk.rgb, _HuskPaper.rgb, smoothstep(0.0, 0.28, lum));   // linear luminance: paint mid-tones read as paper
                shell = lerp(shell, _HuskInk.rgb, saturate(ink * 1.3));
                half3 col = lerp(shell, _HuskInk.rgb, saturate(e * 1.5));
                return half4(col, c.a * kept * inside * _HuskP.y);
            }
            ENDHLSL
        }
    }
}
