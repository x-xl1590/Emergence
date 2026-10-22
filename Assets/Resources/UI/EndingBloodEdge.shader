Shader "Perception/UI/EndingBloodEdge"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _DarkBlood ("Dark Blood", Color) = (0.28,0.015,0.025,1)
        _BrightBlood ("Moving Blood", Color) = (0.75,0.055,0.075,1)
        _RectSize ("Rect Size", Vector) = (520,64,0,0)
        _EdgeWidth ("Edge Width", Range(2,4)) = 3
        _DripLength ("Maximum Drip Length", Range(0,6)) = 6
        _FlowTime ("Unscaled Time", Float) = 0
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
        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]
        Pass
        {
            Name "BloodEdge"
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            fixed4 _Color, _DarkBlood, _BrightBlood;
            float4 _ClipRect, _RectSize;
            float _EdgeWidth, _DripLength, _FlowTime;

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.worldPosition = v.vertex;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord;
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 size = max(_RectSize.xy, float2(1,1));
                float2 localPixel = saturate(i.uv) * size;
                float2 distanceToSide = min(localPixel, size - localPixel);
                float distanceToEdge = min(distanceToSide.x, distanceToSide.y);
                float width = clamp(_EdgeWidth, 2, 4);
                float dripLength = clamp(_DripLength, 0, 6);
                float alpha = 1 - smoothstep(width - 0.65, width + 0.35, distanceToEdge);

                // 稀疏小滴仅从上沿向内下行，最大六像素；中心永远不着色。
                float dripCell = frac(localPixel.x / 76 + 0.15);
                float dripColumn = pow(saturate(1 - abs(dripCell - 0.5) * 12), 2);
                float dripPhase = 0.5 + 0.5 * sin(_FlowTime * 1.6 + floor(localPixel.x / 76) * 2.1);
                float topDepth = size.y - localPixel.y;
                float extraDepth = max(width, dripLength * dripPhase * dripColumn);
                float dripAlpha = (1 - smoothstep(extraDepth - 0.65, extraDepth + 0.35, topDepth)) * dripColumn;
                alpha = max(alpha, dripAlpha);
                // 硬性范围保证抗锯齿和以后改参都不会蔓延到按钮中间。
                alpha *= 1 - step(max(width, dripLength), distanceToEdge);

                // 按矩形周长连续推进一段较亮的暗红血色，非整块红底。
                float perimeterPosition;
                if (distanceToSide.y <= distanceToSide.x)
                    perimeterPosition = localPixel.y > size.y * 0.5 ? localPixel.x : size.x + size.y + (size.x - localPixel.x);
                else
                    perimeterPosition = localPixel.x > size.x * 0.5 ? size.x + (size.y - localPixel.y) : size.x * 2 + size.y + localPixel.y;
                float perimeter = max(1, 2 * (size.x + size.y));
                float phase = frac(perimeterPosition / perimeter - _FlowTime * 0.12);
                float highlight = pow(saturate(1 - abs(phase - 0.5) * 4), 2);
                fixed4 result = lerp(_DarkBlood, _BrightBlood, highlight) * i.color;
                result.a *= alpha * tex2D(_MainTex, i.uv).a;
                #ifdef UNITY_UI_CLIP_RECT
                result.a *= UnityGet2DClipping(i.worldPosition.xy, _ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(result.a - 0.001);
                #endif
                return result;
            }
            ENDCG
        }
    }
}
