// The 3D mode's see-through hole round the party (not in the original): what is drawn with _Hole 1
// (a dungeon's overhead ceiling of pipes) is left out, dithered at the edge, where it lies within
// an angle of the line from the camera to the party: _Ps2HoleCam (the camera), _Ps2HoleDir.xyz (the
// way to the party, one long), _Ps2HoleDir.w (the angle, radians; 0: no hole).
#ifndef PS2_HOLE_INCLUDED
#define PS2_HOLE_INCLUDED
float4 _Ps2HoleCam, _Ps2HoleDir;
float _Hole;
void Ps2HoleClip(float3 worldPos, float4 screenPos)
{
#ifndef UNITY_PASS_SHADOWCASTER
    if (_Hole > 0.5 && _Ps2HoleDir.w > 0)
    {
        float c = dot(normalize(worldPos - _Ps2HoleCam.xyz), _Ps2HoleDir.xyz);
        float angle = sqrt(max(0, 2 * (1 - c)));                 // (small angles)
        float r = _Ps2HoleDir.w;
        float t = saturate((angle - r * 0.55) / (r * 0.45));
        float2 pix = floor(screenPos.xy / max(screenPos.w, 1e-5) * _ScreenParams.xy);
        float dither = frac(52.9829189 * frac(dot(pix, float2(0.06711056, 0.00583715))));
        clip(t - dither + 0.001);
    }
#endif
}
#endif
