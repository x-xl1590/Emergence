Shader "Perception/Ending/Sense Particle"
{
    Properties
    {
        _Tint ("颜色", Color) = (1, 0.88, 0.6, 1)
        _Particle ("种类 / 预警 / 年龄 / 命中半径", Vector) = (0, -1, 0, 0.4)
        _Style ("柔光 / 尾纹 / 细节 / 相位", Vector) = (0.65, 0.5, 0.75, 0)
        _Motion ("自转 / 升空 / 碎散", Vector) = (0, 0, -1, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            UNITY_INSTANCING_BUFFER_START(ParticleProps)
                UNITY_DEFINE_INSTANCED_PROP(float4, _Tint)
                UNITY_DEFINE_INSTANCED_PROP(float4, _Particle)
                UNITY_DEFINE_INSTANCED_PROP(float4, _Style)
                UNITY_DEFINE_INSTANCED_PROP(float4, _Motion)
            UNITY_INSTANCING_BUFFER_END(ParticleProps)

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }
            float Disk(float2 p, float radius, float feather)
            {
                return 1.0 - smoothstep(radius - feather, radius + feather, length(p));
            }
            float Ring(float2 p, float radius, float width)
            {
                return 1.0 - smoothstep(width, width + max(fwidth(p.x), .012), abs(length(p) - radius));
            }
            float2 Rotate(float2 p, float angle)
            {
                float s, c; sincos(angle, s, c);
                return float2(c*p.x - s*p.y, s*p.x + c*p.y);
            }
            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float4 tint = UNITY_ACCESS_INSTANCED_PROP(ParticleProps, _Tint);
                float4 data = UNITY_ACCESS_INSTANCED_PROP(ParticleProps, _Particle);
                float4 style = UNITY_ACCESS_INSTANCED_PROP(ParticleProps, _Style);
                float4 motion = UNITY_ACCESS_INSTANCED_PROP(ParticleProps, _Motion);
                float2 p = input.uv / (motion.z >= 0 ? 1 + motion.z*.7 : 1);
                float age = data.z, hit = max(.12, data.w);
                bool warning = data.y >= 0.0;
                float light = 0, body = 0, detail = 0, mist = 0;
                float3 hue = tint.rgb;
                float halo = exp2(-dot(p,p) * 4.8) * .2 * style.x;

                if (data.x < .5)
                {
                    // 视觉：饱满的聚焦光梭，边缘只留少许折射色，亮度集中在内部光丝。
                    float2 lens = p / float2(1.05, 1.5);
                    body = Disk(lens, hit, .035);
                    float edge = Ring(lens, hit, .025);
                    float2 inner = p / float2(hit*.9, hit*1.3);
                    float focus = exp2(-dot(inner,inner)*1.55);
                    float streak = exp2(-p.x*p.x*150) * saturate(1 + p.y*.6) * (1-smoothstep(-.15,.1,p.y));
                    float chroma = saturate(p.x / hit * .5 + .5);
                    hue = lerp(tint.rgb, float3(1,.97,.79),focus*.56);
                    hue = lerp(hue, lerp(float3(.50,.87,1), float3(1,.58,.28),chroma),edge*.22);
                    float filamentDistance = (p.x-.07*sin(p.y*12+age*.7))/max(.025,hit*.10);
                    float filament = exp2(-filamentDistance*filamentDistance);
                    light = focus*.72 + edge*.10 + filament*body*.14;
                    mist = streak*.38*style.y + halo;
                    detail = filament * body * .22;
                }
                else if (data.x < 1.5)
                {
                    // 听觉：一枚饱满的压缩波头和三道逐渐疏开的回声，而非空心圆。
                    float2 head = p / float2(1.12, 1.05);
                    body = Disk(head, hit, .035);
                    light = Ring(p + float2(0,.18), hit+.13, .045) * smoothstep(-.15,.06,p.y);
                    [unroll] for (int i = 0; i < 3; i++)
                    {
                        float offset = .3 + i*.34;
                        float2 q = p + float2(0, offset);
                        float echo = Ring(q + float2(0,.23), hit+.22+i*.04, .025);
                        echo *= smoothstep(-.1,.12,q.y) * (1-i*.2);
                        mist += echo * (.27 + .08*sin(age*9-i*1.5)) * style.y;
                    }
                    detail = exp2(-p.x*p.x*140) * body * .32;
                    mist += halo*.6;
                }
                else if (data.x < 2.5)
                {
                    // 触觉：有明暗切面的实体碎块，外围小屑保持装饰性，不扩大碰撞。
                    float2 q = Rotate(p, motion.x + style.w);
                    float polygon = max(max(abs(q.x)*.85 + abs(q.y)*.65, abs(q.y)*1.02), abs(q.x)*1.08);
                    body = 1-smoothstep(hit*1.1-.025, hit*1.1+.025,polygon);
                    float facet = saturate(.48 + q.x*1.25 - q.y*.5);
                    hue *= .48 + facet*.62;
                    light = (1-smoothstep(.014,.04,abs(q.x + q.y*.7 - .045))) * body * .2;
                    light += (1-smoothstep(.014,.038,abs(polygon-hit*1.1))) * body * .42;
                    [unroll] for (int i = 0; i < 3; i++)
                    {
                        float a = style.w + i*2.15 + age*.7;
                        float2 shard = float2(sin(a), cos(a)) * (hit+.16+i*.07);
                        float2 s = Rotate(p-shard,a);
                        mist += (1-smoothstep(.04,.07,abs(s.x)+abs(s.y)*1.6)) * .45 * style.z;
                    }
                    detail = facet * body * .1;
                    mist += halo*.28;
                }
                else
                {
                    // 嗅觉：卷动云团与少量凝聚亮粉；不画封闭圆框，浓雾到淡雾的过渡提示范围。
                    float2 q = Rotate(p, age*.28 + style.w);
                    [unroll] for (int i = 0; i < 5; i++)
                    {
                        float a = i*1.257 + age*(.42+i*.08) + style.w;
                        float2 drift = float2(cos(a), sin(a)) * (hit*.79 + .06*sin(age+i));
                        float2 wisp = (q-drift)/float2(.25+i*.022,.32-i*.015);
                        float puff = exp2(-dot(wisp,wisp)*1.2);
                        mist += puff*(.14+i*.006);
                        float2 mote = q - float2(sin(a*1.3),cos(a*.85))*hit*(.45+i*.1);
                        light += exp2(-dot(mote,mote)*(1100+i*180))*(.24+.16*sin(age*3+i));
                    }
                    float angle = atan2(p.y,p.x);
                    float swirl = .5+.5*sin(angle*3 + length(p)*14 - age*1.35 + style.w);
                    float cloudEdge = hit + .035 + .035*sin(angle*5 + age*.6);
                    body = Disk(p,cloudEdge,.095)*(.33+.17*swirl);
                    // 稀疏短碎光只占外缘的小部分，不连成规则圆环。
                    float flecks = smoothstep(.94,.995,sin(angle*7 + style.w - age*.42));
                    light += Ring(p,hit+.01,.012)*flecks*.22;
                    detail = exp2(-dot(p,p)/(hit*hit)*7)*(.27+.08*sin(age*3));
                    hue = lerp(tint.rgb,float3(.91,1,.66),swirl*.13);
                    mist *= .65 + style.z*.35;
                }

                float alpha, shine;
                if (warning)
                {
                    // 预告仅雾/外缘；临界时聚亮，实体危险芯在激活的一刻才出现。
                    float nearing = smoothstep(.5, 1.0, data.y);
                    float outline = Ring(p, hit + (1-data.y)*.14, .016);
                    alpha = mist*.62 + outline*(.12+.38*nearing) + body*.08;
                    shine = light*.12 + outline*.12*nearing;
                    if (data.x > 2.5)
                    {
                        // 旧气味从薄到浓连续积聚；激活时才出现聚光与亮粉，预告也不用圆框。
                        alpha = mist*(.24+.28*nearing) + body*(.16+.23*nearing);
                        shine = detail*.04*nearing;
                    }
                }
                else
                {
                    alpha = saturate(body*.90 + light*.65 + mist);
                    shine = (light*.50 + detail*style.z) * (1 + motion.y*.35);
                }
                if (motion.z >= 0)
                {
                    float fragment = .45 + .55*smoothstep(-.15,.4,sin(atan2(p.y,p.x)*7+style.w));
                    alpha *= (1-motion.z)*fragment;
                    shine *= (1-motion.z)*fragment;
                }
                alpha *= tint.a;
                float3 rgb = hue * alpha + lerp(hue,float3(1,1,.96),.8)*shine*tint.a;
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
}
