Shader "Perception/Level05/BrushFlow"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _BrushTex ("Reference brush pattern", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _WallMode ("Wall silhouette", Float) = 0
        _PatternScale ("Pattern repeats per world unit", Float) = 0.035
        _FlowSpeed ("Horizontal flow", Float) = 0.0018
        _AnimationStrength ("Row displacement", Float) = 0.0015
        _BrushTimeOverride ("Preview time (-1 uses game time)", Float) = -1
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "CanUseSpriteAtlas"="True" }
        Cull Off ZWrite Off ZTest LEqual
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            Tags { "LightMode"="Universal2D" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_BrushTex); SAMPLER(sampler_BrushTex);
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _WallMode, _PatternScale, _FlowSpeed, _AnimationStrength, _BrushTimeOverride;
            CBUFFER_END
            float _L05BrushEditorTime, _L05BrushEditorActive;
            struct Attributes { float3 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float2 world : TEXCOORD1; half4 color : COLOR; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(v.positionOS);
                o.positionCS = TransformWorldToHClip(world);
                o.world = world.xy;
                o.uv = v.uv;
                o.color = v.color * _Color;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                half4 mask = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                float clock = lerp(_Time.y, _L05BrushEditorTime, saturate(_L05BrushEditorActive));
                clock = _BrushTimeOverride >= 0 ? _BrushTimeOverride : clock;
                float tick = floor(clock * 6.0) / 6.0;
                float row = floor(i.world.y * 1.5);
                float2 uv = i.world * _PatternScale;
                uv.x += tick * _FlowSpeed + sin(row * 2.37 + tick * 0.55) * _AnimationStrength;
                half3 brush = SAMPLE_TEXTURE2D(_BrushTex, sampler_BrushTex, uv).rgb;
                half shimmer = 0.97 + 0.03 * sin(clock * 1.5 + row * 0.33);
                half3 floorColor = brush * (0.78 * shimmer);
                half edge = smoothstep(0.48, 0.72, max(mask.r, max(mask.g, mask.b)));
                half3 wallColor = lerp(brush * 0.06 + half3(0.045, 0.025, 0.10), half3(0.52, 0.82, 0.79), edge * 0.9);
                half3 color = lerp(floorColor, wallColor, saturate(_WallMode));
                return half4(color * i.color.rgb, mask.a * i.color.a);
            }
            ENDHLSL
        }
    }
}
