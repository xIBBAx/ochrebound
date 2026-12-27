// What moves in the painted world round the title page. Nothing is drawn over the paint and nothing is blurred: the paint itself is
// read from a few pixels to the side, by a wave far longer than the step, so a leaf leans and a cloud goes its way and no line bends
// that should not (tools/art/menuworld/life.py says where, painting by painting). One clock (MenuCameraRig): it stops with the
// world when the game is paused, and under Reduced Motion everything stands as it was painted.
#ifndef OCHRE_MENU_AIR
#define OCHRE_MENU_AIR
float4 _MenuWind;                       // four waves, radians, every one of them whole in the clock's round
float4 _MenuAir;                        // x how much moves at all, z the flames' unrest, w the street's own gust, here, 0..1
float4 _MenuGiant;                      // breath -1..1, lean -1..1, lids 0 open..1 shut, his eyes on the player 0 or 1
float4 _MenuClock;                      // x 0..1 round the clock, y its length in seconds, z 0..1 round eight of its rounds: the clouds' own way is as long
float4 _MenuLook;                       // where the player's hand is, as his eyes follow it (of the eyes' own picture)

// The clouds: the whole sky goes round the horizon from left to right, here faster, there slower. `free` is 0 near every outline.
float3 MenuDrift(float3 d, half free)
{
    float h = 0.0105 * sin(dot(d, float3(5.1, 7.3, -3.7)) - _MenuWind.x) + 0.0062 * sin(dot(d, float3(-8.9, 4.6, 6.3)) - _MenuWind.y);
    return float3(d.z, 0.16 * sin(dot(d, float3(3.7, -5.2, 6.1)) - _MenuWind.y), -d.x) * (-h * free * _MenuAir.x);
}

// Which way the wind goes in each painting: down the street, from its first step to its last, as the painter's eye had it (his own right and up, in heights of the picture).
static const float2 MenuEast[4] = { float2(0.211, -0.240), float2(0.559, -0.086), float2(0.346, 0.441), float2(-0.211, 0.032) };
// Leaves and cloth, in a painting's own frame (m: r leaves, b cloth): they lean with the gust and shiver.
float2 MenuStir(half4 m, float2 uv, float2 east)
{
    float2 s = 0;
    [branch] if (m.r + m.b > 0.004)
    {
        float g = 0.40 + _MenuAir.w * (0.75 + 0.35 * sin(uv.x * 5.0 - _MenuWind.y * 2.0)), lean = _MenuAir.w * (0.8 + 0.2 * sin(uv.x * 9.0 + uv.y * 7.0 - _MenuWind.y * 3.0)) - 0.2;
        s.x = m.r * g * (0.00078 * sin(uv.x * 47.0 + uv.y * 29.0 - _MenuWind.z) + 0.00040 * sin(uv.x * 83.0 - uv.y * 61.0 - _MenuWind.w));
        s.y = m.r * g * 0.00062 * sin(uv.x * 38.0 - uv.y * 53.0 - _MenuWind.w);
        s.x += m.b * (0.5 + 0.9 * _MenuAir.w) * (0.00125 * sin(uv.y * 21.0 + uv.x * 13.0 - _MenuWind.z) + 0.0005 * sin(uv.y * 44.0 - _MenuWind.w));
        s.y += m.b * (0.5 + 0.9 * _MenuAir.w) * 0.0009 * sin(uv.x * 34.0 + uv.y * 9.0 - _MenuWind.z);
        s -= east * (lean * (0.0034 * m.r + 0.0042 * m.b));      // (paint is read from upwind: what is seen has gone downwind)
        s *= _MenuAir.x;
    }
    return s;
}
// Light goes through a leaf and through cloth: as a gust turns them they let more of it through, brighter and yellower, and the crown
// glitters where the wind goes over it. Round the mean of the paint, so that a painting at rest is as bright as it was painted.
half3 MenuShine(half4 m, float2 uv)
{
    half gust = 0.5 + 0.5 * sin(uv.x * 7.0 - uv.y * 3.0 - _MenuWind.y * 2.0), one = 0.5 + 0.5 * sin(uv.x * 71.0 + uv.y * 53.0 - _MenuWind.z), two = 0.5 + 0.5 * sin(uv.x * 43.0 - uv.y * 67.0 - _MenuWind.w);
    return 1.0 + _MenuAir.x * (half3(1.0, 1.06, 0.55) * (m.r * (0.36 * gust * one * two + 0.10 * gust - 0.07)) + half3(1.0, 0.94, 0.80) * (m.b * 0.13 * (gust * one - 0.25)));
}

