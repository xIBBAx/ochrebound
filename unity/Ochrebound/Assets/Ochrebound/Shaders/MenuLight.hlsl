// The light in the turned world that is not in its paint. The paintings have their own sun and their own shade, and those stay as they were
// painted; what is added here moves, or burns only after dark:
//   the shade of clouds, the very clouds whose shade goes over the street; the shade of leaves on the loggia's sunlit stone;
//   the sun in the room's air, standing in the arches, and by night the moon; the magic lantern's beam;
//   the four lamps, with the soft shades they throw and the light that comes back off the walls (traced, tools/art/menuworld/light);
//   the street's own fires and lanterns, drawn out in the wet lane below them.
// All of it is laid under the paint, not over it: the paint is opened up into the light that would have made it, the new light joins it
// there, and both go through the film together (ACES, Stephen Hill's fit). So a lamp on pale plaster goes to cream and never to a flat
// patch, and where no light is added the paint comes out as it went in.
#ifndef OCHRE_MENU_LIGHT
#define OCHRE_MENU_LIGHT
half4 _MenuSun;                         // rgb: the most the room's air gives where the sun (or the moon) stands in it, by the hour; a: how clear the sun shines (0 under cloud and at night)
float4 _MenuRoom;                       // x how far along the street the room has come (m), y the magic lantern's beam, z the smoke's way (0..1, whole in the clock's round)
half4 _MenuLampMap[4];                  // what each lamp gives where its map is full
float4 _MenuLamps[4];                   // the same lamps for what has no map: xyz, how far they carry
half4 _MenuLampCols[4];                 // their light; a: how far a thing turned away from it still has some
float4 _MenuFires[10];                  // the fires and lanterns of the street, on its own plane: xy; w: any burning at all
half4 _MenuFireCols[10];                // as bright as each burns this moment
TEXTURE2D(_OchreCloudTex); SAMPLER(sampler_OchreCloudTex); float4 _OchreCloud; half _OchreCloudCut;
#define MENU_SUN float2(-0.404, 1.079)  // how far the paintings' sun goes sideways and up for a metre it goes out into the street (22 degrees west of straight ahead, 45 up)

half3 MenuFilm(half3 c, float3 light)
{
    const float3x3 back = float3x3(0.643038, 0.311187, 0.045775, 0.059269, 0.931436, 0.009295, 0.005962, 0.063929, 0.930118);
    const float3x3 into = float3x3(0.59719, 0.35458, 0.04823, 0.07600, 0.90834, 0.01566, 0.02840, 0.13383, 0.83777);
    const float3x3 out_ = float3x3(1.60475, -0.53108, -0.07367, -0.10208, 1.10813, -0.00605, -0.00327, -0.07276, 1.07602);
    float3 x = clamp(mul(back, (float3)c), 0.0, 0.97), a = 1.0 - 0.983729 * x, b = 0.0245786 - 0.4329510 * x;
    float3 v = (sqrt(b * b + 4.0 * a * (0.000090537 + 0.238081 * x)) - b) / (2.0 * a) + mul(into, light);
    return saturate(c + (half3)mul(out_, (v * (v + 0.0245786) - 0.000090537) / (v * (0.983729 * v + 0.4329510) + 0.238081) - x));
}

// A cloud's shade lies where the sun's ray through this place meets the street's own plane, so it goes over the houses, the lane and
// the street's planes in one piece.
half MenuCloud(float3 p)
{
    float2 q = (p.xy - p.z * MENU_SUN) * _OchreCloud.x + _OchreCloud.yz * _OchreCloud.w;
    half n = SAMPLE_TEXTURE2D_LOD(_OchreCloudTex, sampler_OchreCloudTex, q, 0).r * 0.65 + SAMPLE_TEXTURE2D_LOD(_OchreCloudTex, sampler_OchreCloudTex, q * 2.3 + 0.37, 0).r * 0.35;
    return 1.0 + 0.12 * _MenuSun.a * (1.0 - _OchreCloudCut) * (0.3 - smoothstep(0.42, 0.70, n));
}

// The lamps for what flies, hangs and stands about without a map: the same light, without the shades.
half3 MenuLamps(float3 p)
{
    half3 warm = 0.0;
    [branch] if (_MenuLamps[0].w > 0.0)
    {
        const float2 soft[4] = { float2(0.06, 0.8), float2(1.6, 0.62), float2(0.06, 2.0), float2(0.06, 0.6) };
        float3 n = cross(ddy(p), ddx(p)); n *= (dot(n, _WorldSpaceCameraPos - p) < 0.0 ? -1.0 : 1.0) / max(length(n), 1e-12);
        for (int i = 0; i < 4; i++)
        {
            float3 l = _MenuLamps[i].xyz - p; float r2 = dot(l, l), far = _MenuLamps[i].w * _MenuLamps[i].w; float w = saturate(1.0 - r2 * r2 / (far * far));
            warm += _MenuLampCols[i].rgb * (half)(min(1.0 / (r2 + soft[i].x), soft[i].y) * w * w * lerp(saturate(dot(n, l) / sqrt(max(r2, 1e-6))), 1.0, _MenuLampCols[i].a));
        }
    }
    return warm;
}

