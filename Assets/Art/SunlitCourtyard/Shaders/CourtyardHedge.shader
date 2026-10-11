Shader "Perception/Sunlit Courtyard Hedge"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _FoliageTex ("Original Foliage Texture", 2D) = "white" {}
        _BaseColor ("Hedge Top Color", Color) = (0.5137255,0.6862745,0.3764706,1)
        _ShadeColor ("Lower Shade Color", Color) = (0.2196078,0.3843137,0.2313725,1)
        _ShadeMode ("Lower Shade Mode", Range(0,1)) = 0
        _FoliageScale ("Foliage Size In World Units", Float) = 1.4
        _DetailStrength ("Leaf Detail Strength", Range(0,0.5)) = 0.20
        _DetailCenter ("Leaf Luminance Midpoint", Range(0.01,0.5)) = 0.085
        _ShadeDetailStrength ("Shade Leaf Detail Strength", Range(0,0.2)) = 0.035
        _ClumpStrength ("Horizontal Foliage Color Variation", Range(0,0.4)) = 0.13
        _ClumpSize ("Horizontal Foliage Size", Vector) = (2.1,0.65,0,0)
        _GridOrigin ("Tilemap World Origin", Vector) = (0,0,0,0)
        _CellSize ("Grid Cell Size", Float) = 0.25
        _CornerRadius ("Outer Corner Radius In Cells", Range(0,0.24)) = 0.08
        [HideInInspector] _Color ("Tint", Color) = (1,1,1,1)
        [HideInInspector] _RendererColor ("Renderer Color", Color) = (1,1,1,1)
        [HideInInspector] _Flip ("Flip", Vector) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "CanUseSpriteAtlas"="True" }
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Cull Off
        ZWrite Off
        Pass
        {
            Tags { "LightMode"="Universal2D" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

            TEXTURE2D(_FoliageTex);
            SAMPLER(sampler_FoliageTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _ShadeColor;
                half4 _Color;
                half4 _RendererColor;
                float4 _GridOrigin;
                float4 _ClumpSize;
                float _FoliageScale;
                float _CellSize;
                float _CornerRadius;
                half _ShadeMode;
                half _DetailStrength;
                half _DetailCenter;
                half _ShadeDetailStrength;
                half _ClumpStrength;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 worldXY : TEXCOORD0;
                float adjacency : TEXCOORD1;
                half alpha : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                #ifdef UNITY_INSTANCING_ENABLED
                    input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteFlip);
                #endif
                float3 worldPosition = TransformObjectToWorld(input.positionOS);
                output.positionCS = TransformWorldToHClip(worldPosition);
                output.worldXY = worldPosition.xy;
                // Tile.color.r 是邻接数据，不能参与可见颜色相乘。
                output.adjacency = input.color.r * 255.0;
                output.alpha = input.color.a * _Color.a * _RendererColor.a;
                #ifdef UNITY_INSTANCING_ENABLED
                    output.alpha *= unity_SpriteColor.a;
                #endif
                return output;
            }

            float Hash(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            float SoftNoise(float2 p)
            {
                float2 cell = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(cell), Hash(cell + float2(1,0)), f.x),
                            lerp(Hash(cell + float2(0,1)), Hash(cell + float2(1,1)), f.x), f.y);
            }

            float MirrorRepeat(float p)
            {
                return 1.0 - abs(frac(p * 0.5) * 2.0 - 1.0);
            }

            float HasNeighbor(float flags, float bitValue)
            {
                return fmod(floor(flags / bitValue), 2.0);
            }

            float RoundCorner(float2 cornerDistance, float radius)
            {
                // 仅裁极小外拐角；接邻瓦片的直边从不裁切，避免内部缝隙。
                if (cornerDistance.x >= radius || cornerDistance.y >= radius)
                    return 1.0;
                float distanceFromArc = length(cornerDistance - radius) - radius;
                float softness = max(fwidth(distanceFromArc), 0.0001);
                return 1.0 - smoothstep(-softness, softness, distanceFromArc);
            }

            float BoundaryAlpha(float2 worldXY, float flags)
            {
                float radius = clamp(_CornerRadius, 0.0, 0.24);
                if (radius <= 0.00001)
                    return 1.0;
                float2 local = frac((worldXY - _GridOrigin.xy) / max(_CellSize, 0.0001));
                float up = HasNeighbor(flags, 1.0);
                float right = HasNeighbor(flags, 2.0);
                float down = HasNeighbor(flags, 4.0);
                float left = HasNeighbor(flags, 8.0);
                float alpha = 1.0;
                if (left + down < 0.5)
                    alpha *= RoundCorner(local, radius);
                if (right + down < 0.5)
                    alpha *= RoundCorner(float2(1.0 - local.x, local.y), radius);
                if (left + up < 0.5)
                    alpha *= RoundCorner(float2(local.x, 1.0 - local.y), radius);
                if (right + up < 0.5)
                    alpha *= RoundCorner(1.0 - local, radius);
                return alpha;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float flags = clamp(floor(input.adjacency + 0.5), 0.0, 15.0);
                float alpha = BoundaryAlpha(input.worldXY, flags);

                // 用同一张用户树墙原图跨格连续采样，中央 80% 避开原图边框。
                float2 foliagePosition = input.worldXY / max(_FoliageScale, 0.01);
                float2 foliageUV = 0.1 + 0.8 * float2(MirrorRepeat(foliagePosition.x), MirrorRepeat(foliagePosition.y));
                half3 foliage = SAMPLE_TEXTURE2D(_FoliageTex, sampler_FoliageTex, foliageUV).rgb;
                half luminance = dot(foliage, half3(0.2126, 0.7152, 0.0722));
                half leafVariation = clamp((luminance - _DetailCenter) / max(_DetailCenter, 0.01h), -1.0h, 1.0h);

                // 横向舒展的静态色团跨瓦片连续，不添加逐格随机颜色或动画。
                float2 clumpPosition = input.worldXY / max(_ClumpSize.xy, float2(0.01,0.01));
                half clumpVariation = (SoftNoise(clumpPosition + float2(8.1,4.7)) * 0.75
                                    + SoftNoise(clumpPosition * 1.7 + float2(2.3,9.2)) * 0.25) * 2.0 - 1.0;
                half shadeMode = saturate(_ShadeMode);
                half leafStrength = lerp(_DetailStrength, _ShadeDetailStrength, shadeMode);
                half clumpStrength = _ClumpStrength * lerp(1.0h, 0.15h, shadeMode);
                half4 surface = lerp(_BaseColor, _ShadeColor, shadeMode);
                half3 color = saturate(surface.rgb * (1.0h + leafVariation * leafStrength + clumpVariation * clumpStrength));
                return half4(color, surface.a * input.alpha * alpha);
            }
            ENDHLSL
        }
    }
}
