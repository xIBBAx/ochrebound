// The stone the paintings never showed (3 Dec 2026). When the camera passes a recess, the inner face of its frame turns
// into view: the jamb of the Door's reveal, the oven's brick intrados, a pier of the walkway bridge. No painting has those
// pixels, so they are made here, and they must read as the same street, not as a filter laid over it. Everything below
// follows what a real face in that place does, at a scale the painting's own brushwork could have drawn:
//
//   light     the paint is the frame's own (sampled a hand's breadth into it, so the painted arris rim does not streak);
//             a face turned from the sun is lit by what fills shade in a sunlit street: warm bounce from the sunlit
//             paving under a soffit, cool skylight on a sill, a mix on a jamb (the hour's own tints, _OchreShHot /
//             _OchreShCool, the ones the children's shadows use). A face turned to the sun takes it only near the arris
//             (the opening's other side shades the depth) and only where the frame's front is sunlit (the paint's mask).
//   depth     less sky reaches deeper in; the inner corner where face meets back is a crease (contact occlusion).
//   wear      the arris is worn pale (edges are knocked and sun-bleached first); the sunlit upper face bleaches.
//   water     runoff from the head carries grime down a jamb in streaks (seeded per face, never two alike); rising
//             damp darkens the foot of a face at ground level with a pale salt line at its top (no damp in an oven).
//   fire      soot blackens the upper inner face of an opening with a fire in it, and the fire lights its lower faces.
//   tooth     three frequencies, never one noise: macro = the painted tone itself (kept), meso = coursing/tooling at
//             ~2.5 cm, micro = lime tooth at ~5 mm. Each band fades out before it reaches a pixel's footprint, so it
//             never shimmers or moires as the camera moves; a quarter-step of ordered dither keeps dark gradients from
//             banding.
// All maths is guarded: no division by zero, no normalize of a zero vector, no pow of a negative base.
#ifndef OCHRE_REVEALED_FACE
#define OCHRE_REVEALED_FACE

float4 _OchreSunDir;                      // SceneLighting: toward the sun (x right, y up, z to the camera)
half4 _OchreShCool, _OchreShHot;          // OchreShadowSystem: the hour's cool skylight and warm bounce shadow tints
float4 _OchreHearth1, _OchreHearth2;      // the forge's and the oven's fires: xy world, z radius, w intensity (breathes)
half4 _OchreHearthCol1, _OchreHearthCol2;

// ---------------------------------------------------------------------------------------------------- guarded maths
float2 OchreSafeNormalize(float2 v, float2 fallback)
{
    float l2 = dot(v, v);
    return l2 > 1e-12 ? v * rsqrt(l2) : fallback;
}
half OchreLuma(half3 c) { return dot(c, half3(0.2126, 0.7152, 0.0722)); }
// a tint's hue at unit brightness (a shadow colour says which way the shade leans, not how dark it is)
half3 OchreHue(half3 c) { return c / max(OchreLuma(c), 0.02); }

// ----------------------------------------------------------------------------------- noise (value noise, hashed)
float OchreHash12(float2 p)
{
    float3 p3 = frac(float3(p.xyx) * 0.1031);
    p3 += dot(p3, p3.yzx + 33.33);
    return frac((p3.x + p3.y) * p3.z);
}
float OchreValueNoise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    float2 u = f * f * (3.0 - 2.0 * f);
    float a = OchreHash12(i), b = OchreHash12(i + float2(1, 0)), c = OchreHash12(i + float2(0, 1)), d = OchreHash12(i + float2(1, 1));
    return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
}
// how much of a band of feature size `size` (m) survives a pixel footprint `fp` (m): 1 well above, 0 at ~1.5 px
half OchreBandKeep(float size, float fp) { return saturate(1.0 - fp * 1.5 / max(size, 1e-5)); }
// Jorge Jimenez's interleaved gradient noise: a per-pixel dither with no visible pattern
half OchreDither(float2 pixel) { return frac(52.9829189 * frac(dot(pixel, float2(0.06711056, 0.00583715)))) - 0.5; }

// ----------------------------------------------------------------------------------------------------- the face
struct OchreFace
{
    half3 paint;         // the frame's own paint at this face, LIT by the scene (linear)
    float2 n2;           // the face's normal in the picture plane (out of the stone, toward the eye's side)
    float depth;         // metres from the arris into the recess
    float depthMax;      // the recess's back plane (m)
    float2 coord;        // x: metres along the edge (stable on the stone), y: metres into the recess
    float2 footprint;    // metres per screen pixel along (coord.x, coord.y)
    half place;          // 0 at the opening's floor .. 1 at its head
    half sunFront;       // the frame front's painted sun term (mask R) here
    float2 worldPos;     // the face point in world metres (for fires)
    float seed;          // per face: different streaks on every jamb
    half groundLevel;    // 1: the opening stands on a street or step (damp), 0: raised (a sill, a hearth)
};

