Shader "Perception/UI/ComicKaleidoscope"
{
    Properties
    {
        [PerRendererData] _MainTex ("Original comic", 2D) = "white" {}
        _Elapsed ("Sequence time", Float) = 0
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Pass
        {
            Stencil { Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask] }
            Blend SrcAlpha OneMinusSrcAlpha
            ColorMask [_ColorMask]
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            struct appdata { float4 vertex:POSITION; float2 uv:TEXCOORD0; fixed4 color:COLOR; };
            struct v2f { float4 vertex:SV_POSITION; float2 uv:TEXCOORD0; float4 world:TEXCOORD1; fixed4 color:COLOR; };
            sampler2D _MainTex;
            float _Elapsed;
            float4 _ClipRect;
            v2f vert(appdata v)
            {
                v2f o; o.world=v.vertex; o.vertex=UnityObjectToClipPos(v.vertex); o.uv=v.uv; o.color=v.color; return o;
            }
            float3 SampleOriginal(float2 uv)
            {
                // 合成源保留预乘 RGB 与总覆盖率，接缝处归一化，避免白色裂缝。
                float4 c=tex2D(_MainTex,uv);
                return c.rgb/max(c.a,.001);
            }
            float2 Mirrored(float2 p, float style, float phase)
            {
                float radius=length(p), angle=atan2(p.y,p.x);
                float petals=8, zoom=.82, turn=.14*phase;
                if(style>.5 && style<1.5) { petals=12; zoom=.67+.05*sin(phase*3.14159); turn=-.1*phase; }
                if(style>1.5 && style<2.5) { petals=8; radius=frac(radius*1.7-phase*.24+.12)*.65; turn=.07*phase; }
                if(style>2.5 && style<3.5) { petals=6; radius*=1+.13*cos(angle*6)*sin(phase*3.14159); zoom=.9; turn=.09*phase; }
                if(style>3.5) { petals=16; radius+=.025*sin(radius*28-phase*4); zoom=.74; turn=-.08*phase; }
                float wedge=6.2831853/petals;
                float folded=abs(frac((angle+turn)/wedge+.5)-.5)*wedge;
                // 镜像的是原画的采样坐标，画格与中心完全不动。
                return float2(.5537037,.5421903)+float2(cos(folded+1.1)*radius*zoom*.51574,sin(folded+1.1)*radius*zoom);
            }
            fixed4 frag(v2f i):SV_Target
            {
                float2 center=float2(.5537037,.5421903);
                float2 p=(i.uv-center)*float2(1.939,1);
                float angle=atan2(p.y,p.x);
                float sector=floor(frac((angle+3.14159265)/6.2831853)*8);
                float reveal=smoothstep(0,.48,_Elapsed-2.1-sector*.3);
                float3 ink=SampleOriginal(i.uv)*reveal;
                float sequence=clamp((_Elapsed-5)/2.3,0,4.999);
                float style=floor(sequence), phase=frac(sequence);
                float3 next=SampleOriginal(Mirrored(p,style,phase));
                float3 prev=SampleOriginal(Mirrored(p,max(0,style-1),1));
                next=lerp(prev,next,smoothstep(0,.18,phase));
                ink=lerp(ink,next,smoothstep(5,5.65,_Elapsed));
                float radius=length(p);
                float pointAlpha=smoothstep(1.55,1.85,_Elapsed)*(1-smoothstep(4.8,5.1,_Elapsed));
                float outer=1-smoothstep(.014,.017,radius);
                float inner=1-smoothstep(.006,.009,radius);
                ink=lerp(ink,1,outer*pointAlpha); ink=lerp(ink,0,inner*pointAlpha);
                fixed4 c=fixed4(saturate(ink),1)*i.color;
                #ifdef UNITY_UI_CLIP_RECT
                c.a*=UnityGet2DClipping(i.world.xy,_ClipRect);
                #endif
                return c;
            }
            ENDCG
        }
        // 初始化时将八张透明原画加到同一张临时纹理，无需修改源图片。
        Pass
        {
            ZTest Always Blend One One
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment composite
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            fixed4 composite(v2f_img i):SV_Target { fixed4 c=tex2D(_MainTex,i.uv); return fixed4(c.rgb*c.a,c.a); }
            ENDCG
        }
    }
}
