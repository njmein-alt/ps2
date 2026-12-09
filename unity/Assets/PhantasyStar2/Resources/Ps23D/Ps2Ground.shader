// The 3D mode's ground textures (original graphics): over the map's own flat blocks, where the
// mask says (one texel per original pixel: 0 nothing, 1-127 the texture's slot + 1, 128 and up a
// wall tile: _WallSlot[k - 128] in the wall array, one a block), the owner's tile from the texture
// array, with its normal map (the height map in its blue) and height shading. Lit as Ps2/Lit.
// Water (the slots _Wet marks): its ripples in two layers moving each way, the picture wobbling
// under them, a slow swell, the sky's colour on them, and the sun's glints off them. _Shore (half
// the mask's size, smooth) holds how far each water pixel is from land (1 = 16 px or more): the
// water darkens with its depth, the bank throws a dark rim on it, and foam washes in at the shore.
// A _Wet of 2 is the sea: its colour made richer, as blue as the original's.
Shader "Ps2/Ground"
{
    Properties
    {
        _MainTex ("Mask (R8, point)", 2D) = "black" {}
        _Shore ("Water: distance from land", 2D) = "white" {}
        _Ground ("Colour array", 2DArray) = "" {}
        _Bump ("Normal array (linear, OpenGL)", 2DArray) = "" {}
        _Walls ("Wall colour array", 2DArray) = "" {}
        _WallBump ("Wall normal array (linear, OpenGL)", 2DArray) = "" {}
        _Tiles ("Tiles across, down", Vector) = (1, 1, 0, 0)
        _WallTiles ("Wall tiles (blocks) across, down", Vector) = (1, 1, 0, 0)
        _BumpScale ("Normal strength", Float) = 1
        _Depth ("Height shading", Float) = 0.25
        _Cutoff ("Cut off", Range(0, 1)) = 0.5
        _SpecColor ("Glint colour", Color) = (0.9, 0.95, 1, 1)
        _WaterBump ("Water ripple strength", Float) = 2.5
        _Sky ("Sky on the water", Color) = (0.62, 0.80, 1, 1)
        _SkyAmount ("Sky on the water: how much", Float) = 1.3
    }
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" }
        LOD 200
        CGPROGRAM
        #pragma surface surf BlinnPhong fullforwardshadows addshadow noambient alphatest:_Cutoff
        #pragma target 3.5
        #pragma require 2darray
        #include "Ps2Snow.cginc"
        sampler2D _MainTex, _Shore;
        UNITY_DECLARE_TEX2DARRAY(_Ground);
        UNITY_DECLARE_TEX2DARRAY(_Bump);
        UNITY_DECLARE_TEX2DARRAY(_Walls);
        UNITY_DECLARE_TEX2DARRAY(_WallBump);
        float4 _Tiles, _WallTiles;
        float _WallSlot[128];
        float _Wet[64];
        float _WaterBump, _SkyAmount;
        fixed4 _Sky;
        float _Depth;
        float _BumpScale;
        struct Input { float2 uv_MainTex; float3 viewDir; float3 worldPos; };
        void surf(Input IN, inout SurfaceOutput o)
        {
            float k = floor(tex2D(_MainTex, IN.uv_MainTex).r * 255 + 0.5);
            float wall = k > 127.5 ? 1 : 0;
            float slot = clamp(k - 1, 0, 63);
            float kind = (1 - wall) * _Wet[(int)slot];
            float wet = saturate(kind), sea = saturate(kind - 1);
            float sd = tex2D(_Shore, IN.uv_MainTex).r * 16;      // px from land
            float2 uv = IN.uv_MainTex * _Tiles.xy;
            float t = _Time.y;
            // the water: two layers of its own ripples, moving apart; the picture wobbles under them
            float3 m1 = UNITY_SAMPLE_TEX2DARRAY(_Bump, float3(uv + t * float2(0.045, 0.03), slot)).rgb;
            float3 m2 = UNITY_SAMPLE_TEX2DARRAY(_Bump, float3(uv * 0.73 + t * float2(-0.03, 0.05), slot)).rgb;
            float3 mw = (m1 + m2) * 0.5;
            uv += (mw.rg * 2 - 1) * 0.04 * wet;
            float3 uvw = float3(uv, slot);
            float3 wuvw = float3(IN.uv_MainTex * _WallTiles.xy, _WallSlot[(int)clamp(k - 128, 0, 127)]);
            fixed4 c = lerp(UNITY_SAMPLE_TEX2DARRAY(_Ground, uvw), UNITY_SAMPLE_TEX2DARRAY(_Walls, wuvw), wall);
            float3 m = lerp(lerp(UNITY_SAMPLE_TEX2DARRAY(_Bump, uvw).rgb, UNITY_SAMPLE_TEX2DARRAY(_WallBump, wuvw).rgb, wall), mw, wet);
            float3 n;                       // (the blue holds the height: the normal's z from its x and y)
            n.xy = m.rg * 2 - 1;
            n.z = sqrt(saturate(1 - dot(n.xy, n.xy)));
            n.xy *= lerp(_BumpScale, _WaterBump, wet);
            // a slow swell over the ripples, flat at the shore
            n.xy += wet * saturate(sd / 6) * 0.22 * float2(cos(uv.x * 2.6 + uv.y * 1.1 + t * 0.9), cos(uv.y * 2.1 - uv.x * 0.7 - t * 0.7));
            c.rgb *= 1 + _Depth * (1 - wet) * (m.b * 2 - 1);   // low parts darker, high ones lighter (not water)
            // the sea as blue as the original's; the water darker the deeper, the bank's dark rim on it
            float lum = dot(c.rgb, float3(0.3, 0.59, 0.11));
            c.rgb = lerp(c.rgb, saturate(lerp(lum, c.rgb, 1.6) * float3(0.85, 0.95, 1.45)), sea);
            c.rgb *= lerp(1, lerp(1.18, 0.82, saturate(sd / 12)) * lerp(0.5, 1, saturate(sd / 1.6)), wet);
            // the sky on the water: more of it the flatter the ripple lies to the eye
            float3 nw = normalize(n);
            float fres = 1 - saturate(dot(normalize(IN.viewDir), nw));
            c.rgb = lerp(c.rgb, _Sky.rgb, saturate(wet * fres * fres * _SkyAmount * (1 - 0.45 * sea)));
            // foam washing in at the shore, broken up by the ripples
            float wash = sin(sd * 1.5 + t * 1.7) * 0.5 + 0.5 + (mw.b - 0.5) * 1.2;
            float foam = saturate(1 - sd / 6) * saturate(sd / 1.2) * smoothstep(0.6, 0.95, wash);
            c.rgb = lerp(c.rgb, float3(1, 1, 1), wet * foam * 0.7);
            c.rgb = lerp(Ps2SnowLay(c.rgb, IN.worldPos, 1, _Ps2SnowGround), c.rgb, saturate(wet * 4 + (1 - wall) * (abs(slot - 4) < 0.5 ? 1 : 0)));   // (not on the water, nor on the snow (slot 4, GSnow) already there)
            o.Specular = 0.35;
            o.Gloss = wet * saturate(sd / 3 - 0.3);   // (glints on open water only: not on a speck of its colour in a pipe)
            o.Albedo = c.rgb;
            o.Emission = c.rgb * 0.42;      // the light from all round (Unity's own is left off)
            o.Normal = normalize(n);
            o.Alpha = k > 0.5 ? 1 : 0;
        }
        ENDCG
    }
    FallBack Off
}
