// Ps2Arena.shader - the fight's floor and back wall (Ps2Battle3D): the backdrop picture thrown onto
// them from where the fight's camera first stands (_BaseVP), so from there they show the picture
// exactly, and the figures' shadows fall on them.
Shader "Ps2/Arena"
{
    Properties
    {
        _MainTex ("Backdrop", 2D) = "white" {}
        _Tint ("Tint", Color) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        Pass
        {
            Tags { "LightMode" = "ForwardBase" }
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase
            #include "UnityCG.cginc"
            #include "AutoLight.cginc"

            sampler2D _MainTex;
            fixed4 _Tint;
            float4x4 _BaseVP;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 proj : TEXCOORD0;
                SHADOW_COORDS(1)
            };

            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.proj = mul(_BaseVP, mul(unity_ObjectToWorld, v.vertex));
                TRANSFER_SHADOW(o);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 uv = i.proj.xy / i.proj.w * 0.5 + 0.5;
                // (past the picture's edges: the picture mirrored, as the screen's margins show it)
                uv = abs(uv); uv = fmod(uv, 2); uv = uv > 1 ? 2 - uv : uv;
                fixed4 c = tex2D(_MainTex, uv) * _Tint;
                c.rgb *= SHADOW_ATTENUATION(i);
                c.a = 1;
                return c;
            }
            ENDCG
        }
    }
    Fallback "VertexLit"
}
