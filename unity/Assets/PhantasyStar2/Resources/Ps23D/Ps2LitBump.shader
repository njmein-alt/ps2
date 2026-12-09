// The 3D mode's models with their own normal maps (the Tripo models' _n, linear, OpenGL): one
// texture, plain lighting, shadows, as Ps2/Lit.
Shader "Ps2/LitBump"
{
    Properties
    {
        _SnowOK ("Snow may lie on it (Ps2Snow.cginc)", Float) = 1
        _Color ("Colour", Color) = (1,1,1,1)
        _Hole ("See-through round the party (Ps2Hole.cginc)", Float) = 0
        _MainTex ("Texture", 2D) = "white" {}
        _ColAdd ("Added to the colour (after Colour: a colour match)", Color) = (0,0,0,0)
        _BumpMap ("Normal map (linear)", 2D) = "bump" {}
        _BumpScale ("Normal strength", Float) = 1
        _HueCS ("Hue turn (cos, sin), colour strength, brightness", Vector) = (1,0,1,1)
        _Flash ("Added light", Color) = (0,0,0,0)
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
        sampler2D _MainTex, _BumpMap;
        fixed4 _Color;
        float4 _ColAdd;
        float _BumpScale;
        float4 _HueCS;
        fixed4 _Flash;
        float _SnowOK;      // added light (a fighter struck in the 3D fight)
        struct Input { float2 uv_MainTex; float4 screenPos; float3 worldPos; float3 worldNormal; INTERNAL_DATA };
        void surf(Input IN, inout SurfaceOutput o)
        {
            Ps2HoleClip(IN.worldPos, IN.screenPos);
            fixed4 c = tex2D(_MainTex, IN.uv_MainTex) * _Color;
            c.rgb = saturate(c.rgb + _ColAdd.rgb);
            // the hue turned round the grey axis, the colour made weaker (the machinery in each dungeon's colour)
            float3 k = float3(0.57735, 0.57735, 0.57735);
            float3 q = c.rgb * _HueCS.x + cross(k, c.rgb) * _HueCS.y + k * dot(k, c.rgb) * (1 - _HueCS.x);
            c.rgb = saturate(lerp(dot(q, float3(0.3, 0.59, 0.11)).xxx, q, _HueCS.z) * _HueCS.w);
            float3 n;
            n.xy = (tex2D(_BumpMap, IN.uv_MainTex).rg * 2 - 1) * _BumpScale;
            n.z = sqrt(saturate(1 - dot(n.xy, n.xy)));
            c.rgb = Ps2SnowLay(c.rgb, IN.worldPos, normalize(WorldNormalVector(IN, float3(0, 0, 1))).y, Ps2SnowAmount(IN.worldPos) * _SnowOK);
            o.Albedo = c.rgb;
            o.Emission = c.rgb * 0.42 + _Flash.rgb;      // the light from all round (Unity's own is left off)
            o.Normal = normalize(n);
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
