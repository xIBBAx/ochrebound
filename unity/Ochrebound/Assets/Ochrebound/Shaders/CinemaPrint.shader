// Ochrebound's film print (27 Nov 2026): the last pass on every game frame, after URP's grade (the hero LUT and the
// vignette). It treats the painting, Ishia and Kai, and the giants' video as ONE photographed place:
//   0  prefilter: the brightest light only (the Door, the forge, lamps, sunlit edges), a quarter of the frame's size
//   1  blur across, 2  blur down (about 4 px of the full frame: film halation is a narrow bleed, not a bloom)
//   3  the print (first, while a stitch draws, the picture parted along its seam: World.StitchInk): halation spills only onto what is DARKER than the light around it (so lit walls never burn and the
//      children keep their edges), a print density curve (ends pinned: no white is pushed to clip and no black is
//      crushed), the giants' laugh felt in the frame (CinemaPrint.Dread: colour drains, the shadows cool, the corners
//      close in), then fine 35 mm grain at 24 changes a second, strongest in the mid-tones, as a print carries it.
// WebGL 2-safe: plain 2D textures, full precision, no compute.
Shader "Hidden/Ochrebound/CinemaPrint"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off Blend Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

        float4 _PrintSrcTexel;      // 1/w, 1/h of the texture being read
        float4 _PrintScreen;        // w, h of the frame, grain pixels per screen pixel, aspect
        float4 _PrintKey;           // halation key: from, to (display luminance); z: the night's weight (SceneLighting.Night, 0 by day)
        float4 _PrintParams;        // halation strength, print S, grain amplitude, grain colour share
        float4 _PrintTint;          // halation colour (film's red layer bleeds first)
        float4 _PrintGrainOffset;   // this 24th of a second's grain offset (grain texels), floor of the grain response
        float4 _PrintDread;         // x: giant laugh 0..1, y: Eastern Scar dry air 0..1, z: Sun Hour warmth (-1..+1), w: Sun Hour clarity (-1..+1)
        TEXTURE2D(_PrintHalo);
        TEXTURE2D(_PrintGrain);
        // a stitch's tear in the air (World.StitchInk sets these globally; x of B is 0 when no stitch is drawing):
        // A = the seam's two ends (screen uv), B = x: how far each side is parted (px at 1080p, negative as it snaps
        // shut), y: the reach either side (px at 1080p)
        float4 _PrintRiftA;
        float4 _PrintRiftB;

        // the picture either side of the seam parted along its normal, nothing at its ends or on the seam itself
        float2 RiftWarp(float2 uv)
        {
            float k = _PrintScreen.y / 1080.0;
            float2 p = uv * _PrintScreen.xy;
            float2 a = _PrintRiftA.xy * _PrintScreen.xy, b = _PrintRiftA.zw * _PrintScreen.xy;
            float2 seg = b - a;
            float len2 = max(dot(seg, seg), 1.0);
            float s = saturate(dot(p - a, seg) / len2);
            float2 n = normalize(float2(-seg.y, seg.x));
            float side = dot(p - a, n);
            float dist = abs(side);
            float reach = max(_PrintRiftB.y * k, 1.0);
            float taper = pow(saturate(sin(3.14159265 * s)), 0.6);
            float prof = smoothstep(0.0, 1.5 * k, dist) * exp(-dist / reach);
            float push = _PrintRiftB.x * k * prof * taper;
            return (p - n * sign(side) * push) / _PrintScreen.xy;
        }

        float Luma(float3 c) { return dot(c, float3(0.2126, 0.7152, 0.0722)); }

        float3 KeyTap(float2 uv)
        {
            float3 c = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv).rgb;
            float ld = LinearToSRGB(saturate(Luma(c)));
            return c * smoothstep(_PrintKey.x, _PrintKey.y, ld);
        }

        float4 FragPrefilter(Varyings i) : SV_Target
        {   // one quarter-size pixel = a 4 x 4 block: four bilinear taps, each the mean of a 2 x 2
            float2 t = _PrintSrcTexel.xy;
            float3 s = KeyTap(i.texcoord + float2(-t.x, -t.y)) + KeyTap(i.texcoord + float2(t.x, -t.y))
                     + KeyTap(i.texcoord + float2(-t.x, t.y)) + KeyTap(i.texcoord + float2(t.x, t.y));
            return float4(s * 0.25, 1);
        }

        float3 Tap(float2 uv) { return SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv).rgb; }

        float3 Blur(float2 uv, float2 d)
        {   // Gaussian, sigma 1 texel
            return Tap(uv) * 0.4026 + (Tap(uv + d) + Tap(uv - d)) * 0.2442 + (Tap(uv + 2 * d) + Tap(uv - 2 * d)) * 0.0545;
        }

        float4 FragBlurX(Varyings i) : SV_Target { return float4(Blur(i.texcoord, float2(_PrintSrcTexel.x, 0)), 1); }
        float4 FragBlurY(Varyings i) : SV_Target { return float4(Blur(i.texcoord, float2(0, _PrintSrcTexel.y)), 1); }

        float4 FragPrint(Varyings i) : SV_Target
        {
            float2 uv = i.texcoord;
            if (_PrintRiftB.x != 0.0) uv = RiftWarp(uv);
            float4 src = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);
            float3 lin = src.rgb;
            float dread = _PrintDread.x;

            // halation: light only spills where the surroundings are brighter than the pixel itself
            float3 halo = SAMPLE_TEXTURE2D(_PrintHalo, sampler_LinearClamp, uv).rgb;
            lin += _PrintParams.x * max(halo - lin, 0) * _PrintTint.rgb;

            // the print, in display values
            float3 d = LinearToSRGB(saturate(lin));
            float L = Luma(d);
            float s = _PrintParams.y + 0.20 * dread;
            float Ln = L + s * L * (1 - L) * (2 * L - 1);
            // a highlight may only move half its way to white: the curve lifts pale stone, it never burns it to paper
            float m0 = max(d.r, max(d.g, d.b));
            float lim = max(m0, min(m0 + 0.5 * (1 - m0), 253.0 / 255.0));   // and never into the clip band it was not already in
            float k = min(Ln / max(L, 1e-4), max(1, lim / max(m0, 1e-4)));
            d *= k;

            // Deep nocturnal film-print curve: velvet midnight shadows with subtle Prussian-indigo coolness while warm
            // lantern & window sanctuaries stay luminous and crisp (ends pinned, never lifting unlit stone into dusk).
            // Subtle outer atmospheric vignette gives the curfew night a vast, watchful depth. Exact 0 by day.
            float nw = _PrintKey.z;
            if (nw > 1e-4)
            {
                float Lt = saturate(Luma(d));
                const float piv = 0.34;
                float Lo = Lt < piv ? piv * pow(Lt / piv, 1.24) : 1 - (1 - piv) * pow(saturate((1 - Lt) / (1 - piv)), 1.12);
                float mN = max(d.r, max(d.g, d.b));
                float kN = min(Lo / max(Lt, 1e-4), max(1, (253.0 / 255.0) / max(mN, 1e-4)));
                d *= lerp(1.0, kN, nw);
                float shN = (1.0 - Lt) * (1.0 - Lt);
                d += float3(-0.012, -0.002, 0.022) * (nw * shN);
                float2 pn = (i.texcoord - 0.5) * 2; pn.x *= _PrintScreen.w;
                float rn = length(pn) / sqrt(_PrintScreen.w * _PrintScreen.w + 1);
                d *= 1.0 - 0.16 * nw * smoothstep(0.42, 1.0, rn);
            }

            // a giant laughs: a shadow passes over the street (the light dips, the contrast deepens, some colour drains,
            // the shadows cool, the frame's corners close in); heavier, not greyer
            d = lerp(Luma(d).xxx, d, 1 - 0.12 * dread);
            d *= 1 - 0.09 * dread;
            float Lc = saturate(Luma(d));
            d += float3(-0.016, 0, 0.026) * (dread * (1 - Lc) * (1 - Lc));
            float2 p = (i.texcoord - 0.5) * 2; p.x *= _PrintScreen.w;
            float r = length(p) / sqrt(_PrintScreen.w * _PrintScreen.w + 1);
            d *= 1 - 0.26 * dread * smoothstep(0.45, 1.0, r);

            // the air toward the Eastern Scar: drier and warmer as the street nears the quarry wall (chalk in the air).
            // Never brighter at the top: red rises only in the mids (0 at white), blue and a touch of green ease, a little
            // colour dries out toward the pixel's own luminance (which never exceeds its brightest channel).
            float air = _PrintDread.y;
            d = lerp(Luma(d).xxx, d, 1 - 0.05 * air);
            d.r += 0.03 * air * d.r * (1 - d.r);
            d.g *= 1 - 0.008 * air;
            d.b *= 1 - 0.035 * air;

            // Hour of the Quarter film-stock balance (0,0 in authored Golden Afternoon -> exact zero-op).
            // Strictly highlight-pinned (d*(1-d) mid-tone bell + (1-L)^2 shadow floor) so whites never clip and blacks never crush.
            float hWarm = _PrintDread.z;
            float hClarity = _PrintDread.w;
            if (abs(hWarm) > 1e-4 || abs(hClarity) > 1e-4)
            {
                float Lh = saturate(Luma(d));
                float mid = 4.0 * Lh * (1.0 - Lh);
                float sh = (1.0 - Lh) * (1.0 - Lh);
                // Positive warm (Amber Dusk): rich amber mid-tones + cool twilight indigo shadow floor + slight warm deepen
                float dusk = max(hWarm, 0.0);
                d.r += 0.048 * dusk * d.r * (1.0 - d.r);
                d.g -= 0.014 * dusk * mid;
                d.b -= 0.042 * dusk * mid;
                d += float3(-0.008, -0.004, 0.022) * (dusk * sh);
                // Negative warm (Early Morning / Silver Overcast): luminous cool-rose or silver-slate balance
                float cool = max(-hWarm, 0.0);
                d.r -= 0.022 * cool * mid;
                d.g += 0.006 * cool * mid;
                d.b += 0.034 * cool * d.b * (1.0 - d.b);
                // Clarity < 0 (Silver Overcast): soft painterly silver desaturation; Clarity > 0 (Early Morning): crisp rose lift
                if (hClarity < 0.0)
                    d = lerp(Luma(d).xxx, d, 1.0 + 0.24 * hClarity);
                else if (hClarity > 0.0)
                    d += float3(0.016, 0.010, 0.014) * (hClarity * mid);
            }

            // grain: screen pixels -> grain texels (the grain keeps its size against the frame's height)
            float2 gp = i.texcoord * _PrintScreen.xy * _PrintScreen.z + _PrintGrainOffset.xy;   // on the print, never in the picture: unparted
            float4 g = (SAMPLE_TEXTURE2D(_PrintGrain, sampler_LinearRepeat, gp / 256.0) - 0.5) / 0.156;
            float Lg = saturate(Luma(d));
            float resp = _PrintGrainOffset.z + (1 - _PrintGrainOffset.z) * pow(saturate(4 * Lg * (1 - Lg)), 0.7);
            resp *= saturate((0.985 - max(d.r, max(d.g, d.b))) * 15);   // a print's highlights carry almost no grain: none tips into clip
            d += (g.rrr * (1 - _PrintParams.w) + g.gba * _PrintParams.w) * (_PrintParams.z * resp);

            return float4(SRGBToLinear(saturate(d)), src.a);
        }
        ENDHLSL

        Pass { Name "Prefilter" HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragPrefilter
            ENDHLSL }
        Pass { Name "BlurX" HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragBlurX
            ENDHLSL }
        Pass { Name "BlurY" HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragBlurY
            ENDHLSL }
        Pass { Name "Print" HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragPrint
            ENDHLSL }
    }
}
