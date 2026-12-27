// The painted recesses of the street and the mid-town (FacadeDepth.cs, tools/art/facade_relief.py, 3 Dec 2026). A plate
// is flat paint; a door set back in its reveal, a firebox inside its brick arch, an arch onto a passage are not. Each such
// opening has ONE rigid back plane at its own depth (a multiplane cel: what is inside moves as a whole, never a rubber
// sheet), and where the painter drew a reveal, a ramp from the opening's edge to the leaf. The plate's crop of those
// openings is _ReliefTex (R depth / rmax, G 0 floor .. 1 head, B thin foreground, A the back plane's depth inside the
// opening's outline), placed on the plate by _ReliefRect (plate uv) and scaled by _ReliefUvPerM (xy plate uv per metre,
// z rmax metres, w the plane's share of the street's scroll: 1 on the street, 0.48 for the mid-town).
//
// A pixel inside an outline marches the ray from the eye into the recess, the same lens as the walkway bridge's
// thickness (BridgeDepth): q(t) = p + t k s (p - eye), t in metres of recess, k = the street's depth ratio (with the
// breathing dolly), s = the plane's share of the street's scroll (a farther plane is a farther eye). The first paint it
// meets is what the eye sees: the back slides behind its frame as the camera passes and the frame's inner face turns
// into view (RevealedFace.hlsl makes that face). A pixel outside every outline is one tap and out: the wall never moves.
// Explicit-LOD taps only (gradients are undefined in a loop with a varying exit, WebGL and D3D alike).
#ifndef OCHRE_FACADE_RELIEF
#define OCHRE_FACADE_RELIEF
#include "Assets/Ochrebound/Shaders/RevealedFace.hlsl"

TEXTURE2D(_ReliefTex); SAMPLER(sampler_ReliefTex);
float4 _OchreFacadeEye;     // FacadeDepth: x depth ratio k, y march steps (0 = off), z strength 0..1 (eases it in / out)
#define OCHRE_RELIEF_SLOPE_PROBE 0.006   // metres either side of a hit along the march (~1.3 crop texels at 219 px/m)
#define OCHRE_RELIEF_CUT_SLOPE   24.0    // depth fall per metre that is a frame's cut, not a painted reveal (2-5)
#define OCHRE_RELIEF_LEAF        0.08    // leafiness above which a face sample is foliage, not stone (stone ~0.03)
#define OCHRE_RELIEF_STONE_MIX   0.45    // a face's lean toward its frames' measured stone (tools/art/facade_relief.py)

// how much a (linear) colour is foliage rather than stone or brick: green above the mean of red and blue (cream lime
// ~0.03, brick < 0, the street's yellow-green ivy ~0.2)
float OchreLeafiness(half3 c) { return c.g - 0.5 * (c.r + c.b); }
// _ReliefRect, _ReliefUvPerM, _ReliefStone (the frames' own stone, linear rgb) are per plate (MaterialPropertyBlock) and
// live in the including shader's UnityPerMaterial

struct OchreRelief
{
    float2 uv;          // where the eye sees the paint
    half moved;         // 1 inside an outline (the paint here is not the wall's own)
    half face;          // 0 .. 1: an inner face of the frame
    half thin;          // 0 .. 1: the ray passed behind thin foreground (ivy, a bush): its shade on the back
    half contact;       // 0 .. 1: the back's contact shade beside its frame
    float tHit;         // metres into the recess at the hit
    float depthMax;     // the opening's back plane (m)
    half place;         // 0 floor .. 1 head
    float2 n2;          // the face's normal in the picture plane
    float2 coord;       // the face's own coordinates: metres along its edge, metres into the recess
    float2 footprint;   // metres per screen pixel along coord
    float2 worldHit;    // the hit in world metres
    float seed;         // per face
    half3 faceAlbedo;   // the face's paint before light: the frame a hand's breadth in, averaged along the edge
    half stoneMix;      // how far the face goes to the frames' own stone (more where the frame front is leaves)
};

half4 OchreReliefAt(float2 uv)
{
    float2 span = max(_ReliefRect.zw - _ReliefRect.xy, float2(1e-6, 1e-6));
    float2 t = (uv - _ReliefRect.xy) / span;
    half inside = (half)(all(t >= 0.0) && all(t <= 1.0));
    return SAMPLE_TEXTURE2D_LOD(_ReliefTex, sampler_ReliefTex, saturate(t), 0) * inside;
}

