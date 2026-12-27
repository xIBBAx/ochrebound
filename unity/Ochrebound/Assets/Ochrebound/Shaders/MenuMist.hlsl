// Morning mist in the lane: in the first hour it lies over the water and the wet stones, knee deep, in slow billows some metres wide, and goes down
// the street with the air. It is worked out along the look, from where that comes down into it to the place looked at, at four places on the way: near
// by it is a breath over the stones, and the farther and flatter the look, the more of it lies there. No sheet hangs anywhere, and what stands in it
// stands in it: the feet of the quay and of the houses first.
#ifndef OCHRE_MENU_MIST
#define OCHRE_MENU_MIST
float4 _MenuMist;                       // x how thick it is where it lies (one over m; 0 at every other hour and at home), y how high it stands (m), z how far it has gone down the street (0..1 of its own pattern)
half4 _MenuMistColor;                   // its colour as the screen shows it (sRGB)
#define MENU_LANE -0.80                 // the lane (y, m)
#define MENU_MIST(p) MenuMist(p, TEXTURE2D_ARGS(_OchreCloudTex, sampler_OchreCloudTex))      // billows: the soft pattern of the street's own clouds
half MenuMist(float3 p, TEXTURE2D_PARAM(air, sampler_air))
{
    float3 e = _WorldSpaceCameraPos, v = p - e; float high = _MenuMist.y, top = MENU_LANE + 3.4 * high;
    if (p.y > top || e.y < top + 0.1) return 0.0;                                             // (the eye is always above it)
    float from = (e.y - top) / (e.y - p.y), way = length(v) * (1.0 - from), lod = clamp(log2(way * (0.25 * 256.0 / 84.0)), 0.0, 4.5), sum = 0.0;
    [unroll] for (int i = 0; i < 4; i++)
    {
        float3 q = e + v * lerp(from, 1.0, (i + 0.5) * 0.25);
        float n = smoothstep(0.24, 0.76, SAMPLE_TEXTURE2D_LOD(air, sampler_air, float2(q.x / 84.0 - _MenuMist.z, q.z / 38.0 + 0.13), lod).r);
        sum += exp(-max(q.y - MENU_LANE, 0.0) / (high * (0.45 + 1.1 * n))) * (0.25 + 1.5 * n);
    }
    return (half)(0.80 * (1.0 - exp(-_MenuMist.x * way * 0.25 * sum)));
}
#endif
