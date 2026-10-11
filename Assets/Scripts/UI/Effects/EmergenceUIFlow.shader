Shader "Perception/UI/Floral Flow"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("UI Tint", Color) = (1,1,1,1)
        _BaseColor ("Base Color", Color) = (0.78,0.79,0.83,0.65)
        _FlowColor ("Flow Color", Color) = (0.77,0.96,0.98,1)
        _FlowSpeed ("Flow Speed", Range(0,1)) = 0.14
        _FlowWidth ("Flow Width", Range(0.01,0.5)) = 0.12
        _FlowIntensity ("Flow Intensity", Range(0,2)) = 0.8
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Stencil { Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask] }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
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
            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 texcoord : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 vertex : SV_POSITION; fixed4 color : COLOR; float2 texcoord : TEXCOORD0; float4 worldPosition : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            sampler2D _MainTex;
            fixed4 _Color, _BaseColor, _FlowColor, _TextureSampleAdd;
            float4 _ClipRect;
            float _EmergenceUITime, _FlowSpeed, _FlowWidth, _FlowIntensity;
            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.worldPosition = v.vertex;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.texcoord = v.texcoord;
                o.color = v.color * _Color;
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 texel = tex2D(_MainTex, i.texcoord) + _TextureSampleAdd;
                // 流光只存在于贴图原有 Alpha 花纹，不扩张或新增描边。
                float position = frac(i.texcoord.x * 0.75 + i.texcoord.y * 0.25 - _EmergenceUITime * _FlowSpeed);
                float distance = min(position, 1.0 - position);
                float flow = (1.0 - smoothstep(0.0, _FlowWidth, distance)) * _FlowIntensity;
                fixed4 color = fixed4(lerp(_BaseColor.rgb, _FlowColor.rgb, saturate(flow)),
                    texel.a * lerp(_BaseColor.a, _FlowColor.a, saturate(flow))) * i.color;
                #ifdef UNITY_UI_CLIP_RECT
                color.a *= UnityGet2DClipping(i.worldPosition.xy, _ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(color.a - 0.001);
                #endif
                return color;
            }
            ENDCG
        }
    }
}
