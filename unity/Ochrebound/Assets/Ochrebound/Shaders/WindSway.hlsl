#ifndef OCHRE_WIND_SWAY
#define OCHRE_WIND_SWAY
// The town's wind for sprites (set every frame by WindService): x strength, y direction sign, z time.
float4 _OchreWind;

float3 OchreWind(float3 positionOS, float2 uv)
{
    float3 wp = mul(UNITY_MATRIX_M, float4(positionOS, 1.0)).xyz;
    float h = saturate(lerp(uv.y, 1.0 - uv.y, _Anchor));
    h = pow(h, max(0.5, _Bend));
    float t = _OchreWind.z * _Speed;
    float lean = _OchreWind.x * (0.65 + 0.35 * sin(t * 0.7 + wp.x * 0.45));          // the gust, travelling along x
    float flutter = _Flutter * (sin(t * 3.1 + wp.x * 2.3 + uv.x * 5.0) * 0.6 + sin(t * 5.3 + wp.x * 4.1) * 0.4);
    float dx = (lean + flutter * (0.4 + _OchreWind.x)) * _Sway * h * (_OchreWind.y == 0 ? 1.0 : _OchreWind.y);
    float sx = max(1e-4, length(float3(UNITY_MATRIX_M[0].x, UNITY_MATRIX_M[1].x, UNITY_MATRIX_M[2].x)));
    positionOS.x += dx / sx;
    positionOS.y -= abs(dx) * 0.18 * h / sx;                                            // bending, not stretching
    return positionOS;
}
#endif
