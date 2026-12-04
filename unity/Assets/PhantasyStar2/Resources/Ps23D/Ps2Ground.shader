// The 3D mode's ground textures (original graphics): over the map's own flat blocks, where the
// mask says (one texel per original pixel: 0 nothing, else the texture's slot + 1), the owner's
// seamless tile from the texture array, with its normal map. Lit as Ps2/Lit.
Shader "Ps2/Ground"
{
    Properties
    {
        _MainTex ("Mask (R8, point)", 2D) = "black" {}
        _Ground ("Colour array", 2DArray) = "" {}
        _Bump ("Normal array (linear, OpenGL)", 2DArray) = "" {}
        _Tiles ("Tiles across, down", Vector) = (1, 1, 0, 0)
        _BumpScale ("Normal strength", Float) = 1
        _Cutoff ("Cut off", Range(0, 1)) = 0.5
    }
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" }
        LOD 200
        CGPROGRAM
        #pragma surface surf Lambert fullforwardshadows addshadow noambient alphatest:_Cutoff
        #pragma target 3.5
        #pragma require 2darray
        sampler2D _MainTex;
        UNITY_DECLARE_TEX2DARRAY(_Ground);
        UNITY_DECLARE_TEX2DARRAY(_Bump);
        float4 _Tiles;
        float _BumpScale;
        struct Input { float2 uv_MainTex; };
        void surf(Input IN, inout SurfaceOutput o)
        {
            float k = floor(tex2D(_MainTex, IN.uv_MainTex).r * 255 + 0.5);
            float3 uvw = float3(IN.uv_MainTex * _Tiles.xy, max(k - 1, 0));
            fixed4 c = UNITY_SAMPLE_TEX2DARRAY(_Ground, uvw);
            float3 n = UNITY_SAMPLE_TEX2DARRAY(_Bump, uvw).rgb * 2 - 1;
            n.xy *= _BumpScale;
            o.Albedo = c.rgb;
            o.Emission = c.rgb * 0.42;      // the light from all round (Unity's own is left off)
            o.Normal = normalize(n);
            o.Alpha = k > 0.5 ? 1 : 0;
        }
        ENDCG
    }
    FallBack Off
}
