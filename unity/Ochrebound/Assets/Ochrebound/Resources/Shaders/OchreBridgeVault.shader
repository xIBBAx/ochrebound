// The passages under the street, for the menu's turned views (BridgeDepth.cs builds them; tools/art/menuworld/vaults.py traces
// them). Every arch of the arcade is a hole in the street's plates; seen from the side a bridge as wide as the street it
// carries shows the inside of its vaults. They are real surfaces: the arch's own outline drawn back under the street, as deep
// as _OchreOrbitEye.w says (from the thin bridge the street camera knows to the whole street, over the first of a turn). The
// stone is the plate's own at the arris, laid in level courses that run in with the depth, one size of stone for all of them.
// They stand on the lane's own paving, which goes on under them and out at the far end.
// The sun on the channel in the lane throws a net of light up into them, and in the first hour the morning's mist lies in them as well.
// Lit by the street's own 2D lights. Drawn behind the plates, in front of the canyon, and only while the view is turned.
Shader "Hidden/Ochrebound/BridgeVault"
{
    Properties
    {
        _BandTex ("Joined bridge band (rgb stone, a coverage)", 2D) = "clear" {}
        _BandRect ("Band rect in plane metres (x0, y0, w, h)", Vector) = (0, 0, 1, 1)
        _VaultTex ("Coursed stone (linear, half is its own mean)", 2D) = "gray" {}
        [NoScaleOffset] _FloorTex ("The lane's paving, 5.12 x 2.56 m", 2D) = "gray" {}
        [NoScaleOffset] _ScrapTex ("Daylight the plates still have painted in the openings (r)", 2D) = "black" {}
        _Over ("Drawn over the plates, on that daylight only", Float) = 0
        [Enum(UnityEngine.Rendering.CompareFunction)] _Test ("Depth test", Float) = 4
    }

    HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BandRect;
            float _Over;
        CBUFFER_END
        TEXTURE2D(_BandTex); SAMPLER(sampler_BandTex);
        TEXTURE2D(_VaultTex); SAMPLER(sampler_VaultTex);
        TEXTURE2D(_FloorTex); SAMPLER(sampler_FloorTex);
        TEXTURE2D(_ScrapTex); SAMPLER(sampler_ScrapTex);
        #include "Assets/Ochrebound/Shaders/OchreRay.hlsl"
        #include "Assets/Ochrebound/Shaders/RevealedFace.hlsl"
        // pos: the outline in the street's metres, z 0 at the arris and 1 at the back; normal: out of the stone (z 1: this is the floor); along: metres round the arch, and which arch; own: from where to where that arch is open
        struct Attr { float3 pos : POSITION; float3 normal : NORMAL; float2 along : TEXCOORD0; float2 own : TEXCOORD1; };
        bool InVault() { return _OchreOrbit.w > 0.5 && _OchreOrbitEye.w > 0.5; }
        // The walls grow back from the arris as the view turns; the floor lies there in its whole depth and comes in with them.
        static const float Whole = 5.0;                                         // BridgeDepth.VaultDepth
        // Over the plates it begins two fingers inside the stone: the last pixels of their paint are mixed with the daylight they were cut from.
        float3 Laid(float3 p, float3 n) { return float3(p.xy - (_Over > 0.5 && n.z < 0.5 && p.z < 0.5 ? n.xy * 0.025 : 0.0), p.z * (n.z > 0.5 ? Whole : _OchreOrbitEye.w)); }
        half FloorIn() { return (half)smoothstep(1.2, 3.4, _OchreOrbitEye.w); }
        float4 VaultClip(float3 p) { return InVault() ? TransformObjectToHClip(p) : float4(2, 2, 2, 1); }
        // Past the last house (m) the bridge goes on with the last stretch of its own plate, over and over (arcade.py).
        static const float Past = 61.9285, Again = 11.338;
        half4 Band(float2 q) { q.x -= Again * ceil(max(q.x - Past, 0.0) / Again); float2 t = saturate((q - _BandRect.xy) / _BandRect.zw); return SAMPLE_TEXTURE2D_LOD(_BandTex, sampler_BandTex, t, 1.0); }
        // Through which point of the plates the eye sees this stone. It has to be the arch's own opening: where the plates have nothing
        // painted above the street (the sky between two houses), or end, nobody looks into a vault from outside. Inside one arch every
        // line of sight leaves by one stone only, so over the plates it needs no depth test (they are solid there, daylight and all).
        // And whether the old backdrop is still painted there. The street camera needs that daylight; from the side it would stand in
        // the arch like a chip of white card. The same mesh is drawn once more over the plates, on those chips alone.
        half Scrap(float3 p, float2 own, float ground)
        {
            float3 w = TransformObjectToWorld(p), o = TransformObjectToWorld(float3(0, 0, 0)), e = _OchreOrbitEye.xyz, d = w - e;
            float2 q = TransformWorldToObject(e + d * ((o.z - e.z) / max(d.z, 1e-3))).xy, t = (q - _BandRect.xy) / _BandRect.zw;
            half under = step(q.y, 0.96) * step(own.x - 0.04, q.x) * step(q.x, own.y + 0.04); const half laid = FloorIn(); if (ground > 0.5) under *= laid; else if (p.y < -0.8) under *= step(laid, 0.5);      // no wall goes on under the floor
            if (_Over < 0.5) return under;
            return any(t < 0.0) || any(t > 1.0) ? 0.0 : under * SAMPLE_TEXTURE2D_LOD(_ScrapTex, sampler_ScrapTex, t, 0).r;
        }
    ENDHLSL

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Cull Off ZWrite On ZTest [_Test]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Name "BridgeVault"
            Tags { "LightMode" = "Universal2D" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/ShapeLightShared.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/CombinedShapeLightShared.hlsl"
            #include "Assets/Ochrebound/Shaders/OchreOrbit.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            TEXTURE2D(_OchreCloudTex); SAMPLER(sampler_OchreCloudTex); float4 _MenuClock; half4 _MenuSun;      // MenuAir.hlsl, MenuLight.hlsl
            #include "Assets/Ochrebound/Shaders/MenuMist.hlsl"
            struct Vary { float4 pos : SV_POSITION; float3 at : TEXCOORD0; float3 n2 : TEXCOORD1; float2 along : TEXCOORD2; nointerpolation float2 own : TEXCOORD3; };
            static const float Course = 1.90;                                   // metres of wall in the sheet: eight courses, as tall as the painted stones beside them

            Vary Vert(Attr v) { Vary o; o.at = Laid(v.pos, v.normal); o.pos = VaultClip(o.at); o.n2 = v.normal; o.along = v.along; o.own = v.own; return o; }

            half3 Misty(half3 c, float3 p) { [branch] if (_MenuMist.x > 0.0) c = SRGBToLinear(lerp(LinearToSRGB(saturate(c)), _MenuMistColor.rgb, MENU_MIST(TransformObjectToWorld(p)))); return c; }

            // What the water in the lane throws back of the sun: a net of light on all that looks down, brightest by the mouth. Two soft patterns go over each
            // other in different directions, and it shines where they are alike. foot: a pixel's size there (m); far off only its mean is left.
            half Play(float3 at, float2 n2, float foot)
            {
                half up = (half)(saturate(0.35 - 1.0 * n2.y) * smoothstep(1.9, 0.0, at.z)) * _MenuSun.a;
                [branch] if (up > 0.004)
                {
                    const float t = _MenuClock.x; float2 g = float2(at.x + 0.8 * at.y, 0.8 * at.z) / 1.7; float lod = max(0.0, log2(foot * 256.0 / 1.7));
                    half a = SAMPLE_TEXTURE2D_LOD(_OchreCloudTex, sampler_OchreCloudTex, g + float2(frac(t * 9.0), frac(t * 4.0)), lod).r, b = SAMPLE_TEXTURE2D_LOD(_OchreCloudTex, sampler_OchreCloudTex, g * 1.19 + float2(0.31 - frac(t * 7.0), 0.17 + frac(t * 5.0)), lod).r;
                    half net = saturate(1.0 - abs(a - b) * 4.6); up *= lerp(net * net * net, 0.27, (half)saturate(foot / 0.035));
                }
                return up;
            }

            // The floor: its own stretch of the lane's stones for every passage, no two alike side by side. The least light lies in the middle
            // and along the foot of the walls, the most where it runs out under the open sky on the other side.
            half4 Ground(Vary i, float into, float2 sx, float2 sy, half shown)
            {
                const float k = round(i.along.y); const float3 h = float3(frac(k * 0.618), frac(k * 0.381 + 0.27), frac(k * 0.5));
                const float2 way = float2(h.z > 0.25 ? -1.0 : 1.0, frac(k * 0.25) > 0.4 ? -1.0 : 1.0) / float2(5.12, 2.56);
                float2 uv = 0.5 + float2(into - 4.06 + h.x, i.at.x - 0.5 * (i.own.x + i.own.y) + (h.y - 0.5) * 0.36) * way;
                half3 stone = SAMPLE_TEXTURE2D_GRAD(_FloorTex, sampler_FloorTex, uv, sx.yx * way, sy.yx * way).rgb;
                half side = (half)smoothstep(-0.04, 0.55, min(i.at.x - i.own.x, i.own.y - i.at.x)), inside = (half)smoothstep(Whole + 0.25, Whole - 0.15, into);
                stone *= lerp(1.0, lerp(0.42, 0.90, (half)smoothstep(1.2, Whole, into)) * lerp(0.48, 1.0, side), inside);
                SurfaceData2D sd; InputData2D id;
                InitializeSurfaceData(stone, 1.0, half4(0, 0, 0, 1), half3(0, 0, 1), sd);
                InitializeInputData(float2(i.at.x, 0.06), OchreLightUV(0, i.pos), id);
                return half4(Misty(CombinedShapeLightShared(sd, id).rgb, i.at), shown);
            }

            half4 Frag(Vary i) : SV_Target
            {
                const float T = _OchreOrbitEye.w, into = i.at.z; float2 sx = ddx(i.at.xz), sy = ddy(i.at.xz);
                half scrap = Scrap(i.at, i.own, i.n2.z); clip(scrap - 0.01);
                if (i.n2.z > 0.5) return Ground(i, into, sx, sy, scrap);
                float2 q = float2(i.at.x, max(i.at.y, 0.06)), n2 = OchreSafeNormalize(i.n2.xy, float2(0.0, 1.0)), tang = float2(-n2.y, n2.x);
                float2 on = float2(into, i.along.x), foot = float2(length(float2(ddx(on.y), ddy(on.y))), length(float2(ddx(on.x), ddy(on.x))));
                // the plate's own stone, a hand's breadth in from its arris; further in its broad colour only, on courses of its own
                half4 a0 = Band(q - n2 * 0.06), a1 = Band(q - n2 * 0.14 + tang * 0.10), a2 = Band(q - n2 * 0.14 - tang * 0.10), b1 = Band(q - n2 * 0.045 + tang * 0.12), b2 = Band(q - n2 * 0.045 - tang * 0.12);
                half3 own = a0.rgb * 0.5 + (a1.rgb + a2.rgb) * 0.25, broad = a0.rgb * 0.4 + (b1.rgb + b2.rgb) * 0.3;      // the arris, not the redder face stones round it
                half3 laid = dot(SAMPLE_TEXTURE2D(_VaultTex, sampler_VaultTex, on / Course + float2(i.along.y * 0.37, i.along.y * 0.25)).rgb, half3(0.3, 0.59, 0.11)) * 2.0;     // its courses; the colour is the plate's own
                const half in_ = saturate((T - 0.6) / 1.2);                     // from a hand of stone to a whole vault
                half3 stone = lerp(own, broad * lerp(1.0, laid, 0.85), in_);
                OchreFace face;
                face.paint = stone; face.n2 = n2; face.depth = into; face.depthMax = T + 2.0 * in_; face.coord = float2(i.along.x, into); face.footprint = foot;
                face.place = (half)saturate((q.y - _BandRect.y) / max(_BandRect.w, 0.01)); face.sunFront = 0.0; face.worldPos = q; face.seed = OchreHash12(float2(i.along.y, n2.x > 0.0 ? 1.0 : 0.0)); face.groundLevel = 0.0;
                stone = OchreRevealedFace(face);
                stone *= lerp(1.0, lerp(1.0, 0.74, smoothstep(0.0, 1.3, into)) + 0.18 * smoothstep(1.6, 0.0, T - into), in_);      // least light in the middle of the passage
                { half play = Play(i.at, n2, max(foot.x, foot.y)) * in_; stone = stone * (1.0 + 0.70 * play) + half3(0.075, 0.062, 0.040) * play; }
                half4 mask = half4(saturate(dot(n2, OchreSafeNormalize(_OchreSunDir.xy, float2(0.0, 1.0)))) * (1.0 - smoothstep(0.04, 0.65, into)) * 0.55, 0, 0, 1);
                SurfaceData2D sd; InputData2D id;
                InitializeSurfaceData(stone, 1.0, mask, half3(0, 0, 1), sd);
                InitializeInputData(q, OchreLightUV(0, i.pos), id);
                return half4(Misty(CombinedShapeLightShared(sd, id).rgb, i.at), scrap);
            }
            ENDHLSL
        }

        Pass
        {
            Name "BridgeVaultNormals"
            Tags { "LightMode" = "NormalsRendering" }
            HLSLPROGRAM
            #pragma vertex VertN
            #pragma fragment FragN
            struct VaryN { float4 pos : SV_POSITION; float3 n2 : TEXCOORD0; float3 at : TEXCOORD1; nointerpolation float2 own : TEXCOORD2; };
            VaryN VertN(Attr v) { VaryN o; o.at = Laid(v.pos, v.normal); o.pos = VaultClip(o.at); o.n2 = v.normal; o.own = v.own; return o; }
            half4 FragN(VaryN i) : SV_Target { half s = Scrap(i.at, i.own, i.n2.z); clip(s - 0.01); return half4(normalize(half3(i.n2.xy * 0.92, -0.4)) * 0.5 + 0.5, s); }
            ENDHLSL
        }
    }
}
