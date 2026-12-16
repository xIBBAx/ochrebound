#ifndef OCHRE_WIND_SWAY
#define OCHRE_WIND_SWAY
// The town's wind for sprites. Two sources, both set every frame:
//  - WindService: _OchreWind = (strength at the camera, direction sign, wind clock, 0) (the old single vector)
//  - GlobalWindField (Hero Frame world): the same Core WindField sampled along the whole street into _OchreWindTex
//    (R = along-wind speed / base strength, G = lift), so a gust is a band that visibly travels left to right and
//    every banner, vine, sheet and leaf answers it when the band reaches its own x; _OchreWindWorld = (x0, 1/width,
//    on, half a texel if feet stir the mist, otherwise 0). The players' wakes: _OchrePlayerPos = (Ishia xy, Kai xy), _OchrePlayerVel = their damped wake velocity
//    (it springs back after they pass), so cloth and leaves part around a child walking by and settle again.
float4 _OchreWind;
float _OchrePressWind;   // seconds into the title's single travelling valley breeze
float4 _OchreWindWorld;
float4 _OchrePlayerPos, _OchrePlayerVel;
TEXTURE2D(_OchreWindTex); SAMPLER(sampler_OchreWindTex);

float2 OchreGustAt(float x)
{
    if (_OchreWindWorld.z < 0.5) return float2(_OchreWind.x, 0.0);
    float u = saturate((x - _OchreWindWorld.x) * _OchreWindWorld.y);
    return SAMPLE_TEXTURE2D_LOD(_OchreWindTex, sampler_OchreWindTex, float2(u, 0.5), 0).rg;
}

// how far a point is pushed by the children walking past (metres, world): away from them and along their motion
float2 OchreWake(float2 wp)
{
    float2 push = 0;
    [unroll] for (int k = 0; k < 2; k++)
    {
        float2 p = k == 0 ? _OchrePlayerPos.xy : _OchrePlayerPos.zw;
        float2 v = k == 0 ? _OchrePlayerVel.xy : _OchrePlayerVel.zw;
        float2 d = wp - (p + float2(0, 0.8));                       // about the chest, not the feet
        float fall = exp(-dot(d, d) / (0.85 * 0.85));
        float sp = length(v);
        push += (v * 0.055 + normalize(d + 1e-4) * sp * 0.03) * fall;
    }
    return push;
}

float3 OchreWind(float3 positionOS, float2 uv)
{
    float3 wp = mul(UNITY_MATRIX_M, float4(positionOS, 1.0)).xyz;
    float h = saturate(lerp(uv.y, 1.0 - uv.y, _Anchor));
    h = pow(h, max(0.5, _Bend));
    float t = _OchreWind.z * _Speed;
    float2 g = OchreGustAt(wp.x);
    // The simulation and its wind texture stay held. Only the cloth already
    // drawn in this pass moves. The far edge returns exactly to rest at 5 s.
    if (_OchrePressWind > 0.0)
    {
        float arrival = 2.0 * saturate(wp.x / 14.0);
        float age = saturate((_OchrePressWind - arrival) / 3.0);
        float gust = 16.0 * age * age * (1.0 - age) * (1.0 - age);
        g += float2(0.43, 0.08) * gust;
        t += gust * (0.5 + 1.6 * age);
    }
    float lean = g.x * (0.75 + 0.25 * sin(t * 0.7 + wp.x * 0.45));                 // the gust where this sprite stands
    float flutter = _Flutter * (sin(t * 3.1 + wp.x * 2.3 + uv.x * 5.0) * 0.6 + sin(t * 5.3 + wp.x * 4.1) * 0.4);
    float dir = (_OchreWind.y == 0 ? 1.0 : _OchreWind.y);
    // Scale flutter cleanly to zero when wind is stilled (Reduced Motion or Still Basin Wind) rather than leaving 40 % chatter.
    float calmK = saturate(abs(g.x) * 2.5);
    float dx = (lean + flutter * (0.4 * calmK + g.x)) * _Sway * h * dir;
    float2 wake = OchreWake(wp.xy) * h;
    dx += wake.x;
    float sx = max(1e-4, length(float3(UNITY_MATRIX_M[0].x, UNITY_MATRIX_M[1].x, UNITY_MATRIX_M[2].x)));
    float sy = max(1e-4, length(float3(UNITY_MATRIX_M[0].y, UNITY_MATRIX_M[1].y, UNITY_MATRIX_M[2].y)));
    float signX = UNITY_MATRIX_M[0].x < 0.0 ? -1.0 : 1.0;
    positionOS.x += (dx * signX) / sx;
    positionOS.y += (wake.y * 0.5 + g.y * _Sway * 0.25 * h - abs(dx) * 0.18 * h) / sy;   // bending, not stretching
    return positionOS;
}
#endif
