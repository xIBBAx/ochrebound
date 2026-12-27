// The street as it is built (Runtime/Game/Menu/World/MenuStreet.cs, tools/art/menuworld/street): every thing of its painting a solid of its
// own, a table with legs, a roof with tiles on its slope, a door in its wall. A corner carries the place where the painter put it on the
// flat street (its rest), how far back it stands, and how it comes down or up on the way there. As the menu's camera leaves home the
// street stands up by _OchreStand.x: at 0 it is the painting itself, point for point, at 1 every thing is where it really stands.
// What it is painted with and what light falls on it are asked for at its rest, where both were made.
#ifndef OCHRE_STANDING_STREET
#define OCHRE_STANDING_STREET
float4 _MenuWind, _MenuAir;                 // the rig's one clock (MenuAir.hlsl)
float4 _OchrePainted;                       // the place the Sound page's painting was made from (xy), one over its distance to the street (z), and how near the eye is to it, 0..1 (w)

// That painting was made over the flat street. Seen from its own painter's place each thing of the standing one lies on the ray it was painted on, as
// deep as it really stands: the picture is the painting's, and nothing has given up its depth. A step away it is where it stands. (Only the upper
// half of the paper stall comes into that picture.) What part of the flat street that is, 0..1; how far a place of it is on its ray; and, in y, how
// much of what is only painted there is back: that waits until the look is all but there, for from beside it a painted beam is a stain on the wall.
float OchreInThatPicture(float2 rest) { return smoothstep(3.0, 4.4, rest.y) * (1.0 - smoothstep(5.6, 8.4, rest.x)); }
float2 OchreOnItsRay(float2 rest) { return OchreInThatPicture(rest) * float2(_OchrePainted.w, _OchreStand.w); }

struct OchreStood { float4 clip; float2 rest, here; half there, shade; };      // here: where it stands now (world xy)

// at: the rest and, in z, the depth; how: dx, dy (m), stir (m), phase, all over eight; kind: 0 paint that goes as the street stands up, 1/255 what
// comes in its place, else twice the shade it stands in
OchreStood OchreStandUp(float3 at, float4 how, half kind)
{
    const float2 painted = OchreOnItsRay(at.xy); const float w = _OchreStand.x, ray = painted.x, left = _OchreStand.y * (1.0 - painted.y);
    const bool goes = kind < 0.002, comes = !goes && kind < 0.006;
    OchreStood o; o.rest = at.xy; how *= 8.0;
    o.there = goes ? 1.0 - left : comes ? left : 1.0;
    o.shade = goes || comes ? 1.0 : lerp(1.0, 2.0 * kind, w * (1.0 - ray));
    const float3 stir = how.z * w * _MenuAir.x * (0.5 + _MenuAir.w) * float3(sin(_MenuWind.z + how.w), 0.6 * sin(_MenuWind.w + 1.7 * how.w), 0.7 * sin(_MenuWind.z + 2.3 * how.w + 1.1));
    const float3 p = float3(at.xy + lerp(w * how.xy, (at.xy - _OchrePainted.xy) * (w * at.z * _OchrePainted.z), ray), w * at.z); o.here = p.xy;
    o.clip = TransformWorldToHClip(p + stir);
    // At the very start of a turn all of it lies within a finger's breadth, too close for the depth buffer to tell apart. So the depth is that of
    // a street already a quarter up: the point pushed on along the eye's own ray, by one factor for all that stands equally deep, so a face
    // stays a face. Nothing of it ever stands before the walk the children are on (z 0), and paint that is going lies a hair before what comes.
    const float deep = max(w, 0.25) * (at.z < 0.0 ? 0.03 * at.z : at.z) + (goes ? 0.004 : 0.010), eye = _WorldSpaceCameraPos.z;
    o.clip.z += UNITY_MATRIX_P._m23 * (max(p.z - eye, 0.5) / max(deep - eye, 0.5) - 1.0);
    if (o.there <= 0.0) o.clip = float4(2.0, 2.0, 2.0, 1.0);                  // gone: no triangle at all
    return o;
}

// The 2D lights are worked out on the flat street (its normals are drawn there, MenuStreet): they are read where the rest lies in this
// picture. Past the picture's edge they are folded back in; a clamped edge would be drawn out in streaks.
float2 OchreStoodLight(float2 rest)
{
    const float4 c = mul(UNITY_MATRIX_VP, float4(rest, 0.0, 1.0));
    float2 uv = c.xy / max(c.w, 0.05) * 0.5 + 0.5;
#if UNITY_UV_STARTS_AT_TOP
    uv.y = 1.0 - uv.y;
#endif
    uv = 1.0 - abs(1.0 - abs(uv));
    return clamp(uv, 0.5 / _ScaledScreenParams.xy, 1.0 - 0.5 / _ScaledScreenParams.xy);
}

#endif
