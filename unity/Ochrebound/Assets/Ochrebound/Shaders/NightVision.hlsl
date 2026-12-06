// Night of the Basin: night vision for the lit world (WorldLit, SpriteLitRipple, StreetModel, ArchView).
// Under moonlight the eye shifts to rods (Purkinje shift, peak 507 nm): warm afternoon ochres, greens and reds cool
// decisively into deep moonlit Prussian-indigo while preserving crisp tonal separation so every stone, roof, stair and
// silhouette stays clear. Wherever a warm lantern, hearth or lit window reaches (L0 red genuinely warmer than blue,
// excluding cool moonlight Ambient/Key), the paint recovers its full warm honey-amber colour.
// _OchreNight is SceneLighting's eased night weight: 0 by day, where this is an exact identity.
#ifndef OCHRE_NIGHT_VISION
#define OCHRE_NIGHT_VISION
half _OchreNight;
// Display-space colour as the nocturnal eye takes it: deep moonlit Purkinje indigo with clear readable structure.
half3 OchreMoonlit(half3 c)
{
    half photopic = dot(c, half3(0.299, 0.587, 0.114));
    half scotopic = dot(c, half3(0.06, 0.50, 0.44));
    half mono = lerp(photopic, scotopic, 0.68);
    half3 rod = mono.xxx * half3(0.58, 0.76, 1.18);
    half3 coolPaint = c * half3(0.68, 0.84, 1.16);
    return lerp(rod, coolPaint, 0.34);
}
half3 OchreNightVision(half3 c, float2 lightingUV)
{
#if USE_SHAPE_LIGHT_TYPE_0
    if (_OchreNight <= 0.0) return c;
    half3 L0 = SAMPLE_TEXTURE2D(_ShapeLightTexture0, sampler_ShapeLightTexture0, lightingUV).rgb;
    // Cool moonlight Ambient & Key always have B > R; warm lanterns, hearths and lit windows have R > B.
    half lamp = saturate((L0.r - 0.85 * L0.b) * 7.0);
    // Bright self-lit fireboxes (banked bakery oven, forge coals) stay warm amber even at core edges.
    half ember = smoothstep(0.22, 0.45, c.r - c.b) * smoothstep(0.38, 0.72, c.r);
    lamp = max(lamp, ember * 0.85);
    return lerp(c, OchreMoonlit(c), _OchreNight * (1.0 - lamp) * 0.90);
#else
    return c;
#endif
}
#endif