// uv0: the fragment's plate uv; worldPos: its world xy; pxM: world metres per screen pixel
OchreRelief FacadeReliefMarch(float2 uv0, float2 worldPos, float pxM)
{
    OchreRelief r = (OchreRelief)0;
    r.uv = uv0; r.n2 = float2(0.0, 1.0);
    // one exit (the D3D compiler cannot follow a struct through early returns): every test gates the body
    bool live = _OchreFacadeEye.y >= 1.0 && _OchreFacadeEye.z > 0.001 && _ReliefRect.z > _ReliefRect.x
             && all(uv0 >= _ReliefRect.xy) && all(uv0 <= _ReliefRect.zw);      // far from every opening: not even a tap
    half4 s0 = 0;
    [branch] if (live) s0 = OchreReliefAt(uv0);
    [branch] if (live && s0.a >= 0.004)                                 // else outside every outline: the wall, as painted
    {
        float planeShare = _ReliefUvPerM.w;
        // The menu's camera lifts off and the street stands up as it is built, with a door, an oven and arches of its own (MenuStreet): these
        // recesses have closed again before it does.
        float kept = _OchreOrbit.w > 0.5 && planeShare > 0.9 ? max(1.0 - smoothstep(0.02, 0.09, dot(_MenuShare, 1.0)), 0.002) : 1.0;
        float rmax = max(_ReliefUvPerM.z, 0.01) * _OchreFacadeEye.z * kept;    // metres at 1.0 (strength eases the whole recess)
        float tMax = max(s0.a * rmax, 1e-3);                            // this opening's back plane
        float2 v = worldPos - OchreEyeThrough(worldPos, OchreEyeXY(), planeShare);     // the eye's offset on screen, metres
        float kShare = _OchreFacadeEye.x * saturate(planeShare);
        float2 D = v * kShare * _ReliefUvPerM.xy;                       // plate uv travelled per metre of recess
        int n = (int)clamp(_OchreFacadeEye.y, 2.0, 16.0);
        float dt = tMax / n, tLo = 0.0, tHi = tMax;
        [loop] for (int s = 1; s <= 16; s++)
        {
            if (s > n) break;
            float t = s * dt;
            if (t >= OchreReliefAt(uv0 + D * t).r * rmax) { tHi = t; break; }
            tLo = t;
        }
        [unroll] for (int b = 0; b < 5; b++)
        {   // the surface between the last free tap and the first in paint
            float m = 0.5 * (tLo + tHi);
            if (m >= OchreReliefAt(uv0 + D * m).r * rmax) tHi = m; else tLo = m;
        }
        float2 q = uv0 + D * tHi;
        half4 sq = OchreReliefAt(q);
        half4 sLo = OchreReliefAt(uv0 + D * tLo);                       // just inside the opening, before the hit
        float vLen = length(v);
        float2 dirW = OchreSafeNormalize(v, float2(1.0, 0.0));          // the march's way across the picture
        float dtPerPx = pxM / max(kShare * vLen, 1e-4);                 // metres of recess one screen pixel spans on a face
        float2 uvPerM = max(abs(_ReliefUvPerM.xy), float2(1e-6, 1e-6));
        // what the ray met: the back plane, the painter's reveal (a gentle ramp: its own paint, displaced), or the frame's
        // cut, where the whole depth falls within a texel (a face no painting has). The refined hit always lies ON the
        // surface, so its depth says nothing; the slope across the hit, along the march, does: a reveal falls 2-5 m per
        // metre, a cut ~100 (one bilinear texel)
        float2 e = dirW * uvPerM * OCHRE_RELIEF_SLOPE_PROBE;
        float slope = (OchreReliefAt(q - e).r - OchreReliefAt(q + e).r) * rmax / (2.0 * OCHRE_RELIEF_SLOPE_PROBE);
        // a face is born at zero width at the arris: eased over its first ~1.5 px of depth so the arris never stairs
        half arrisEase = (half)saturate(tHi / max(0.006, 1.5 * dtPerPx));
        half faceRaw = (half)smoothstep(OCHRE_RELIEF_CUT_SLOPE * 0.4, OCHRE_RELIEF_CUT_SLOPE, slope) * arrisEase;
        half thinHit = (half)saturate(sq.b * 2.5 - 0.75);
        r.moved = 1.0;
        r.face = faceRaw * (1.0 - thinHit);
        r.thin = faceRaw * thinHit;
        r.tHit = tHi;
        r.depthMax = tMax;
        r.place = sLo.a > 0.004 ? sLo.g : s0.g;
        r.n2 = -dirW;                                                   // the face looks back toward the eye's side
        float2 qm = q / uvPerM;                                         // plate metres: fixed on the stone as the eye moves
        float2 tangent = float2(-r.n2.y, r.n2.x);
        r.coord = float2(dot(qm, tangent), tHi);
        r.footprint = float2(pxM, dtPerPx);
        r.worldHit = worldPos + (q - uv0) / uvPerM;
        r.seed = OchreHash12(float2(floor(dot(qm, r.n2) * 4.0), sign(r.n2.x) + 2.0 * sign(r.n2.y)));
        // what to sample: a face, a hand's breadth into its frame (the painted arris rim would streak along the face);
        // behind thin foreground, the back just before it; else the back plane where the ray landed
        float2 uvFace = q + dirW * uvPerM * 0.035;
        [branch] if (r.face >= 0.5)
        {   // the face is the frame's STONE: where ivy or a leaf is painted over the frame's front at that point, look a
            // little deeper in and to either side along the edge, and take the least leafy (a leaf drawn back along the
            // face reads as a smear; the real jamb behind a hanging leaf is bare stone)
            float2 tang = float2(-dirW.y, dirW.x) * uvPerM;
            half3 col = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, uvFace, 0).rgb;
            float best = OchreLeafiness(col);
            [branch] if (best > OCHRE_RELIEF_LEAF)
            {
                float2 cand[4] = { q + dirW * uvPerM * 0.09, q + dirW * uvPerM * 0.16, uvFace + tang * 0.06, uvFace - tang * 0.06 };
                [unroll] for (int c = 0; c < 4; c++)
                {
                    half3 cc = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, cand[c], 0).rgb;
                    float l = OchreLeafiness(cc);
                    if (l < best) { best = l; uvFace = cand[c]; col = cc; }
                }
            }
            // a feature of the frame's front (a hinge pin, a chip) drawn back along the face would streak: the face keeps
            // the frame's coursing from three taps along its edge and leans toward the frames' own stone; where the
            // front is leaves on every side, it is that stone
            r.faceAlbedo = (col + SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, uvFace + tang * 0.02, 0).rgb
                                + SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, uvFace - tang * 0.02, 0).rgb) * (1.0 / 3.0);
            r.stoneMix = (half)lerp(OCHRE_RELIEF_STONE_MIX, 1.0, saturate((best - 0.02) / (OCHRE_RELIEF_LEAF - 0.02)));
        }
        // behind a hanging leaf no painting shows what is there: the frames' own stone in the leaf's shade (FacadeReliefPaint),
        // lit where the leaf is (never the back's last colour drawn out behind it: a smear)
        r.uv = r.face >= 0.5 ? uvFace : q;
        // the back's contact shade beside its frame: four taps 5 cm round the landing point
        [branch] if (faceRaw < 0.5)
        {
            float2 o = 0.05 * uvPerM;
            half occ = 0.0;
            occ += saturate((sq.r - OchreReliefAt(q + float2(o.x, 0)).r) * rmax / 0.18);
            occ += saturate((sq.r - OchreReliefAt(q - float2(o.x, 0)).r) * rmax / 0.18);
            occ += saturate((sq.r - OchreReliefAt(q + float2(0, o.y)).r) * rmax / 0.18);
            occ += saturate((sq.r - OchreReliefAt(q - float2(0, o.y)).r) * rmax / 0.18);
            r.contact = occ * 0.25;
        }
    }
    return r;
}

