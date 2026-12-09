// The 3D mode's raised dungeon walls (Ps2World3DWalls.cs): the owner's wall tile from the wall
// array (slot in the mesh's second UV's x), with its normal map (the height map in its blue) and
// height shading. Lit as Ps2/Lit.
Shader "Ps2/Wall"
{
    Properties
    {
        _Walls ("Wall colour array", 2DArray) = "" {}
        _WallBump ("Wall normal array (linear, OpenGL)", 2DArray) = "" {}
        _BumpScale ("Normal strength", Float) = 1
        _Depth ("Height shading", Float) = 0.25
        _Shade ("Sides darker", Float) = 0.8
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        LOD 200
        CGPROGRAM
        #pragma surface surf Lambert fullforwardshadows addshadow noambient vertex:vert
        #pragma target 3.5
        #pragma require 2darray
        #include "Ps2Snow.cginc"
        UNITY_DECLARE_TEX2DARRAY(_Walls);
        UNITY_DECLARE_TEX2DARRAY(_WallBump);
        float _Depth;
        float _BumpScale, _Shade;
        struct Input { float2 tuv; float slot; float side; float3 wpos; };
        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.tuv = v.texcoord.xy;
            o.slot = v.texcoord1.x;
            o.side = 1 - abs(v.normal.y);
            o.wpos = mul(unity_ObjectToWorld, v.vertex).xyz;
        }
        void surf(Input IN, inout SurfaceOutput o)
        {
            float3 uvw = float3(IN.tuv, floor(IN.slot + 0.5));
            fixed3 c = UNITY_SAMPLE_TEX2DARRAY(_Walls, uvw).rgb * lerp(1, _Shade, saturate(IN.side));
            float3 m = UNITY_SAMPLE_TEX2DARRAY(_WallBump, uvw).rgb;
            float3 n;                       // (the blue holds the height: the normal's z from its x and y)
            n.xy = m.rg * 2 - 1;
            n.z = sqrt(saturate(1 - dot(n.xy, n.xy)));
            n.xy *= _BumpScale;
            c *= 1 + _Depth * (m.b * 2 - 1);   // low parts darker, high ones lighter
            c = Ps2SnowLay(c, IN.wpos, 1 - saturate(IN.side), Ps2SnowAmount(IN.wpos));
            o.Albedo = c;
            o.Emission = c * 0.42;          // the light from all round (Unity's own is left off)
            o.Normal = normalize(n);
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack Off
}
