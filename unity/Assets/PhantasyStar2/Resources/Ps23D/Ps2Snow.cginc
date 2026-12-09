// Snow lying on what faces up (owner 2026-12-09: "snowfall accumulates on objects, buildings, trees"
// and on the ground where there is no snow), 3D mode only. The amounts are globals the map sets
// (Ps2World3DFx: on the snowy maps, 0 elsewhere and in the fights): _Ps2Snow for things standing up,
// _Ps2SnowGround for the ground. A material's _SnowOK 0 keeps it clear (the people).
#ifndef PS2_SNOW_INCLUDED
#define PS2_SNOW_INCLUDED
float _Ps2Snow, _Ps2SnowGround;

float Ps2SnowHash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
float Ps2SnowNoise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3 - 2 * f);
    return lerp(lerp(Ps2SnowHash(i), Ps2SnowHash(i + float2(1, 0)), f.x),
                lerp(Ps2SnowHash(i + float2(0, 1)), Ps2SnowHash(i + float2(1, 1)), f.x), f.y);
}

// how much lies on things here: the ground's amount at ground level (the rails, the paving), the
// standing things' higher up
float Ps2SnowAmount(float3 wpos) { return lerp(_Ps2SnowGround, _Ps2Snow, saturate(wpos.y / 0.25)); }

// `up`: how much the surface faces up (its world normal's y); `amount` 0..1
float3 Ps2SnowLay(float3 c, float3 wpos, float up, float amount)
{
    if (amount <= 0.001) return c;
    float n = Ps2SnowNoise(wpos.xz * 2.3) * 0.6 + Ps2SnowNoise(wpos.xz * 9.0) * 0.4;
    float t = saturate((up - 0.35) / 0.55) * (0.45 + 0.55 * n);
    float cover = smoothstep(1 - amount, 1.12 - amount, t);
    float3 snow = float3(0.90, 0.93, 0.98) * (0.94 + 0.06 * n);
    return lerp(c, snow, cover);
}
#endif