// The lane is wet. Looking up the street by night one sees in it, between the joints, the fires that burn above the quay: the look is
// thrown back up off the stones to the plane they stand in, and the further it has to go, the more the stones' own rounding draws them out.
half3 MenuWet(float3 p, half lum)
{
    half3 sum = 0.0; float3 v = normalize(p - _WorldSpaceCameraPos);
    [branch] if (_MenuFires[0].w > 0.0 && v.z > 0.03 && p.z < 0.0)
    {
        float far = -p.z / v.z; float2 q = p.xy + float2(v.x, -v.y) * far, soft = 1.0 / float2(0.28 + 0.05 * far, 0.60 + 0.20 * far);
        for (int i = 0; i < 10; i++) { float2 d = (q - _MenuFires[i].xy) * soft; float r = dot(d, d); sum += _MenuFireCols[i].rgb * (half)(exp(-r) + 0.20 * exp(-0.11 * r)); }      // the flame, and round it the wall it lights
        sum *= (half)(0.02 + 0.98 * pow(1.0 - abs(v.y), 5.0)) * (0.25 + 0.75 * smoothstep(0.04, 0.30, lum));
    }
    return sum;
}

// The light a look gathers on its way through the room: in the shafts, which stand on the very patches of sun painted on the floor, and
// in the lantern's beam. Both are worked out whole, from where the look goes in to where it comes out: no steps, no grain.
float MenuPatches(float u)              // the painted patches side by side: so much of them lies to the left of u
{
    float4 k = clamp(u - float4(1.90, 4.24, 6.30, 8.55), 0.0, float4(1.88, 1.27, 1.60, 1.40)); return k.x + k.y + k.z + k.w + clamp(u - 10.70, 0.0, 1.90);
}
float2 MenuSpan(float4 a, float4 b, float2 t)      // of the way from one end to the other, the stretch on the right side of four planes (a, b: how far inside each end lies)
{
    float4 k = saturate(a / (a - b + (abs(a - b) < 1e-5 ? 1e-5 : 0.0))), in_ = a < 0.0 ? k : 0.0, off = b < 0.0 ? k : 1.0; bool4 none = a < 0.0 && b < 0.0;
    return any(none) ? float2(1.0, 0.0) : float2(max(t.x, max(max(in_.x, in_.y), max(in_.z, in_.w))), min(t.y, min(min(off.x, off.y), min(off.z, off.w))));
}
half3 MenuInAir(float3 p)
{
    float3 o = _WorldSpaceCameraPos; o.x -= _MenuRoom.x; p.x -= _MenuRoom.x; float3 v = p - o, sum = 0.0; float len = max(length(v), 1e-3);
    half smoke = SAMPLE_TEXTURE2D_LOD(_OchreCloudTex, sampler_OchreCloudTex, (o.zy + v.zy * 0.55) * 0.17 + float2(o.x * 0.05 + _MenuRoom.z, 0.0), 0).r;
    {
        // both ends, let down to the floor along the sun
        float2 a = float2(o.x + 0.577 * (o.y - 2.15), o.z - 1.042 * (o.y - 2.15)), b = float2(p.x + 0.577 * (p.y - 2.15), p.z - 1.042 * (p.y - 2.15));
        float2 t = MenuSpan(float4(-9.30 - a.y, a.y + 11.95, -8.10 - o.z, 1.0), float4(-9.30 - b.y, b.y + 11.95, -8.10 - p.z, 1.0), float2(0.0, 1.0));
        if (t.y > t.x)
        {
            float2 u = lerp(a.xx + 0.2236 * (a.y + 9.42), b.xx + 0.2236 * (b.y + 9.42), t); float w = u.y - u.x; w = abs(w) < 0.05 ? 0.05 : w;
            float lit = saturate((MenuPatches(u.x + w) - MenuPatches(u.x)) / w) * (t.y - t.x) * len;      // metres of lit air; a look along the row goes through many shafts, and is not to end in milk
            sum += _MenuSun.rgb * ((1.0 - exp(-lit / 2.2)) * (0.80 + 0.45 * dot(v, float3(-0.371, 0.643, 0.670)) / len) * (0.45 + 1.1 * smoke));
        }
    }
    [branch] if (_MenuRoom.y > 0.0 && p.x < 4.34)
    {
        // from the lens (4.34, 3.333, -11.56) to the lit plaster (-0.66, 2.73 to 5.12, -14.27 to -10.43): s is how far along, r how wide it has grown
        float2 s = (4.34 - float2(o.x, p.x)) / 5.0, r = 0.035 + 0.965 * s, y = float2(o.y, p.y) - 3.333 - 0.592 * s, z = float2(o.z, p.z) + 11.56 + 0.79 * s;
        float2 t = MenuSpan(float4(1.195 * r.x - y.x, 1.195 * r.x + y.x, 1.92 * r.x - z.x, 1.92 * r.x + z.x), float4(1.195 * r.y - y.y, 1.195 * r.y + y.y, 1.92 * r.y - z.y, 1.92 * r.y + z.y), float2(0.0, 1.0));
        t = MenuSpan(float4(s.x, 1.0, 1.0, 1.0), float4(s.y, 1.0, 1.0, 1.0), t);
        if (t.y > t.x) { float2 q = max(lerp(r.xx, r.yy, t), 0.12); sum += float3(1.0, 0.80, 0.52) * (_MenuRoom.y * (1.0 + 1.5 * _MenuAir.z) * (t.y - t.x) * len / (q.x * q.y) * (0.40 + 1.2 * smoke)); }
    }
    return (half3)sum;
}
#endif
