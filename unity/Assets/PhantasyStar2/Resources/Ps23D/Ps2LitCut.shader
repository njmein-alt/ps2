// The 3D mode's town ground: Ps2/Lit, with its see-through parts (the grass: the meadow shows) left out.
Shader "Ps2/LitCut"
{
    Properties
    {
        _Color ("Colour", Color) = (1,1,1,1)
        _Hole ("See-through round the party (Ps2Hole.cginc)", Float) = 0
        _MainTex ("Texture", 2D) = "white" {}
        _Cutoff ("Cut off", Range(0, 1)) = 0.5
    }
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" }
        LOD 200
        CGPROGRAM
        #pragma surface surf Lambert fullforwardshadows addshadow noambient alphatest:_Cutoff
        #include "Ps2Hole.cginc"
        #include "Ps2Snow.cginc"
        sampler2D _MainTex;
        fixed4 _Color;
        struct Input { float2 uv_MainTex; float4 screenPos; float3 worldPos; float3 worldNormal; };
        void surf(Input IN, inout SurfaceOutput o)
        {
            Ps2HoleClip(IN.worldPos, IN.screenPos);
            fixed4 c = tex2D(_MainTex, IN.uv_MainTex) * _Color;
            c.rgb = Ps2SnowLay(c.rgb, IN.worldPos, normalize(IN.worldNormal).y, Ps2SnowAmount(IN.worldPos));
            o.Albedo = c.rgb;
            o.Emission = c.rgb * 0.42;      // the light from all round (Unity's own is left off)
            o.Alpha = c.a;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
