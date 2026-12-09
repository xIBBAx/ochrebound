// Night of the Basin: night vision for the lit world (WorldLit, SpriteLitRipple, StreetModel, ArchView).
// Under moonlight the eye shifts to rods (Purkinje shift, peak 507 nm): warm afternoon ochres, greens and reds cool
// decisively into deep moonlit Prussian-indigo while preserving crisp tonal separation so every stone, roof, stair and
// silhouette stays clear. Wherever a warm lantern, hearth or lit window reaches (L0 red genuinely warmer than blue,
// excluding cool moonlight Ambient/Key), the paint recovers its full warm honey-amber colour.
// _OchreNight is SceneLighting's eased night weight: 0 by day, where this is an exact identity.
#ifndef OCHRE_NIGHT_VISION
#define OCHRE_NIGHT_VISION
half _OchreNight;
// Display-space colour under luminous midnight moonlight (calibrated to Midnight Watch Over the Aqueduct):
// cool Prussian-indigo shadows with silver-blue moonlit upper values while keeping terracotta roofs,
// living olive foliage, and hand-painted gouache brushwork rich and readable (never flat dark navy mud).
half3 OchreMoonlit(half3 c)
{
    half photopic = dot(c, half3(0.299, 0.587, 0.114));
    half scotopic = dot(c, half3(0.06, 0.50, 0.44));
    half mono = lerp(photopic, scotopic, 0.52);
    // the moon's tone curve (9 Dec 2026, owner: "brighter, cleaner, never flat"): an S-curve opens the values back up,
    // so lit tops, faces and recesses separate instead of sitting in one blue band
    half t = saturate(mono);
    half curved = t * t * (3.0 - 2.0 * t);
    half v = lerp(t, curved, 0.6) * 1.08 + 0.014;
    half3 rod = v.xxx * half3(0.66, 0.82, 1.22);
    half3 coolPaint = c * half3(0.80, 0.89, 1.14);
    half3 outC = lerp(rod, coolPaint, 0.52);
    // the brightest paint catches the moon: a silver lift on the tops of roofs, copings, leaves and robes
    outC += half3(0.50, 0.58, 0.70) * (smoothstep(0.50, 0.90, t) * 0.11);
    // Lift shadow indigo coolness gently so dark crevices read as deep royal indigo, not dead black
    half sh = (1.0 - saturate(photopic)) * (1.0 - saturate(photopic));
    outC += half3(0.008, 0.020, 0.064) * sh;
    return outC;
}
half3 OchreNightVision(half3 c, float2 lightingUV)
{
#if USE_SHAPE_LIGHT_TYPE_0
    if (_OchreNight <= 0.0) return c;
    half3 L0 = SAMPLE_TEXTURE2D(_ShapeLightTexture0, sampler_ShapeLightTexture0, lightingUV).rgb;
    // Cool moonlight Ambient & Key always have B > R; warm lanterns, hearths and lit windows have R > B.
    half lamp = saturate((L0.r - 0.85 * L0.b) * 6.0);
    // Bright self-lit fireboxes (banked bakery oven, forge coals) stay warm honey-amber even at core edges.
    half ember = smoothstep(0.20, 0.42, c.r - c.b) * smoothstep(0.34, 0.68, c.r);
    lamp = max(lamp, ember * 0.88);
    return lerp(c, OchreMoonlit(c), _OchreNight * (1.0 - lamp) * 0.90);
#else
    return c;
#endif
}
#endif
