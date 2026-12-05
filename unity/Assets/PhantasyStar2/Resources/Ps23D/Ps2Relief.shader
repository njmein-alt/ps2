// The 3D mode's raised metal on the Motavia overworld (Ps2World3DRelief: the lake's walls, the
// canals' pipes, the dams): the map's own picture on a rounded shape, plain lighting with a metal
// shine, shadows; black where the place is not explored yet (the fog of war, as Ps2/Glass).
Shader "Ps2/Relief"
{
    Properties
    {
        _Color ("Colour", Color) = (1,1,1,1)
        _MainTex ("Texture", 2D) = "white" {}
        _SpecColor ("Shine colour", Color) = (0.55, 0.6, 0.6, 1)
        _Shine ("Shine", Range(0, 1)) = 0.45
        _Fog ("Explored", 2D) = "white" {}
        _FogRect ("Fog place (x0, z0, 1/w, 1/h)", Vector) = (0, 0, 1, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        LOD 200
        CGPROGRAM
        #pragma surface surf BlinnPhong fullforwardshadows addshadow noambient
        #pragma target 3.0
        sampler2D _MainTex, _Fog;
        fixed4 _Color;
        float4 _FogRect;
        float _Shine;
        struct Input { float2 uv_MainTex; float3 worldPos; };
        void surf(Input IN, inout SurfaceOutput o)
        {
            fixed4 c = tex2D(_MainTex, IN.uv_MainTex) * _Color;
            float seen = tex2D(_Fog, (IN.worldPos.xz - _FogRect.xy) * _FogRect.zw).r;
            o.Albedo = c.rgb * seen;
            o.Emission = c.rgb * 0.42 * seen;      // the light from all round (Unity's own is left off)
            o.Specular = 0.25;
            o.Gloss = _Shine * seen;
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
