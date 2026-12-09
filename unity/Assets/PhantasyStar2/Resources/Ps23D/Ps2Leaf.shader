// The 3D mode's bushes (not in the original): the leaf picture laid on from three sides by where
// the surface is (no seams to hide), darkened by the vertex colour (deep in the bush, low down),
// lit softly round the edge, with shadows.
Shader "Ps2/Leaf"
{
    Properties
    {
        _MainTex ("Leaves", 2D) = "white" {}
        _Scale ("Pictures a unit", Float) = 1.4
        _Color ("Tint", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        LOD 200
        CGPROGRAM
        #pragma surface surf Wrap fullforwardshadows addshadow noambient vertex:vert
        #include "Ps2Snow.cginc"
        sampler2D _MainTex;
        float _Scale;
        fixed4 _Color;
        struct Input { float3 wpos; float3 wnorm; float4 color : COLOR; };

        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.wpos = mul(unity_ObjectToWorld, v.vertex).xyz;
            o.wnorm = UnityObjectToWorldNormal(v.normal);
        }

        half4 LightingWrap(SurfaceOutput s, half3 dir, half atten)
        {
            half d = saturate(dot(s.Normal, dir) * 0.6 + 0.4);    // light reaching round the leaves a little
            return half4(s.Albedo * _LightColor0.rgb * d * atten, 1);
        }

        void surf(Input IN, inout SurfaceOutput o)
        {
            float3 w = pow(abs(normalize(IN.wnorm)), 4);
            w /= w.x + w.y + w.z;
            float3 p = IN.wpos * _Scale;
            fixed3 c = tex2D(_MainTex, p.zy).rgb * w.x + tex2D(_MainTex, p.xz).rgb * w.y + tex2D(_MainTex, p.xy).rgb * w.z;
            c *= IN.color.rgb * 1.45 * _Color.rgb;
            c = Ps2SnowLay(c, IN.wpos, normalize(IN.wnorm).y, _Ps2Snow);
            o.Albedo = c;
            o.Emission = c * 0.42;
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
