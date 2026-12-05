// Night of the Basin: night vision for the lit world (WorldLit, SpriteLitRipple). Under the moon the eye sees with its rods:
// blue and green keep their value and red sinks (the Purkinje shift), and the colours pale toward a moonlit blue, but
// they do not go grey (5 Dec 2026, owner: "make the things more visible at night": the first night kept 30 % of the
// paint's colour and the whole street read as one grey). Wherever a lamp, a window or a fire reaches (warm light in the
// 2D light texture of blend style 0: red well over half its blue, which the blue moonlight never is) the paint keeps its
// colour. _OchreNight is SceneLighting's eased night weight: 0 by day, where this is an exact identity.
#ifndef OCHRE_NIGHT_VISION
#define OCHRE_NIGHT_VISION
half _OchreNight;
// display-space colour as the night eye takes it: luminance mostly from the rods' curve (peak 507 nm: blue-green), the
// colour half kept and cooled toward the moon
half3 OchreMoonlit(half3 c)
{
    half photopic = dot(c, half3(0.299, 0.587, 0.114));
    half scotopic = dot(c, half3(0.08, 0.52, 0.40));
    half mono = lerp(photopic, scotopic, 0.6);
    return lerp(mono.xxx * half3(0.80, 0.91, 1.15), c * half3(0.88, 0.96, 1.10), 0.5);
}
half3 OchreNightVision(half3 c, float2 lightingUV)
{
#if USE_SHAPE_LIGHT_TYPE_0
    if (_OchreNight <= 0.0) return c;
    half3 L0 = SAMPLE_TEXTURE2D(_ShapeLightTexture0, sampler_ShapeLightTexture0, lightingUV).rgb;
    half lamp = saturate((L0.r - 0.5 * L0.b) * 5.0);
    return lerp(c, OchreMoonlit(c), _OchreNight * (1.0 - lamp) * 0.8);
#else
    return c;
#endif
}
#endif
