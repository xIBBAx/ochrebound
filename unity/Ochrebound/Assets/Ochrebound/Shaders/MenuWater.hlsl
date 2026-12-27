// The water in the lane's channel, which lies below its kerbs (tools/art/menuworld/water.py). It is the painters' own water carried along: the strip kept for the
// channel, and in each painting whatever water he painted there. Four copies a quarter of a round apart go down the channel, each carried on from half a round
// behind its own place to half a round ahead, and no copy is ever seen to begin or end. Laid over one another, shifted copies lose their contrast; these weights
// are chosen so that nothing is lost: their sum is one, and so is the sum of their squares, at every moment.
// Each round every copy comes from another place along the channel, so nothing is seen twice within the clock's four minutes.
#ifndef OCHRE_MENU_WATER
#define OCHRE_MENU_WATER
float4 _MenuFlow;                       // x the clock in rounds of a copy (0 to 120, whole), y how long one lasts (s), z 1 while anything moves, w the clock's own round 0..1
float4 _MenuHigh;                       // how high each painting's eye stood (m)
TEXTURE2D(_Ripple); SAMPLER(sampler_Ripple);
#define WATER_LINE -0.948               // above it the kerb's wet inner side, below it the water (y, m)
#define WATER_LONG 8.96                 // one length of the strip (m)
#define WATER_WIDE 0.516                // from stone to stone (m)

struct Stream { float4 w, d, from; };   // what each copy counts for, how far it has been carried (m), and which place along the channel it came from (0..1)

// across: 0 at the near stone, 1 at the far one. The stream is quick in the middle and slow along the stones.
Stream MenuStream(float across)
{
    Stream s; float t = 4.0 * _MenuFlow.x, n = floor(t), q = t - n; float4 step_ = n + float4(0.0, 1.0, 2.0, 3.0), quarter = fmod(step_, 4.0); float pace = 0.42 * lerp(1.0, 0.3, smoothstep(0.25, 1.0, abs(2.0 * across - 1.0)));
    // the two copies nearest the middle of their round do the work, the two outer ones take away what would be too much
    const float whole = 1.9106332, sine = 0.9428090; float go = sin((1.0 - q) * whole) / sine, come = sin(q * whole) / sine, rest = 0.25 * (1.0 - go - come);
    s.w = rest + go * (abs(quarter - 2.0) < 0.5 ? 1.0 : 0.0) + come * (abs(quarter - 1.0) < 0.5 ? 1.0 : 0.0);
    s.d = pace * _MenuFlow.y * ((quarter + q) * 0.25 - 0.5) * _MenuFlow.z; s.from = frac(fmod(floor(step_ * 0.25 + 0.01), 120.0) * 0.6180340 + float4(0.0, 0.29, 0.61, 0.83)) * _MenuFlow.z;
    s.w = lerp(float4(1.0, 0.0, 0.0, 0.0), s.w, _MenuFlow.z);
    return s;
}

// Small ripples, two sizes of them, each going down the channel at its own pace; slopes along the channel and across it. (dx, dy: how far one pixel is, m)
float2 MenuRipples(float2 p, float2 dx, float2 dy)
{
    float2 a = SAMPLE_TEXTURE2D_GRAD(_Ripple, sampler_Ripple, float2(p.x / 1.6 - frac(82.0 * _MenuFlow.w), p.y / 1.6), dx / 1.6, dy / 1.6).rg, b = SAMPLE_TEXTURE2D_GRAD(_Ripple, sampler_Ripple, float2(p.x / 0.9 - frac(101.0 * _MenuFlow.w), 0.37 - p.y / 0.9), dx / 0.9, dy / 0.9).rg;
    return (a - 0.502 + (b - 0.502) * float2(1.0, -1.0)) * _MenuFlow.z;
}
// The slopes the sun is mirrored by: the same ripples drawn out along the stream, as a painter puts his strokes, and carried down it.
float2 MenuStrokes(float2 p, float2 dx, float2 dy)
{
    const float2 s = float2(1.0 / 3.6, 1.0 / 1.1), z = float2(1.0 / 2.4, -1.0 / 0.8);
    float2 a = SAMPLE_TEXTURE2D_GRAD(_Ripple, sampler_Ripple, p * s - float2(frac(28.0 * _MenuFlow.w), 0.0), dx * s, dy * s).rg, b = SAMPLE_TEXTURE2D_GRAD(_Ripple, sampler_Ripple, p * z + float2(-frac(47.0 * _MenuFlow.w), 0.37), dx * z, dy * z).rg;
    return (a - 0.502 + (b - 0.502) * float2(1.0, -1.0)) * _MenuFlow.z;
}
#endif
