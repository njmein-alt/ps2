// The 3D mode's picture after it is drawn (Ps2Post.cs): a soft bloom off the bright parts (a dual
// Kawase blur at a quarter of the size), the highlights rolled off gently (the colours under them
// stay as painted), a little more colour, and a light vignette.
Shader "Hidden/Ps2/Post"
{
    Properties { _MainTex ("", 2D) = "black" {} _Bloom ("", 2D) = "black" {} }
    CGINCLUDE
    #include "UnityCG.cginc"
    sampler2D _MainTex, _Bloom;
    float4 _MainTex_TexelSize;
    float _Threshold, _Intensity, _Saturation, _Vignette;
    half3 Box(float2 uv, float d)
    {
        float4 o = _MainTex_TexelSize.xyxy * float4(-d, -d, d, d);
        return (tex2D(_MainTex, uv + o.xy).rgb + tex2D(_MainTex, uv + o.zy).rgb + tex2D(_MainTex, uv + o.xw).rgb + tex2D(_MainTex, uv + o.zw).rgb) * 0.25;
    }
    half4 Prefilter(v2f_img i) : SV_Target
    {
        half3 c = min(max(Box(i.uv, 1), 0), 1.25);              // (a broken or far too bright pixel must not flood the bloom)
        half b = max(c.r, max(c.g, c.b));
        half soft = clamp(b - _Threshold + 0.25, 0, 0.5);
        soft = soft * soft * 2;                                 // a soft knee round the threshold
        return half4(c * max(soft, b - _Threshold) / max(b, 1e-4), 1);
    }
    half4 Down(v2f_img i) : SV_Target
    {
        half3 s = tex2D(_MainTex, i.uv).rgb * 4 + Box(i.uv, 1) * 4;
        return half4(s / 8, 1);
    }
    half4 Up(v2f_img i) : SV_Target
    {
        float2 t = _MainTex_TexelSize.xy;
        half3 s = tex2D(_MainTex, i.uv + float2(-t.x * 2, 0)).rgb + tex2D(_MainTex, i.uv + float2(t.x * 2, 0)).rgb
                + tex2D(_MainTex, i.uv + float2(0, -t.y * 2)).rgb + tex2D(_MainTex, i.uv + float2(0, t.y * 2)).rgb
                + (tex2D(_MainTex, i.uv + t * float2(-1, 1)).rgb + tex2D(_MainTex, i.uv + t * float2(1, 1)).rgb
                 + tex2D(_MainTex, i.uv + t * float2(-1, -1)).rgb + tex2D(_MainTex, i.uv + t * float2(1, -1)).rgb) * 2;
        return half4(s / 12, 1);
    }
    half4 Combine(v2f_img i) : SV_Target
    {
        half3 c = tex2D(_MainTex, i.uv).rgb + tex2D(_Bloom, i.uv).rgb * _Intensity;
        half3 over = max(c - 0.8, 0);                            // above 0.8: rolled off towards 1
        c = min(c, 0.8) + 0.2 * over / (over + 0.2);
        half l = dot(c, half3(0.299, 0.587, 0.114));
        c = lerp(l.xxx, c, _Saturation);
        float2 d = i.uv - 0.5;
        c *= 1 - _Vignette * saturate(dot(d, d) * 2.2 - 0.12);
        return half4(saturate(c), 1);
    }
    ENDCG
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass { CGPROGRAM
               #pragma vertex vert_img
               #pragma fragment Prefilter
               ENDCG }
        Pass { CGPROGRAM
               #pragma vertex vert_img
               #pragma fragment Down
               ENDCG }
        Pass { CGPROGRAM
               #pragma vertex vert_img
               #pragma fragment Up
               ENDCG }
        Pass { CGPROGRAM
               #pragma vertex vert_img
               #pragma fragment Combine
               ENDCG }
    }
}
