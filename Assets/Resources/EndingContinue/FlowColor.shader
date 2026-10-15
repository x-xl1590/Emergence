Shader "Perception/UI/ContinueFlow"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Mode ("Text mode", Float) = 0
        _FlowTime ("Unscaled time", Float) = 0
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Alpha Clip", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Stencil { Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask] }
        Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 vertex : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; float4 world : TEXCOORD1; };
            sampler2D _MainTex;
            float4 _Color, _ClipRect;
            float _Mode, _FlowTime;
            v2f vert(appdata v)
            {
                v2f o; o.world=v.vertex; o.vertex=UnityObjectToClipPos(v.vertex);
                o.uv=v.uv; o.color=v.color*_Color; return o;
            }
            float3 rainbow(float hue)
            { return saturate(abs(frac(hue+float3(0, .666667, .333333))*6-3)-1); }
            float4 frag(v2f i) : SV_Target
            {
                float4 original=tex2D(_MainTex,i.uv);
                float time=_FlowTime;
                float hue=i.uv.x*1.6 + i.uv.y*.4 - time*.22;
                float sparkle=pow(saturate(sin(i.uv.x*35+i.uv.y*19-time*5)),16);
                float3 color;
                float alpha=original.a;
                if (_Mode < .5)
                {
                    // 对附件白底的透明轮廓取内侧边缘，保持原笔刷外形。
                    float inner=min(min(tex2D(_MainTex,i.uv+float2(.006,0)).a,tex2D(_MainTex,i.uv-float2(.006,0)).a),
                                    min(tex2D(_MainTex,i.uv+float2(0,.010)).a,tex2D(_MainTex,i.uv-float2(0,.010)).a));
                    float edge=saturate(original.a-inner);
                    float angle=atan2(i.uv.y-.5,i.uv.x-.5)/6.2831853;
                    float travel=pow(saturate(cos((angle-time*.3)*6.2831853)),20);
                    alpha=original.a*.09+edge*.9;
                    color=lerp(rainbow(angle+time*.18)*.8+ .2, float3(1,1,1), travel*.85);
                }
                else
                {
                    // 在原彩字上转动色相，并保留原图明暗细节。
                    float luminance=max(original.r,max(original.g,original.b));
                    color=lerp(rainbow(hue)*.85+.15,float3(1,1,1),sparkle*.65)*max(.6,luminance);
                    alpha*=.82+.18*sin(time*3+i.uv.x*8);
                }
                float4 result=float4(color,alpha)*i.color;
                #ifdef UNITY_UI_CLIP_RECT
                result.a*=UnityGet2DClipping(i.world.xy,_ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(result.a-.001);
                #endif
                return result;
            }
            ENDCG
        }
    }
}