half3 OchreRevealedFace(OchreFace f)
{
    half3 c = f.paint;
    float2 sun2 = OchreSafeNormalize(_OchreSunDir.xy, float2(0.0, 1.0));
    half sunZ = max((half)_OchreSunDir.z, (half)0.2);
    // --- light: the face against the front it was painted as
    half reach = 1.0 - smoothstep(0.03, 0.32, f.depth);                         // the sun gets in only near the arris
    half faceSun = saturate(dot(f.n2, sun2) * length(_OchreSunDir.xy) / sunZ);  // a face square to the sun can take more than the front
    half sunOnFace = saturate(f.sunFront * reach * min(faceSun, 1.15));
    const half shade = 0.56;                                                    // a shaded lime face beside its sunlit front, as painted in the street
    half front = lerp(shade, 1.0, f.sunFront);
    half lightRatio = lerp(shade, 1.0, sunOnFace) / max(front, 0.05);
    // the shade's hue: bounce from the sunlit paving under a soffit (face looking down), skylight on a sill (looking up)
    half down = saturate(-f.n2.y), up = saturate(f.n2.y);
    half3 bounce = lerp(OchreHue(_OchreShHot.rgb), OchreHue(_OchreShCool.rgb), saturate(0.45 + 0.55 * up - 0.45 * down));
    half3 shadeTint = lerp(half3(1, 1, 1), bounce, 0.32 * (1.0 - sunOnFace));
    // --- depth: less sky deeper in, and the crease where the face meets the back
    half deep = saturate(f.depth / max(f.depthMax, 0.05));
    half crease = smoothstep(max(f.depthMax - 0.07, 0.0), f.depthMax, f.depth);
    half occl = (1.0 - 0.30 * deep) * (1.0 - 0.28 * crease);
    c *= shadeTint * (lightRatio * occl);
    // --- tooth: meso coursing (2.5 cm) and micro lime tooth (5 mm), each faded before it can alias
    float fpMax = max(f.footprint.x, f.footprint.y);
    half meso = (half)OchreValueNoise(f.coord * float2(40.0, 28.0) + f.seed * 17.0) - 0.5;
    half micro = (half)OchreValueNoise(f.coord * 200.0 + f.seed * 31.0) - 0.5;
    c *= 1.0 + 0.07 * meso * OchreBandKeep(0.025, fpMax) + 0.05 * micro * OchreBandKeep(0.005, fpMax);
    // --- wear: the arris knocked pale; the sunlit upper face bleached toward a chalky warm white
    half arrisBand = 0.016;
    half arrisAA = max((half)f.footprint.y, (half)1e-4);
    half arris = 1.0 - smoothstep(arrisBand - arrisAA, arrisBand + arrisAA, (half)f.depth);
    half3 chalk = half3(0.93, 0.86, 0.74) * max(OchreLuma(c), 0.05) / 0.86;
    c = lerp(c, max(c, chalk), 0.35 * arris);
    half bleach = sunOnFace * smoothstep(0.55, 1.0, f.place);
    c = lerp(c, OchreLuma(c).xxx * half3(1.04, 1.0, 0.94), 0.22 * bleach);
    // --- water: runoff streaks from the head down a jamb (a face whose normal is mostly sideways)
    half jamb = saturate(abs(f.n2.x) * 1.4 - 0.25);
    float lane = f.coord.y / 0.03 + f.seed * 7.3;                                   // streak lanes 3 cm wide across the face
    float li = floor(lane);
    half laneOn = (half)step(0.45, OchreHash12(float2(li, f.seed)));                // about half the lanes carry a streak
    half laneLen = 0.25 + 0.6 * (half)OchreHash12(float2(li + 13.0, f.seed));       // each runs its own way down
    half inLane = 1.0 - abs((half)frac(lane) - 0.5) * 2.0;                          // soft-sided, ...
    half laneKeep = OchreBandKeep(0.03, f.footprint.y);                             // ... and gone before it would alias
    half streak = laneOn * smoothstep(1.0 - laneLen, 1.0, f.place) * smoothstep(0.0, 0.7, inLane) * laneKeep;
    half underHead = smoothstep(0.82, 1.0, f.place);                                // the head's drip line itself
    half grime = jamb * saturate(0.55 * streak + 0.35 * underHead);
    c = lerp(c, c * half3(0.70, 0.66, 0.62), grime * 0.55);
    // --- fire: soot over a fire's opening, the fire's light on the faces below
    half fire = 0.0; half3 fireCol = 0;
    {
        float2 d1 = f.worldPos - _OchreHearth1.xy, d2 = f.worldPos - _OchreHearth2.xy;
        half near1 = _OchreHearth1.z > 0.01 ? (half)(1.0 - smoothstep(0.5, 1.4, length(d1))) : 0.0;
        half near2 = _OchreHearth2.z > 0.01 ? (half)(1.0 - smoothstep(0.5, 1.4, length(d2))) : 0.0;
        fire = max(near1, near2);
        fireCol = near1 >= near2 ? _OchreHearthCol1.rgb * saturate((half)_OchreHearth1.w) : _OchreHearthCol2.rgb * saturate((half)_OchreHearth2.w);
    }
    half soot = max(fire * smoothstep(0.35, 0.95, f.place), fire * up * 0.6);   // the head over the fire, and its sooty floor
    c = lerp(c, half3(0.055, 0.042, 0.035) + c * 0.18, 0.62 * soot);
    c += fireCol * c * (fire * (1.0 - f.place) * (0.25 + 0.55 * deep) * 0.85);
    // rising damp at a face that stands on the ground: darker, cooler, with a pale salt tide line at its top (an oven's
    // hearth is dry: no damp where a fire burns)
    half ground = f.groundLevel * (1.0 - fire);
    half dampTop = 0.16;
    half damp = ground * (1.0 - smoothstep(dampTop - 0.03, dampTop, f.place));
    half salt = ground * smoothstep(dampTop - 0.035, dampTop - 0.01, f.place) * (1.0 - smoothstep(dampTop - 0.01, dampTop + 0.012, f.place));
    c = lerp(c, c * half3(0.74, 0.74, 0.78), 0.6 * damp);
    c = lerp(c, max(c, OchreLuma(c).xxx * 1.18 + 0.02), 0.45 * salt * OchreBandKeep(0.01, f.footprint.x));
    return max(c, 0.0);
}
#endif