// the paint a made face or a leaf's shade carries into the lights (WorldLit's OchreLitFragment lights it as the albedo)
half3 FacadeReliefPaint(OchreRelief r)
{
    half3 face = lerp(r.faceAlbedo, (half3)_ReliefStone.rgb, r.stoneMix);
    half3 warmShade = lerp(half3(1, 1, 1), OchreHue(_OchreShHot.rgb), 0.3);
    half3 behindLeaf = (half3)_ReliefStone.rgb * warmShade * 0.6;          // the stone behind a hanging leaf, in its shade
    return r.face >= r.thin ? face : behindLeaf;
}
half FacadeReliefPaintMix(OchreRelief r) { return r.moved > 0.5 ? max(r.face, r.thin) : 0.0; }

// the relief's own shading on the lit paint (linear): the made face's light and weathering, and the back's contact shade
half3 FacadeReliefShade(half3 lit, OchreRelief r, half sunFront)
{
    if (r.moved < 0.5) return lit;
    if (r.face > 0.001)
    {
        OchreFace f;
        f.paint = lit; f.n2 = r.n2; f.depth = r.tHit; f.depthMax = r.depthMax;
        f.coord = r.coord; f.footprint = r.footprint; f.place = r.place; f.sunFront = sunFront;
        f.worldPos = r.worldHit; f.seed = r.seed; f.groundLevel = 1.0;
        lit = lerp(lit, OchreRevealedFace(f), r.face);
    }
    half3 warmShade = lerp(half3(1, 1, 1), OchreHue(_OchreShHot.rgb), 0.3);
    if (r.contact > 0.001) lit *= lerp(half3(1, 1, 1), warmShade * 0.8, r.contact * (1.0 - r.face));
    return lit;
}
#endif
