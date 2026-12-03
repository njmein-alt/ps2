// The 3D mode's see-through tubes on the Motavia overworld (not in the original): glass, clearer
// where it is seen straight on, lit by the sun with a shine, and black where the map is not
// explored yet (the fog of war: _Fog holds what is explored, laid over the map by _FogRect).
Shader "Ps2/Glass"
{
    Properties
    {
        _Color ("Colour", Color) = (0.47, 0.77, 0.78, 1)
        _Clear ("Straight on", Float) = 0.12
        _Edge ("At the edge", Float) = 0.7
        _Solid ("Not see-through (the bands)", Float) = 0
        _Fog ("Explored", 2D) = "white" {}
        _FogRect ("Fog place (x0, z0, 1/w, 1/h)", Vector) = (0, 0, 1, 1)
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Tags { "LightMode" = "ForwardBase" }
            Cull Back ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            fixed4 _Color, _LightColor0;
            float _Clear, _Edge, _Solid;
            sampler2D _Fog;
            float4 _FogRect;
            struct v2f { float4 pos : SV_POSITION; float3 n : TEXCOORD0; float3 w : TEXCOORD1; };
            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.n = UnityObjectToWorldNormal(v.normal);
                o.w = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                float3 n = normalize(i.n), v = normalize(_WorldSpaceCameraPos - i.w), l = normalize(_WorldSpaceLightPos0.xyz);
                float f = 1 - saturate(dot(n, v));
                float a = lerp(_Clear, _Edge, f * f);
                float3 c = _Color.rgb * (0.55 + 0.45 * saturate(dot(n, l))) * _LightColor0.rgb;
                float s = pow(saturate(dot(n, normalize(l + v))), 60);
                c += s * 0.8;
                a = lerp(saturate(max(a, s * 0.9)), 1, _Solid);
                float seen = tex2D(_Fog, (i.w.xz - _FogRect.xy) * _FogRect.zw).r;
                return fixed4(c * seen, lerp(1, a, seen));
            }
            ENDCG
        }
    }
}
