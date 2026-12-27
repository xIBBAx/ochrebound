// What every surface of the world round the title page shares: the room's place on the street, the way it is let into the
// street's own frame, and its light by hour and by night. The street's frame is the street's own.
#ifndef OCHRE_MENU_WORLD
#define OCHRE_MENU_WORLD
#include "Assets/Ochrebound/Shaders/NightAir.hlsl"
#include "Assets/Ochrebound/Shaders/MenuAir.hlsl"
#include "Assets/Ochrebound/Shaders/MenuLight.hlsl"
#include "Assets/Ochrebound/Shaders/MenuMist.hlsl"
half _MenuHere;                         // 1 while the room stands where it was painted, 0 anywhere else along the street
float4 _MenuFrame;                      // the street's own frame, in its metres: middle, half size
float4 _MenuFrame2;                     // x how far above the eye the street's own sky ends (its metres)
half4 _MenuIn;                          // how far what stands inside that frame is let in: x the lane, y the masonry, z along its edge; w: 1 on the ways off the film in the children's room
half4 _OchreHazeColor; half _OchreHazeShift;     // the hour's air (SceneLighting): none in the afternoon all this was painted in
static half MenuWetHere = 0.0;          // 1 on the channel's water (MenuShell.shader)
static half MenuCloseHere = 0.0;        // 1 where the far sky's painting has a leaf or a tile of a house close by before it: no mist lies between
half4 _MenuHour, _MenuHourShade;        // the hour's daylight against the afternoon these were painted in: on what the sun reaches, and in the shade

// Whatever of this world would show inside the street's frame (a corner of a house in a gap between the planes, a pier beside
// the eye) comes in with the turn; all that lies outside the frame is simply there. Along the frame's inner edge, where the
// planes' own paint thins out, it comes in first (z): no line of sky opens between the two.
half MenuLet(float3 p, bool masonry)
{
    half in_ = masonry ? _MenuIn.y : _MenuIn.x;
    if (in_ > 0.999) return 1.0;
    float z = p.z + _OchreOrbit.z; if (z < 0.05) return masonry ? max(in_, _MenuIn.x) : 1.0;
    float2 d = abs((p.xy - _MenuFrame.xy) * (_OchreOrbit.z / z)) - _MenuFrame.zw; float e = max(d.x, d.y);
    return max(in_, max(smoothstep(-0.004, 0.004, e), _MenuIn.z * smoothstep(-0.30, 0.0, e)));
}

// The night's own sky, in every direction: the colour the street's sky has at that height (NightAir.hlsl), so that where the street's
// painted sky ends this one goes on; a trace of the painted clouds, with the moon on them; and stars, none of them through a cloud.
half3 MenuNightSky(float3 dir, half3 d, half3 star)
{
    float ahead = max(dir.z, 0.35 * length(dir.xz)); half3 air = OchreNightAir(_OchreOrbit.y + dir.y / max(ahead, 1e-4) * _OchreOrbit.z, half3(0.07, 0.13, 0.27)) * 0.94;
    half cloud = smoothstep(0.60, 0.94, d.r);
    return air + half3(0.028, 0.038, 0.062) * cloud + star * (1.0 - cloud);
}

// Night is the street's own night (NightVision.hlsl), and so is the air of the hour: what stands far down the street goes into it as the
// street's own planes do. far: the world by direction only; glow: a flame in the paint; land: 1 for what stands before the far sky, 0 for
// the sky; star: the stars in that direction; warm: what the lamps give here; open_: how much of the night's own light finds its way here
// (1 under the open sky); air_: what the eye gathers on the way.
half3 MenuLit(half3 c, float3 p, half far, half glow, half land, half3 star, half3 warm, half open_, half3 air_, half leaves)
{
    // what stands in the painted sun is brighter and warmer than what stands in its shade; the open sky is lit through and through
    half sunny = far > 0.5 && land < 0.5 ? 0.8 : saturate(smoothstep(0.08, 0.42, dot(c, half3(0.3, 0.6, 0.1))) * (0.55 + 1.5 * (c.r - c.b)));
    c *= lerp(_MenuHourShade.rgb, _MenuHour.rgb, sunny);
    [branch] if (far < 0.5 && _MenuSun.a > 0.0) c *= MenuCloud(p) * (1.0 - half3(0.20, 0.17, 0.12) * (leaves * sunny * _MenuSun.a));
    half3 paint = c * (1.0 - saturate(glow * 1.4));
    half away = far > 0.5 ? 0.42 * land * (1.0 - MenuCloseHere) : smoothstep(14.0, 95.0, distance(p, _WorldSpaceCameraPos)) * 0.42;
    [branch] if (_OchreNight > 0.0 || _OchreHazeShift > 0.0)
    {
        half3 d = LinearToSRGB(c), was = d;
        d = lerp(d, _OchreHazeColor.rgb, away * _OchreHazeShift * (1.0 - _OchreNight));
        [branch] if (_OchreNight > 0.0)
        {
            half3 moon = OchreMoonlit(d) * (lerp(0.62, 0.80, far * (1.0 - MenuCloseHere)) * lerp(0.50, 1.0, open_)), air = OchreNightAir(_OchreOrbit.y + 1.0, half3(0.10, 0.18, 0.36));
            // The puddles and the channel were painted under a blue sky with white clouds. By night they mirror the night: dark, a dull glint left of the brightest strokes.
            // In the channel the clouds are pink as well, where its stones never are bluer than they are green. Far off a wet lane throws back the pale air low over the land, so there the paint stays.
            half low = min(d.r, min(d.g, d.b)), high = max(d.r, max(d.g, d.b)), wet = 0.0;
            [branch] if (far < 0.5 && p.y < -0.70)
            {
                wet = max(smoothstep(0.14, 0.24, d.b - d.r), smoothstep(0.74, 0.88, high) * smoothstep(0.24, 0.13, high - low));
                if (abs(p.z + 4.0) < 0.405) wet = max(wet, smoothstep(-0.07, 0.01, d.b - d.g));
                wet = max(wet, MenuWetHere);                          // the channel's own water knows that it is water
                wet *= smoothstep(-0.70, -0.76, p.y) * smoothstep(46.0, 24.0, distance(p, _WorldSpaceCameraPos));
            }
            moon = lerp(moon, OchreNightAir(_OchreOrbit.y + 3.0, half3(0.07, 0.13, 0.27)) * 0.55 + moon * half3(0.16, 0.19, 0.24) + half3(0.10, 0.13, 0.19) * smoothstep(0.86, 0.98, low), wet);
            moon = lerp(moon, air, away); if (far > 0.5) moon = lerp(MenuNightSky(p, d, star), moon, land);
            d = lerp(d, lerp(moon, was * half3(1.12, 1.0, 0.80), saturate(glow * 1.4)), _OchreNight);     // a painted flame keeps its own light
        }
        c = SRGBToLinear(saturate(d));
    }
    [branch] if (far < 0.5 && _MenuMist.x > 0.0) c = SRGBToLinear(lerp(LinearToSRGB(c), _MenuMistColor.rgb, MENU_MIST(p)));
    half3 more = paint * warm + air_;
    [branch] if (more.r + more.g + more.b > 0.0005) c = MenuFilm(c, more);
    return c;
}
half3 MenuLit(half3 c, float3 p, half far, half glow, half land, half3 star) { half3 warm = 0.0; if (far < 0.5) warm = MenuLamps(p); return MenuLit(c, p, far, glow, land, star, warm, 1.0, 0.0, 0.0); }
half3 MenuLit(half3 c, float3 p, half far, half glow) { return MenuLit(c, p, far, glow, 1.0, 0.0); }
#endif
