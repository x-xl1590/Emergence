Shader "Perception/Courtyard Shaft Fog"
{
    Properties
    {
        [HDR] _BeamColor("Sunlight Color", Color) = (1, 0.94, 0.82, 1)
        _FogColor("Mist Color", Color) = (0.88, 0.9, 0.82, 1)
        _BeamDirection("Beam Direction (World XY)", Vector) = (0.38, -0.925, 0, 0)
        _Origin("Beam Origin (World XY)", Vector) = (0, 0, 0, 0)
        _Spacing("Beam Spacing (World Units)", Float) = 4.6
        _Width("Beam Full Width (World Units)", Float) = 1.8
        _Feather("Beam Edge Softness", Range(0.05, 1)) = 0.8
        _Intensity("Beam Opacity", Range(0, 0.5)) = 0.12
        _FogAmount("Mist Opacity", Range(0, 0.15)) = 0.025
        _NoiseScale("Mist Scale (World Frequency)", Float) = 0.4
        _FlowSpeed("Mist Drift (World Units Per Second)", Float) = 0.09
        _BoundsMinMax("Level Bounds (Min X,Y,Max X,Y)", Vector) = (-12, -22, 13, 22)
        _BoundsFeather("Level Edge Fade (World Units)", Float) = 2
        _Opacity("Overall Opacity", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        // 预乘透明混合仍保留背后的角色与地砖；亮度由真正的 Light2D 负责。
        Blend One OneMinusSrcAlpha
        ZWrite Off
        ZTest LEqual
        Cull Off

        Pass
        {
            Name "CourtyardShaftFog"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BeamColor;
                float4 _FogColor;
                float4 _BeamDirection;
                float4 _Origin;
                float4 _BoundsMinMax;
                float _Spacing;
                float _Width;
                float _Feather;
                float _Intensity;
                float _FogAmount;
                float _NoiseScale;
                float _FlowSpeed;
                float _BoundsFeather;
                float _Opacity;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 worldXY : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 world = TransformObjectToWorld(input.positionOS);
                output.positionCS = TransformWorldToHClip(world);
                output.worldXY = world.xy;
                return output;
            }

            float Hash21(float2 p)
            {
                float3 q = frac(float3(p.xyx) * 0.1031);
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            float ValueNoise(float2 p)
            {
                float2 cell = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash21(cell), Hash21(cell + float2(1, 0)), f.x),
                    lerp(Hash21(cell + float2(0, 1)), Hash21(cell + float2(1, 1)), f.x), f.y);
            }

            float SoftLevelMask(float2 world)
            {
                float2 center = (_BoundsMinMax.xy + _BoundsMinMax.zw) * 0.5;
                float2 extent = max((_BoundsMinMax.zw - _BoundsMinMax.xy) * 0.5, float2(0.01, 0.01));
                float feather = max(_BoundsFeather, 0.01);
                float radius = min(min(extent.x, extent.y) * 0.35, feather * 0.5);
                float2 q = abs(world - center) - (extent - radius);
                float distance = length(max(q, float2(0, 0))) + min(max(q.x, q.y), 0.0) - radius;
                // 向区域内侧缓慢退隐，静态大尺度扰动打散矩形边；不会扩散到其它关卡。
                float inwardVariation = ValueNoise(world * 0.32 + float2(13.1, 7.7)) * feather * 0.15;
                return 1.0 - smoothstep(-feather, 0.0, distance + inwardVariation);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float mask = SoftLevelMask(input.worldXY) * saturate(_Opacity);
                float2 direction = _BeamDirection.xy;
                float directionLengthSq = dot(direction, direction);
                direction = directionLengthSq > 0.0001 ? direction * rsqrt(directionLengthSq) : float2(0, -1);
                float2 across = float2(-direction.y, direction.x);
                float2 relative = input.worldXY - _Origin.xy;
                float lateral = dot(relative, across);
                float longitudinal = dot(relative, direction);
                float spacing = max(abs(_Spacing), 0.05);
                float halfWidth = min(max(abs(_Width) * 0.5, 0.005), spacing * 0.48);

                // 中心线永远是 Origin + across * (整数 * Spacing)，与真实 Light2D 共用参数。
                // 不移动/扭曲条带边界，只有内部薄雾缓慢流动，避免光照与光束错位。
                float distanceToBeam = abs(frac(lateral / spacing + 0.5) - 0.5) * spacing;
                float featherStart = halfWidth * (1.0 - clamp(_Feather, 0.05, 1.0));
                float beam = 1.0 - smoothstep(featherStart, halfWidth, distanceToBeam);
                float beamIndex = floor(lateral / spacing + 0.5);
                float beamVariation = lerp(0.8, 1.0, Hash21(float2(beamIndex, 4.71)));

                float frequency = max(abs(_NoiseScale), 0.005);
                float2 driftPosition = float2(lateral, longitudinal - _Time.y * _FlowSpeed);
                // 沿光束方向拉长噪声；两层连续噪声足以形成薄雾，避免颗粒或旋涡。
                float2 mistPosition = driftPosition * float2(frequency, frequency * 0.35);
                float mist = ValueNoise(mistPosition) * 0.72
                    + ValueNoise(mistPosition * 2.03 + float2(8.7, 12.8)) * 0.28;
                float beamOpacity = beam * beamVariation * lerp(0.7, 1.0, mist)
                    * clamp(_Intensity, 0.0, 0.5) * saturate(_BeamColor.a) * mask;
                float fogOpacity = lerp(0.15, 1.0, smoothstep(0.22, 0.82, mist))
                    * clamp(_FogAmount, 0.0, 0.15) * saturate(_FogColor.a) * mask;

                // 光与雾各自合成一次，不把整个 Quad 变成均匀的白色遮罩。
                float opacity = beamOpacity + fogOpacity * (1.0 - beamOpacity);
                float3 premultiplied = _BeamColor.rgb * beamOpacity
                    + _FogColor.rgb * fogOpacity * (1.0 - beamOpacity);
                return half4(premultiplied, opacity);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
