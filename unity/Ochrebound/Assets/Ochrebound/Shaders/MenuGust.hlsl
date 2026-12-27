// The street's own wind in the turned world. Its gusts are bands that go down the street from left to right (GlobalWindField), and its
// banners, lanterns and washing swing as one of them passes. The leaves and cloths of the standing street, the houses beyond and the
// room take the same gust at the same moment: there is one wind.
#ifndef OCHRE_MENU_GUST
#define OCHRE_MENU_GUST
TEXTURE2D(_OchreWindTex); SAMPLER(sampler_OchreWindTex);
float4 _OchreWindWorld;                     // where the field begins along the street (m), one over its length, on

// 0 in a lull, 1 at the heart of a gust, at this place along the street
float MenuGust(float x) { return saturate((SAMPLE_TEXTURE2D_LOD(_OchreWindTex, sampler_OchreWindTex, float2(saturate((x - _OchreWindWorld.x) * _OchreWindWorld.y), 0.5), 0).r - 0.7) / 1.9); }

// How far (m) something at `at` is from where it was painted, that gives by `loose` metres and has a time of its own: it leans the way the wind
// goes, further in a gust, and shivers about that place, quicker and wider the harder it blows. Light things give more, so they lean more.
float3 MenuBlown(float3 at, float loose, float own, float4 waves, float on)
{
    float3 to = 0.0;
    [branch] if (loose * on > 0.0)
    {
        float g = MenuGust(at.x);
        to = loose * on * (float3(1.5 * g - 0.3, -0.35 * g, 0.0) + (0.35 + 0.95 * g) * float3(sin(waves.z + own), 0.6 * sin(waves.w + 1.7 * own), 0.7 * sin(waves.z + 2.3 * own + 1.1)));
    }
    return to;
}
#endif
