// Night of the Basin: night vision for the lit world (WorldLit, SpriteLitRipple). Moonlight alone drains the colours toward
// blue-grey, as the eye's night vision does; wherever a lamp, a window or a fire reaches (warm light in the 2D light
// texture of blend style 0: red well over half its blue, which the blue moonlight never is) the paint keeps its colour.
// _OchreNight is SceneLighting's eased night weight: 0 by day, where this is an exact identity.
#ifndef OCHRE_NIGHT_VISION
#define OCHRE_NIGHT_VISION
half _OchreNight;
half3 OchreNightVision(half3 c, float2 lightingUV)
{
#if USE_SHAPE_LIGHT_TYPE_0
    if (_OchreNight <= 0.0) return c;
    half3 L0 = SAMPLE_TEXTURE2D(_ShapeLightTexture0, sampler_ShapeLightTexture0, lightingUV).rgb;
    half lamp = saturate((L0.r - 0.5 * L0.b) * 5.0);
    half ln = dot(c, half3(0.299, 0.587, 0.114));
    half3 moonlit = lerp(ln.xxx * half3(0.80, 0.88, 1.12), c, 0.30);
    return lerp(c, moonlit, _OchreNight * (1.0 - lamp) * 0.75);
#else
    return c;
#endif
}
#endif