// The giant's own frame (v up). The mist about his chest never moves; from there up he rises with his breath, the shoulders widen,
// and the head, one piece, leans a little after it.
float2 MenuBreathe(float2 uv)
{
    uv = float2((uv.x * 2504.0 - 570.0) / 1888.0, 1.0 - (1.0 - uv.y) * 1668.0 / 1260.0);     // measured on the painting's own piece of him, head and chest
    float b = _MenuGiant.x * _MenuAir.x * 0.5 + 0.0, up = smoothstep(0.10, 0.56, uv.y), side = uv.x - 0.40, chest = smoothstep(0.08, 0.30, uv.y) * smoothstep(0.62, 0.40, uv.y);
    float2 s = float2(-side * chest * 0.011, -0.0066 * up) * b;
    float head = smoothstep(0.40, 0.58, uv.y) * smoothstep(0.30, 0.17, abs(side)); float2 a = float2(side * 1.498, uv.y - 0.42);
    s += float2(-a.y / 1.498, a.x) * (0.0042 * _MenuGiant.y * _MenuAir.x * head);
    float2 e = (uv - float2(0.385, 0.45)) / float2(0.085, 0.11); s.x += 0.0011 * _MenuAir.x * exp(-dot(e, e)) * sin(uv.y * 24.0 - _MenuWind.z);     // the beard, in the wind
    return s * float2(1888.0 / 2504.0, 1260.0 / 1668.0);
}

// The stars of the turned sky: like the street's own, small soft points, a few of them larger. Each has one cell of a grid laid on the
// six sides of a cube, never touches the cell's edge, and is never drawn smaller than a pixel: it dims instead, so it cannot glitter.
half3 MenuStars(float3 d)
{
    float3 a = abs(d); float side; float2 uv;
    if (a.y >= a.x && a.y >= a.z) { uv = d.xz / a.y; side = d.y > 0.0 ? 1.0 : 2.0; } else if (a.x > a.z) { uv = d.zy / a.x; side = d.x > 0.0 ? 3.0 : 4.0; } else { uv = d.xy / a.z; side = d.z > 0.0 ? 5.0 : 6.0; }
    float pixel = 2.0 / max(unity_CameraProjection._m11 * _ScreenParams.y, 1.0); half3 sum = 0.0;
    [unroll] for (int k = 0; k < 2; k++)
    {
        float grid = k == 0 ? 11.0 : 31.0; float2 g = uv * grid, cell = floor(g); float3 h = frac(sin(float3(dot(float3(cell, side), float3(127.1, 311.7, 74.7)), dot(float3(cell, side), float3(269.5, 183.3, 246.1)), dot(float3(cell, side), float3(113.5, 271.9, 124.6)))) * 43758.5453);
        float size = (k == 0 ? 0.0016 : 0.00085) * (0.7 + 0.6 * h.z), r = max(size, pixel * 0.9), q = length(g - cell - 0.12 - 0.76 * h.xy) / grid / r;
        half on = step(0.42, frac(h.z * 7.31)), beat = 1.0 + 0.24 * _MenuAir.x * sin(6.2831853 * (_MenuClock.x * floor(53.0 + 67.0 * h.x) + h.y));      // each has a beat of its own, one in two to four seconds
        half3 hue = lerp(half3(0.80, 0.88, 1.0), half3(1.0, 0.86, 0.80), step(0.86, h.y));
        sum += hue * (on * beat * (k == 0 ? 0.85 : 0.55) * (size * size / (r * r)) * (exp(-q * q) + 0.10 * exp(-q * 0.9)));
    }
    return sum;
}
#endif
