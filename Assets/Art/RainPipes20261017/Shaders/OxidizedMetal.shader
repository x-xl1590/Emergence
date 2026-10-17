Shader "Perception/Rain Pipes/OxidizedMetal"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _ShadowColor ("Metal shadows", Color) = (0.18,0.24,0.28,1)
        _MidColor ("Metal body", Color) = (0.40,0.50,0.54,1)
        _HighlightColor ("Original ink highlights", Color) = (0.78,0.84,0.84,1)
        _AccentColor ("Patina / wet reflection", Color) = (0.25,0.49,0.47,1)
        _AccentStrength ("Accent strength", Range(0,1)) = 0.25
        _PatternScale ("Patina scale", Range(0.1,12)) = 2.7
        _SheenSpeed ("Wet reflection speed", Range(0,1)) = 0.12
        _PreviewTime ("Preview clock (-1 = game time)", Float) = -1
        [HideInInspector] _RendererColor ("RendererColor", Color) = (1,1,1,1)
        [HideInInspector] _Flip ("Flip", Vector) = (1,1,1,1)
        [HideInInspector] _AlphaTex ("External Alpha", 2D) = "white" {}
        [HideInInspector] _EnableExternalAlpha ("Enable External Alpha", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "CanUseSpriteAtlas"="True" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Pass
        {
            Tags { "LightMode"="Universal2D" }
            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex PipeVertex
            #pragma fragment PipeFragment
            #pragma multi_compile_instancing
            #define PIPE_SURFACE_MODE 1
            #include "RainPipeSurface.hlsl"
            ENDHLSL
        }
    }
}
