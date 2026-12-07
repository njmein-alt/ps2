// The 3D mode's models and ground: one texture, plain lighting, shadows.
Shader "Ps2/Lit"
{
    Properties
    {
        _Color ("Colour", Color) = (1,1,1,1)
        _MainTex ("Texture", 2D) = "white" {}
        _Flash ("Added light", Color) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        LOD 200
        CGPROGRAM
        #pragma surface surf Lambert fullforwardshadows addshadow noambient
        sampler2D _MainTex;
        fixed4 _Color;
        fixed4 _Flash;      // added light (a fighter struck in the 3D fight)
        struct Input { float2 uv_MainTex; };
        void surf(Input IN, inout SurfaceOutput o)
        {
            fixed4 c = tex2D(_MainTex, IN.uv_MainTex) * _Color;
            o.Albedo = c.rgb;
            o.Emission = c.rgb * 0.42 + _Flash.rgb;      // the light from all round (Unity's own is left off)
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
