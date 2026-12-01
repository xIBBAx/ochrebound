#ifndef OCHRE_GRASS_PART
#define OCHRE_GRASS_PART
// Interactive grass (owner, 28 Nov 2026): a tuft sways on the town's one wind (WindSway.hlsl: the gust band, the flutter,
// the children's wake) and PARTS where a boot comes down: GrassField sets, every frame,
//   _OchreFootPosA = Ishia's latest planted foot (x, y, press, foot velocity x)
//   _OchreFootPosB = Kai's      (x, y, press, foot velocity x)
// press is a damped spring on the CPU: it rises at the plant, then falls back with a small overshoot, so the blades bend
// away from the boot, spring back a little past upright and settle. Single pass per light mode, no geometry shader
// (WebGL 2), every value per vertex (so batching and the SRP batcher keep working).
float4 _OchreFootPosA, _OchreFootPosB;

float OchreFootPush(float3 wp, float4 f)
{
    float d = wp.x - f.x;
    float near = saturate(1.0 - abs(d) / max(0.05, _PartRadius));
    near *= near;
    float level = saturate(1.0 - abs(wp.y - f.y) / 0.45);              // only grass at the boot's own level
    float side = d >= 0.0 ? 1.0 : -1.0;
    return (side * _Part * f.z + clamp(f.w, -3.0, 3.0) * 0.012 * saturate(f.z)) * near * level;
}

float3 OchreGrass(float3 positionOS, float2 uv)
{
    float3 p = OchreWind(positionOS, uv);
    float3 wp = mul(UNITY_MATRIX_M, float4(positionOS, 1.0)).xyz;
    float h = pow(saturate(uv.y), max(0.5, _Bend));                     // the root stays; the tips travel
    float dx = (OchreFootPush(wp, _OchreFootPosA) + OchreFootPush(wp, _OchreFootPosB)) * h;
    float sx = max(1e-4, length(float3(UNITY_MATRIX_M[0].x, UNITY_MATRIX_M[1].x, UNITY_MATRIX_M[2].x)));
    float sy = max(1e-4, length(float3(UNITY_MATRIX_M[0].y, UNITY_MATRIX_M[1].y, UNITY_MATRIX_M[2].y)));
    float signX = UNITY_MATRIX_M[0].x < 0.0 ? -1.0 : 1.0;
    p.x += (dx * signX) / sx;
    p.y -= abs(dx) * 0.35 * h / sy;                                      // a pressed blade bows, it does not stretch
    return p;
}
#endif
