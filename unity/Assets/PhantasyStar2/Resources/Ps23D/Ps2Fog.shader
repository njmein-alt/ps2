// The 3D mode's fog of war on the overworld (not in the original): black over the ground where
// the party has not been near yet, drawn after the see-through things (gen2's top layer). The
// texture's red is how explored each block is (the glass tubes black themselves).
Shader "Ps2/Fog"
{
    Properties { _MainTex ("Explored", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue" = "Transparent+100" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha Offset -2, -2
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_ST;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.texcoord, _MainTex);
                return o;
            }
            fixed4 frag(v2f i) : SV_Target { return fixed4(0, 0, 0, 1 - tex2D(_MainTex, i.uv).r); }
            ENDCG
        }
    }
}
