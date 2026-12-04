// The 3D mode's models with their own normal maps (the Tripo models' _n, linear, OpenGL): one
// texture, plain lighting, shadows, as Ps2/Lit.
Shader "Ps2/LitBump"
{
    Properties
    {
        _Color ("Colour", Color) = (1,1,1,1)
        _MainTex ("Texture", 2D) = "white" {}
        _BumpMap ("Normal map (linear)", 2D) = "bump" {}
        _BumpScale ("Normal strength", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        LOD 200
        CGPROGRAM
        #pragma surface surf Lambert fullforwardshadows addshadow noambient
        #pragma target 3.0
        sampler2D _MainTex, _BumpMap;
        fixed4 _Color;
        float _BumpScale;
        struct Input { float2 uv_MainTex; };
        void surf(Input IN, inout SurfaceOutput o)
        {
            fixed4 c = tex2D(_MainTex, IN.uv_MainTex) * _Color;
            float3 n;
            n.xy = (tex2D(_BumpMap, IN.uv_MainTex).rg * 2 - 1) * _BumpScale;
            n.z = sqrt(saturate(1 - dot(n.xy, n.xy)));
            o.Albedo = c.rgb;
            o.Emission = c.rgb * 0.42;      // the light from all round (Unity's own is left off)
            o.Normal = normalize(n);
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
