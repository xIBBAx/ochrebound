// Night of the Basin: the night air is the night sky's own colour (5 Dec 2026, owner: the giants "should not look someone
// forcefully fitted in this world but should look as part of the world at night"). Whatever is far away (the far range,
// its clouds, the far city, the aqueduct, the giants and the mists round them) fades at night into the colour of the sky
// directly behind it, not into one fixed haze: the first night's fixed haze was lighter than the night wash, so every
// far cloud bank and giant stood out from the sky as a pale shape with a hard edge. NightOfTheBasin publishes the sky's
// colour down its height (the wash's four stops, at the wash's own world height, with the wash's gain): _OchreNightAirY.z
// is 0 outside the night (and in the editor), where the caller's own haze is used, exactly as before.
#ifndef OCHRE_NIGHT_AIR
#define OCHRE_NIGHT_AIR
float4 _OchreNightAirY;                                            // world y of the sky's top (x) and its foot (y); z: 1 when set
half4 _OchreNightAir0, _OchreNightAir1, _OchreNightAir2, _OchreNightAir3;   // the sky's colour (display) at 0, 0.55, 0.85, 1 of its height
half _OchreNightStreet;                                            // 1 on the street, 0 on the High Parapet (NightOfTheBasin)
half3 OchreNightAir(float worldY, half3 fallback)
{
    if (_OchreNightAirY.z < 0.5) return fallback;
    float f = saturate((_OchreNightAirY.x - worldY) / max(_OchreNightAirY.x - _OchreNightAirY.y, 1e-3));
    half3 c = lerp(_OchreNightAir0.rgb, _OchreNightAir1.rgb, (half)saturate(f / 0.55));
    c = lerp(c, _OchreNightAir2.rgb, (half)saturate((f - 0.55) / 0.30));
    c = lerp(c, _OchreNightAir3.rgb, (half)saturate((f - 0.85) / 0.15));
    return c;
}
#endif
