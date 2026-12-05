// The 3D mode's particles (Ps2World3DFx.cs): a soft dot in the particle's own colour, added to the
// picture as light (glints, dust) or laid over it (snowflakes, which must show on white).
Shader "Ps2/Particle"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Dst ("Blend onto (1: added, 10: laid over)", Float) = 1
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Cull Off ZWrite Off Blend SrcAlpha [_Dst]
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            struct a2v { float4 vertex : POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };   // (the particles' own streams)
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; fixed4 col : COLOR; };
            v2f vert(a2v v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.col = v.color;
                return o;
            }
            fixed4 frag(v2f i) : SV_Target { return tex2D(_MainTex, i.uv) * i.col; }
            ENDCG
        }
    }
}
