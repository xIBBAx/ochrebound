// The turned view of the title page (MenuOrbit). The street is drawn by a level orthographic camera and its planes are moved
// by their parallax factor. When the menu's camera turns, the same planes stand at their true depths instead,
// D / (1 - f), and are drawn 1 / (1 - f) larger: from the street's own eye that is the same picture (ADR 2).
// Everything a shader works out from the world (cloud shadow, haze height, facade relief) was authored in the street's
// metres, so it is asked for there: the point is carried back along its ray from the street's eye to the street.
// _OchreOrbit is zero outside the turned view, where every function here is an exact identity.
#ifndef OCHRE_ORBIT
#define OCHRE_ORBIT
#include "Assets/Ochrebound/Shaders/OchreRay.hlsl"
float4 _MenuShare;                          // how far the view has gone to each of the menu's other four, 0..1 (0 in the street's own picture)
float4 _OchreStand;                         // x: how far the street stands up as it is built, 0..1; y: how far what is only painted on it has given way; z: how far back its solid models go (m); w: how near the look is to the Sound painter's place, for what is only painted (MenuStreet; 0 in the street's own picture)
float2 OchreEyeXY() { return _OchreOrbit.w > 0.5 ? _OchreOrbit.xy : _WorldSpaceCameraPos.xy; }
float2 OchreStreetXY(float3 p)
{
    if (_OchreOrbit.w < 0.5) return p.xy;
    const float2 q = _OchreOrbit.xy + (p.xy - _OchreOrbit.xy) * (_OchreOrbit.z / max(_OchreOrbit.z + p.z, 0.05));
    // what belongs to the standing street has gone straight back from its place on the flat one, not along a ray
    return _OchreStand.x > 0.0 ? lerp(p.xy, q, p.z < -0.5 ? 1.0 : smoothstep(4.0, 7.0, p.z)) : q;
}
// The street's solid models (pots, baskets, the spinning wheel) have a depth of their own from the first. The painted street stands up from
// nothing, and until it is a quarter up its depths are written as if it were (OchreStand.hlsl): so are theirs, or a wall behind a pot would
// pass before it. z: the point's, in the world; back comes what clip.z needs, nothing in the street's own picture.
float OchreModelDepth(float z)
{
    const float w = _OchreStand.x, eye = _WorldSpaceCameraPos.z;
    if (_OchreOrbit.w < 0.5 || w <= 0.0) return 0.0;
    const float deep = max(w, 0.25) * (z + _OchreStand.z * (1.0 - w));
    return UNITY_MATRIX_P._m23 * (max(z - eye, 0.5) / max(deep - eye, 0.5) - 1.0);
}
// Where to read the 2D lights. The renderer works it out per vertex and divides by w there, which is right only for a plane
// square to the lens: on a turned plane it is taken from the pixel itself.
half2 OchreLightUV(half2 vertexUV, float4 positionCS)
{
    return _OchreOrbit.w > 0.5 ? half2(positionCS.xy / _ScaledScreenParams.xy) : vertexUV;
}
// The street's paintings run half a metre past every frame the street camera can show. Turned, that spare paint is where each
// plane hands over to the world behind it. xy: the street's metres; f: the plane's parallax factor.
// The street's own plane only thins out at its foot, over the lane: to the left and above it the west house goes on in the same
// paint, and past it every roof and tree is whole.
// From the High Parapet the turned lens looks west past the place where the far plates begin (45 to 60 degrees from straight ahead; the
// street camera sees 42 at its widest). There they thin out, and what stands behind them is the world's one painted distance.
float _OchreWest;                           // 1 while the menu's camera is turned up there, 0 in the street
half OchreWestEnd(float2 xy, float gone, float whole)
{
    return _OchreWest > 0.5 ? (half)smoothstep(gone, whole, (xy.x - _OchreOrbit.x) / _OchreOrbit.z) : 1.0;
}
// Towards the giant the street's own sky gives way to one painted distance (sky and far town in one piece): from 19 to 32 degrees to
// the right of straight ahead, and only as the view leaves the street. xy: the street's metres.
half OchreSkyEnd(float2 xy)
{
    if (_OchreOrbit.w < 0.5) return 1.0;
    return (half)(1.0 - smoothstep(0.34, 0.62, (xy.x - _OchreOrbit.x) / _OchreOrbit.z) * smoothstep(0.04, 0.30, dot(_MenuShare, 1.0))) * OchreWestEnd(xy, -1.26, -0.97);
}
half OchreEdge(float2 xy, float f)
{
    if (_OchreOrbit.w < 0.5) return 1.0;
    float2 up = float2(smoothstep(-0.86, -0.34, xy.y), smoothstep(8.46, 7.86, xy.y));
    if (abs(f) < 0.01) return (half)up.x;
    float left = f > 0.6 ? smoothstep(-19.4, -14.0, xy.x) : f > 0.4 ? smoothstep(-0.21, 0.35, xy.x) : smoothstep(-0.92, -0.42, xy.x);
    return (half)(up.x * up.y * left) * (f > 0.93 ? OchreSkyEnd(xy) : f > 0.8 ? OchreWestEnd(xy, -1.26, -0.97) : f > 0.6 ? OchreWestEnd(xy, -1.68, -1.10) : 1.0);
}
// By night a dark wash lies over the painted day sky, and the two end in the same place: where both grow thin the day would shine
// through as a pale band. So by night the sky has let go before the wash over it begins to. xy: the street's metres; night: 0..1.
half OchreUnderWash(float2 xy, float f, float night)
{
    if (_OchreOrbit.w < 0.5 || f < 0.93) return 1.0;
    const float away = smoothstep(0.04, 0.30, dot(_MenuShare, 1.0));
    float gone = smoothstep(7.86, 7.26, xy.y) * (1.0 - smoothstep(0.08, 0.34, (xy.x - _OchreOrbit.x) / _OchreOrbit.z) * away) * lerp(1.0, OchreWestEnd(xy, -0.97, -0.80), away);
    return (half)lerp(1.0, gone, saturate(night));
}
// A far plate's own end, across the picture (its paint stops at 0.907 of the width; the sky's goes to the last column and is
// carried on by its mirror image, which ends where it began). Each plate lies over the end of the one before it.
half OchreEnds(float u, float f)
{
    if (_OchreOrbit.w < 0.5 || f < 0.4) return 1.0;
    return (half)(f > 0.93 ? smoothstep(0.0, 0.12, u) : smoothstep(0.905, 0.80, u));
}
// The middle town's plate keeps the soft shadow of two things that were taken out of it, under its own bottom line (its last yard, from
// two thirds of the width on, is whole and stays). A level lens never shows it, a turned one does. uv: the plate's own.
half OchreSpare(float2 uv, float f)
{
    if (_OchreOrbit.w < 0.5 || abs(f - 0.52) > 0.03) return 1.0;
    return (half)max(smoothstep(0.0885, 0.0915, uv.y), step(0.667, uv.x));
}
#endif
