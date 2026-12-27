// Which way a flat plane of the street is looked at, for everything on it that has depth of its own (the recesses in the
// walls, the land behind the aqueduct's arches, the thickness of the bridge). All of them ask where the eye is, on the
// picture, and go in along the line from it. While the menu's camera is turned that line is the true ray from the true
// lens to the plane at its true distance, so a recess stays a recess from every side, wherever on the street it is.
#ifndef OCHRE_RAY
#define OCHRE_RAY
float4 _OchreOrbit;                         // the street camera's x and y, D in metres, 1 while the view is turned
float4 _OchreOrbitEye;                      // the turned lens, in the world
// xy: the point, in the street's metres; eye: the street's own eye; share: 1 - the plane's parallax factor
float2 OchreEyeThrough(float2 xy, float2 eye, float share)
{
    if (_OchreOrbit.w < 0.5) return eye;
    float k = 1.0 / max(share, 0.02), D = _OchreOrbit.z;
    float3 ray = float3(_OchreOrbit.xy + (xy - _OchreOrbit.xy) * k, D * (k - 1.0)) - _OchreOrbitEye.xyz;
    float2 v = ray.xy * (D / max(ray.z, 0.05));
    return xy - v * min(1.0, 11.0 / max(length(v), 1e-3));      // past 50 degrees a recess shows no more of its side: its paint has none
}
#endif
