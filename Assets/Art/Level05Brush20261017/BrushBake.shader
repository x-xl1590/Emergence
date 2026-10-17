Shader "Hidden/Perception/Level05BrushBake"
{
    Properties { _MainTex ("Original wall mask", 2D) = "white" {} _BrushTex ("Brush art", 2D) = "white" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex, _BrushTex;
            fixed4 frag(v2f_img i) : SV_Target
            {
                fixed4 old = tex2D(_MainTex, i.uv);
                fixed3 brush = tex2D(_BrushTex, i.uv * 3.0).rgb;
                fixed edge = smoothstep(0.48, 0.72, max(old.r, max(old.g, old.b)));
                fixed3 color = lerp(brush * 0.42 + fixed3(0.08,0.045,0.14), fixed3(0.60,0.88,0.84), edge);
                return fixed4(color, old.a);
            }
            ENDCG
        }
    }
}
