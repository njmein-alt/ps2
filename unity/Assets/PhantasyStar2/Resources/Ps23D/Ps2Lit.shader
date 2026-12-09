// The 3D mode's models and ground: one texture, plain lighting, shadows.
Shader "Ps2/Lit"
{
    Properties
    {
        _Color ("Colour", Color) = (1,1,1,1)
        _Hole ("See-through round the party (Ps2Hole.cginc)", Float) = 0
        _MainTex ("Texture", 2D) = "white" {}
        _ColAdd ("Added to the colour (after Colour: a colour match)", Color) = (0,0,0,0)
        _Flash ("Added light", Color) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        LOD 200
        CGPROGRAM
        #pragma surface surf Lambert fullforwardshadows addshadow noambient
        #include "Ps2Hole.cginc"
        sampler2D _MainTex;
        fixed4 _Color;
        float4 _ColAdd;
        fixed4 _Flash;      // added light (a fighter struck in the 3D fight)
        struct Input { float2 uv_MainTex; float4 screenPos; float3 worldPos; };
        void surf(Input IN, inout SurfaceOutput o)
        {
            Ps2HoleClip(IN.worldPos, IN.screenPos);
            fixed4 c = tex2D(_MainTex, IN.uv_MainTex) * _Color;
            c.rgb = saturate(c.rgb + _ColAdd.rgb);
            o.Albedo = c.rgb;
            o.Emission = c.rgb * 0.42 + _Flash.rgb;      // the light from all round (Unity's own is left off)
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
