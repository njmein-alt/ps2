// The 3D mode's gen2 picture laid flat, its water moving (owner 2026-12-13): as Ps2/Lit, and where
// _Water says (ps2cs/tools/gen_gen2_water.py: white = water) the painted water flows (the picture
// drifting a little way and back, two phases crossfaded so it never jumps, taking only water from
// where it drifts from), wobbles under ripples running several ways, broken wave crests roll
// across it, the sky and the sun's glints catch the ripples, and foam washes in at the shore
// (how near the shore: the mask's own blurred mip levels).
Shader "Ps2/Gen2Water"
{
    Properties
    {
        _Color ("Colour", Color) = (1,1,1,1)
        _Hole ("See-through round the party (Ps2Hole.cginc)", Float) = 0
        _MainTex ("Picture", 2D) = "white" {}
        _Water ("Water (white), mipmapped", 2D) = "black" {}
        _Size ("The picture's size, engine px", Vector) = (1024, 1024, 0, 0)
        _Flow ("How fast it moves", Float) = 1
        _Waves ("Rolling waves", Float) = 1
        _Sky ("Sky on the water", Color) = (0.62, 0.80, 1, 1)
        _SnowOK ("Snow may lie on it (Ps2Snow.cginc)", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        LOD 200
        CGPROGRAM
        #pragma surface surf Lambert fullforwardshadows addshadow noambient
        #pragma target 3.0
        #include "Ps2Hole.cginc"
        #include "Ps2Snow.cginc"
        sampler2D _MainTex, _Water;
        fixed4 _Color, _Sky;
        float4 _Size;
        float _Flow, _Waves, _SnowOK;
        struct Input { float2 uv_MainTex; float4 screenPos; float3 worldPos; float3 worldNormal; };

        // one ripple running along d (blocks), k waves a block: its height's slope added to g
        void Ripple(float2 p, float2 d, float k, float speed, float t, float amp, inout float2 g)
        {
            g += d * (amp * cos(dot(p, d) * k * 6.2832 - t * speed));
        }

        // the picture where the water drifted from: the water there, else the picture here
        fixed3 Drifted(float2 uv, float2 off, fixed3 here)
        {
            float2 at = uv + off;
            return lerp(here, tex2D(_MainTex, at).rgb, saturate(tex2D(_Water, at).r * 1.6 - 0.4));
        }

        void surf(Input IN, inout SurfaceOutput o)
        {
            Ps2HoleClip(IN.worldPos, IN.screenPos);
            float2 uv = IN.uv_MainTex;
            fixed3 c = tex2D(_MainTex, uv).rgb;
            float wet = tex2D(_Water, uv).r;
            if (wet > 0.01)
            {
                float t = _Time.y * _Flow;
                float2 px = 1 / _Size.xy;                  // a pixel, in uv
                float2 p = uv * _Size.xy / 32;             // blocks
                // the ripples: their slope, several ways and sizes
                float2 g = 0;
                Ripple(p, float2(0.8, 0.6), 2.1, 2.6, t, 0.16, g);
                Ripple(p, float2(-0.5, 0.87), 3.3, 3.4, t, 0.11, g);
                Ripple(p, float2(0.97, -0.26), 4.7, 4.1, t, 0.08, g);
                Ripple(p, float2(-0.2, -0.98), 6.9, 5.3, t, 0.05, g);
                // the slow swell and the rolling waves, broken into lengths
                // how far out from the shore (the mask blurred more and more: 0 at the shore, 1 well out):
                // the crests' lines follow the shore and roll in to it (owner 2026-12-13: not away from it)
                float seaward = (tex2Dbias(_Water, float4(uv, 0, 3)).r + tex2Dbias(_Water, float4(uv, 0, 5)).r
                             + tex2Dbias(_Water, float4(uv, 0, 7)).r) / 3;
                float along = seaward * 9 * 6.2832 + t * 2.1 + dot(p, float2(0.4, -0.3));
                float breakup = saturate(0.5 + 0.5 * sin(dot(p, float2(0.9, -0.6)) * 3.1 + t * 0.5) + g.x * 1.5);
                float roll = sin(along + g.y * 3) * breakup;
                float deep = saturate(1 - tex2Dbias(_Water, float4(uv, 0, 4)).r);   // 0 open water .. 1 by the shore
                float crest = (1 - deep * 0.6) * _Waves;
                float2 inward = -normalize(float2(ddx(seaward), ddy(seaward)) + 1e-6);      // (on screen: toward the shore)
                g += inward * crest * breakup * 0.12 * cos(along);
                // the picture flowing: two phases drifting along the current, crossfaded
                float2 cur = normalize(float2(0.8, 0.45) + 0.3 * float2(sin(p.y * 0.4), cos(p.x * 0.35)));
                float ph0 = frac(t * 0.12), ph1 = frac(t * 0.12 + 0.5);
                float2 wob = g * 3 * px;
                fixed3 s0 = Drifted(uv, wob - cur * (ph0 - 0.5) * 14 * px, c);
                fixed3 s1 = Drifted(uv, wob - cur * (ph1 - 0.5) * 14 * px, c);
                fixed3 w = lerp(s0, s1, abs(ph0 * 2 - 1));
                // light on the ripples: shading, the sky, the sun's glints
                float3 n = normalize(float3(-g.x, 1, g.y));
                float3 v = normalize(_WorldSpaceCameraPos - IN.worldPos);
                float3 l = normalize(_WorldSpaceLightPos0.xyz);
                w *= 0.9 + 0.35 * dot(n.xz, float2(-l.x, -l.z)) + crest * 0.1 * roll;
                float fres = 1 - saturate(dot(v, n));
                w = lerp(w, _Sky.rgb, saturate(fres * fres * 0.7));   // (a little: the painted water keeps its own blue)
                w = lerp(w, float3(0.92, 0.97, 1), crest * 0.2 * smoothstep(0.85, 1, roll));
                float spec = pow(saturate(dot(n, normalize(l + v))), 90) * (1 - deep * 0.7);
                // foam washing in at the shore
                float wash = sin(deep * 9 - t * 2.4 + g.x * 4) * 0.5 + 0.5;
                float foam = deep * saturate(wet * 2 - 0.2) * smoothstep(0.65, 0.95, wash) * 0.6;
                w = lerp(w, float3(1, 1, 1), foam);
                c = lerp(c, saturate(w + spec * 0.9), saturate(wet * 1.4 - 0.2));
            }
            c *= _Color.rgb;
            c = lerp(Ps2SnowLay(c, IN.worldPos, normalize(IN.worldNormal).y, Ps2SnowAmount(IN.worldPos) * _SnowOK), c, saturate(wet * 3));
            o.Albedo = c;
            o.Emission = c * 0.42;      // the light from all round (Unity's own is left off)
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
