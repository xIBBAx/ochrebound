// The walkway bridge's thickness (BridgeDepth.cs). The arcade under the street is painted flat on the street plates,
// its arches holes in them; seen from the side, a real stone bridge shows the inner faces of its piers and haunches
// turning into view as you pass, and hiding as you come square to an arch. Drawn just behind the plates (order -34:
// over the canyon mist -35, under every L4 panel), each pixel in an arch opening marches the ray from the eye through
// the bridge's depth: q(u) = p + u k (p - eye), u in [0, 1], where k = thickness / eye distance. The first stone it
// meets is the face it sees there: that stone's own paint (the joined plates, tools/art/bridge_depth.py), darker the
// deeper it lies, the sun reaching only a face turned to it and only near the front, lit by the same 2D lights as the
// plates (ambient; sun through mask R; lanterns on the face's normal). Once the
// menu's camera has turned a little the openings are real passages instead (OchreBridgeVault.shader) and this rests. Where the plate's stone covers the pixel the
// march is skipped (the plate is drawn over it anyway). Explicit-LOD taps only (no gradients in the loop: WebGL/D3D).
Shader "Hidden/Ochrebound/BridgeDepth"
{
    Properties
    {
        _BandTex ("Joined bridge band (rgb stone, a coverage)", 2D) = "clear" {}
        _BandRect ("Band rect in plane metres (x0, y0, w, h)", Vector) = (0, 0, 1, 1)
    }

    HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BandRect;
        CBUFFER_END
        TEXTURE2D(_BandTex); SAMPLER(sampler_BandTex);
        #include "Assets/Ochrebound/Shaders/OchreRay.hlsl"
        float4 _OchreBridgeEye;      // xy: the eye in the street plane's metres, z: depth ratio k, w: march steps
        #include "Assets/Ochrebound/Shaders/RevealedFace.hlsl"   // the made face's material (and _OchreSunDir)

        half BandA(float2 q)
        {
            float2 t = (q - _BandRect.xy) / _BandRect.zw;
            half inside = step(0.0, t.x) * step(t.x, 1.0) * step(0.0, t.y) * step(t.y, 1.0);
            return SAMPLE_TEXTURE2D_LOD(_BandTex, sampler_BandTex, saturate(t), 0).a * inside;
        }
        half3 BandRGB(float2 q)
        {
            float2 t = saturate((q - _BandRect.xy) / _BandRect.zw);
            return SAMPLE_TEXTURE2D_LOD(_BandTex, sampler_BandTex, t, 0).rgb;
        }

        // the face this pixel sees through its arch: x = coverage, y = depth u of the hit (0 front .. 1 back),
        // zw = the face's normal in the picture plane (pointing out of the stone)
        float4 MarchFace(float2 p, out float2 hitP)
        {
            hitP = p;
            if (_OchreBridgeEye.z <= 0.0) return 0;
            float2 d = (p - OchreEyeThrough(p, _OchreBridgeEye.xy, 1.0)) * _OchreBridgeEye.z;
            int n = (int)clamp(_OchreBridgeEye.w, 2.0, 16.0);
            float stepU = 1.0 / n;
            float lo = 0.0, hi = 2.0, uMax = 1.0, uStep = 1.0;
            half aMax = 0.0;
            [loop] for (int s = 1; s <= 16; s++)
            {
                if (s > n) break;
                float u = s * stepU;
                half a = BandA(p + d * u);
                if (a > aMax) { aMax = a; uMax = u; }
                if (a > 0.5) { hi = u; uStep = u; break; }
                lo = u;
            }
            float uHit = uMax;
            if (hi < 1.5)
            {   // the stone's edge between the last free tap and the first in stone
                [unroll] for (int b = 0; b < 4; b++)
                {
                    float mid = 0.5 * (lo + hi);
                    if (BandA(p + d * mid) > 0.5) hi = mid; else lo = mid;
                }
                uHit = hi;
                // a tap that only just crossed half coverage is still at the stone's soft rim: one tap further on
                // says whether the ray goes on into the stone (a face: opaque) or only grazes its far edge
                aMax = max(aMax, BandA(p + d * min(1.0, uStep + stepU)));
            }
            else if (aMax > 0.03)
            {   // no tap in the stone: the ray may still graze a curved edge between two taps (the haunch's far
                // silhouette); find the closest approach so the silhouette is smooth, not stepped
                float a0 = max(0.0, uMax - stepU), b0 = min(1.0, uMax + stepU);
                [unroll] for (int t = 0; t < 4; t++)
                {
                    float m1 = lerp(a0, b0, 0.382), m2 = lerp(a0, b0, 0.618);
                    if (BandA(p + d * m1) > BandA(p + d * m2)) b0 = m2; else a0 = m1;
                }
                float um = 0.5 * (a0 + b0);
                half am = BandA(p + d * um);
                if (am > aMax) { aMax = am; uMax = um; }
                uHit = uMax;
            }
            half cov = smoothstep(0.14, 0.6, aMax);
            hitP = p + d * uHit;
            const float e = 0.035;
            float2 g = float2(BandA(hitP + float2(e, 0)) - BandA(hitP - float2(e, 0)),
                              BandA(hitP + float2(0, e)) - BandA(hitP - float2(0, e)));
            float2 nrm = -g / max(length(g), 1e-4);
            if (dot(g, g) < 1e-6) nrm = -normalize(d + 1e-5);           // deep in stone: facing back along the ray
            return float4(cov, uHit, nrm);
        }

        bool InVault() { return _OchreOrbit.w > 0.5 && _OchreOrbitEye.w > 0.5; }
    ENDHLSL

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Cull Off ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Name "BridgeDepth"
            Tags { "LightMode" = "Universal2D" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/ShapeLightShared.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/CombinedShapeLightShared.hlsl"

            #include "Assets/Ochrebound/Shaders/OchreOrbit.hlsl"

            struct Attr { float3 pos : POSITION; };
            struct Vary { float4 pos : SV_POSITION; float2 plane : TEXCOORD0; half2 lightingUV : TEXCOORD1; };
            static const float BridgeThickness = 1.0;   // metres of stone at u = 1 (DepthRatio is per metre of it)

            Vary Vert(Attr v)
            {
                Vary o;
                o.pos = InVault() ? float4(2, 2, 2, 1) : TransformObjectToHClip(v.pos);
                o.plane = v.pos.xy;                       // the mesh is built in the street plane's own metres
                o.lightingUV = half2(ComputeScreenPos(o.pos / o.pos.w).xy);
                return o;
            }

            half4 Frag(Vary i) : SV_Target
            {
                float2 p = i.plane;
                const float pxM = max(length(ddx(p)), 1e-6);   // metres per screen pixel, before any branch or discard
                if (BandA(p) > 0.985) discard;            // the plate's stone is drawn over this pixel
                float2 q;
                float4 f = MarchFace(p, q);
                if (f.x < 0.004) discard;
                float u = f.y;
                // the face's own stone, a hand's breadth in from the edge (the painted arris catches a light rim that,
                // drawn back along the ray, ran as a bright streak), softened a little along the edge
                float2 inward = -f.zw * 0.05, tang = float2(-f.w, f.z) * 0.025;
                half3 stone = BandRGB(q + inward) * 0.5 + (BandRGB(q + inward + tang) + BandRGB(q + inward - tang)) * 0.25;
                // the pier's own face (RevealedFace.hlsl): shade tinted by bounce and skylight, less sky deeper in, the
                // crease at the back, the arris worn pale, runoff from the deck streaking down the piers, meso/micro
                // tooth faded before it can alias. The sun is this shader's own (the 2D sun through mask R, below)
                float2 n2 = OchreSafeNormalize(f.zw, float2(0.0, 1.0));
                float2 eye = OchreEyeThrough(p, _OchreBridgeEye.xy, 1.0);
                float dtPerPx = pxM / max(_OchreBridgeEye.z * length(p - eye), 1e-4);
                OchreFace face;
                face.paint = stone; face.n2 = n2; face.depth = u * BridgeThickness; face.depthMax = BridgeThickness;
                face.coord = float2(dot(q, float2(-n2.y, n2.x)), u * BridgeThickness);
                face.footprint = float2(pxM, dtPerPx * BridgeThickness);
                face.place = (half)saturate((q.y - _BandRect.y) / max(_BandRect.w, 0.01));   // 0 at the band's foot .. 1 under the deck
                face.sunFront = 0.0;                      // relit below by the scene's own sun
                face.worldPos = q; face.seed = OchreHash12(float2(floor(dot(q, n2) * 4.0), n2.x > 0.0 ? 1.0 : 0.0)); face.groundLevel = 0.0;
                stone = OchreRevealedFace(face);
                float2 sDir = OchreSafeNormalize(_OchreSunDir.xy, float2(0.0, 1.0));
                half sunFace = saturate(dot(f.zw, sDir));
                half reach = 1.0 - smoothstep(0.04, 0.65, u);   // the sun comes in from the front: only near the arris
                half4 mask = half4(sunFace * reach * 0.55, 0, 0, 1);

                SurfaceData2D sd; InputData2D id;
                InitializeSurfaceData(stone, f.x, mask, half3(0, 0, 1), sd);
                InitializeInputData(p, OchreLightUV(i.lightingUV, i.pos), id);
                half4 c = CombinedShapeLightShared(sd, id);
                return half4(c.rgb, f.x);
            }
            ENDHLSL
        }

        Pass
        {
            Name "BridgeDepthNormals"
            Tags { "LightMode" = "NormalsRendering" }
            HLSLPROGRAM
            #pragma vertex VertN
            #pragma fragment FragN

            struct AttrN { float3 pos : POSITION; };
            struct VaryN { float4 pos : SV_POSITION; float2 plane : TEXCOORD0; };

            VaryN VertN(AttrN v)
            {
                VaryN o;
                o.pos = InVault() ? float4(2, 2, 2, 1) : TransformObjectToHClip(v.pos);
                o.plane = v.pos.xy;
                return o;
            }

            half4 FragN(VaryN i) : SV_Target
            {
                float2 p = i.plane;
                if (BandA(p) > 0.985) discard;
                float2 q;
                float4 f = MarchFace(p, q);
                if (f.x < 0.004) discard;
                // an inner face stands square to the picture plane: its normal lies in it (a little toward the eye,
                // as the paint's own normal maps keep every face; world space, the eye is toward -z)
                half3 nrm = normalize(half3(f.zw * 0.92, -0.4));
                return half4(nrm * 0.5 + 0.5, f.x);
            }
            ENDHLSL
        }
    }
}
