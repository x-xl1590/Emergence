Shader "Perception/UI/ContinueFlow"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Mode ("Text mode", Float) = 0
        _FlowTime ("Unscaled time", Float) = 0
        _CycleSeconds ("Seven-color cycle seconds", Float) = 7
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
            float _Mode, _FlowTime, _CycleSeconds;
            v2f vert(appdata v)
            {
                v2f o; o.world=v.vertex; o.vertex=UnityObjectToClipPos(v.vertex);
                o.uv=v.uv; o.color=v.color*_Color; return o;
            }
            // 只由时间决定颜色：整圈与文字同色，红橙黄绿青蓝紫平滑循环。
            float3 sevenColorCycle(float time)
            {
                float phase=frac(time/max(.7,_CycleSeconds))*7;
                float3 red=float3(1,.08,.08), orange=float3(1,.48,.08), yellow=float3(1,.90,.10);
                float3 green=float3(.18,1,.28), cyan=float3(0,.9,1), blue=float3(.18,.36,1), violet=float3(.76,.18,1);
                if (phase<1) return lerp(red,orange,phase);
                if (phase<2) return lerp(orange,yellow,phase-1);
                if (phase<3) return lerp(yellow,green,phase-2);
                if (phase<4) return lerp(green,cyan,phase-3);
                if (phase<5) return lerp(cyan,blue,phase-4);
                if (phase<6) return lerp(blue,violet,phase-5);
                return lerp(violet,red,phase-6);
            }
            float4 frag(v2f i) : SV_Target
            {
                float4 original=tex2D(_MainTex,i.uv);
                float3 color=sevenColorCycle(_FlowTime);
                float alpha=original.a;
                if (_Mode < .5)
                {
                    // 原笔刷的实心 alpha 只用于遮黑内区，彩色仅留在向内提取的一层外描边。
                    float inner=min(min(tex2D(_MainTex,i.uv+float2(.006,0)).a,tex2D(_MainTex,i.uv-float2(.006,0)).a),
                                    min(tex2D(_MainTex,i.uv+float2(0,.010)).a,tex2D(_MainTex,i.uv-float2(0,.010)).a));
                    float edge=saturate((original.a-inner-.02)/.98);
                    color*=saturate(edge/max(original.a,.0001));
                }
                // 文字只取字图 alpha，同步使用整圈的纯色；不再叠加空间彩虹或闪白填色。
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
