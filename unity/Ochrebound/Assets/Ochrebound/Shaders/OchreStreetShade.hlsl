// The street's shadows and the fig's leaf light on the street as it is built (Runtime/Game/Menu/World/MenuStreet.cs). On the flat street two
// quads lay them over the painting (Resources/Shaders/OchreShadowComposite.shader, OchreCanopyDapple.shader); a quad stays where the flat street
// was, so once the street stands each thing asks for them where it stands now, through the same coverage (OchreShadowSystem draws it from the
// figures as they stand in this very frame: MenuStreet.Place moves them before it). The two hand over in the window in which the painted-only
// paint gives way (_OchreStand.y): the quads fade out as the street's own shade comes in, and at the first step of the turn nothing has changed.
#ifndef OCHRE_STREET_SHADE
#define OCHRE_STREET_SHADE
TEXTURE2D(_OchreShTex); SAMPLER(sampler_OchreShTex);
float4 _OchreShRect;            // the coverage's world rect: min xy, 1/size (OchreShadowSystem)
float4 _OchreShWarm[3];         // the fires' warmth in the shade: xy light, z radius, w strength (0 = none)
float _OchreShLive;             // 1 while the coverage is drawn (Balanced and up); Eco has none
float4 _OchreDappleRect;        // the fig's leaf light: its quad's min xy, 1/size
float4 _OchreDapple;            // x its strength (0 = none), y the leaves' size (m)
float _OchreWorldTime; float4 _OchreWind;

float OchreLeafHash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
float OchreLeafNoise(float2 p)
{
    float2 i = floor(p), f = frac(p); f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(OchreLeafHash(i), OchreLeafHash(i + float2(1, 0)), f.x), lerp(OchreLeafHash(i + float2(0, 1)), OchreLeafHash(i + float2(1, 1)), f.x), f.y);
}

// What the two quads would multiply a place of the street by (linear colour), for a thing that stands at world xy wxy now: the same sums as
// theirs, by the share the standing street has taken over.
half3 OchreStreetShade(float2 wxy)
{
    const half k = (half)_OchreStand.y;
    half3 m = half3(1, 1, 1);
    if (k <= 0.0) return m;
    const float2 uv = (wxy - _OchreShRect.xy) * _OchreShRect.zw;
    if (_OchreShLive > 0.5 && all(uv > 0.0) && all(uv < 1.0))          // past the coverage's frame nothing was drawn (a clamped edge would streak)
    {
        const half cover = SAMPLE_TEXTURE2D_LOD(_OchreShTex, sampler_OchreShTex, uv, 0).r;
        half warm = 0;
        [unroll] for (int i = 0; i < 3; i++) { const float4 h = _OchreShWarm[i]; warm = max(warm, h.w * saturate(1.0 - length(wxy - h.xy) / max(h.z, 1e-3))); }
        m = lerp(half3(1, 1, 1), lerp(_OchreShCool.rgb, _OchreShHot.rgb, warm), saturate(cover) * k);
    }
    const float2 q = (wxy - _OchreDappleRect.xy) * _OchreDappleRect.zw;  // the fig's quad's own uv
    if (_OchreDapple.x > 0.0 && all(q > 0.0) && all(q < 1.0))
    {
        const float t = _OchreWorldTime, breeze = saturate(_OchreWind.x);
        const float2 sway = float2(sin(t * 0.61) * 0.07 + sin(t * 1.37) * 0.025, sin(t * 0.43) * 0.03) * breeze;
        const float2 p = (wxy + sway) / _OchreDapple.y;
        const float leaves = OchreLeafNoise(p) * 0.65 + OchreLeafNoise(p * 2.13 + 7.1) * 0.35;
        const half shade = smoothstep(0.42, 0.62, leaves);
        const half edge = smoothstep(0.0, 0.22, q.x) * smoothstep(1.0, 0.78, q.x) * smoothstep(0.0, 0.12, q.y) * smoothstep(1.0, 0.55, q.y);
        const half d = saturate(shade * edge * _OchreDapple.x * 3.0);
        const half3 tint = lerp(half3(0.62, 0.60, 0.72), saturate(_OchreShCool.rgb + 0.40), 0.55);
        m *= lerp(half3(1, 1, 1), tint, d * k);
    }
    return m;
}
#endif
