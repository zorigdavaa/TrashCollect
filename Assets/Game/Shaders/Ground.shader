// Level floor. _Mask (0 dirty, 1 clean) is painted while the robot cleans; _Water switches to a liquid look.
Shader "Scrunch/Ground"
{
    Properties
    {
        _Mask("Clean mask", 2D) = "black" {}
        _DirtyA("Dirty A", Color) = (.4,.35,.3,1) _DirtyB("Dirty B", Color) = (.3,.27,.25,1)
        _CleanA("Clean A", Color) = (.5,.8,.4,1) _CleanB("Clean B", Color) = (.6,.88,.45,1)
        _Edge("Edge glow", Color) = (1,1,.8,1)
        _Half("Half size", Float) = 14 _Water("Water", Float) = 0
        _Goo("Wet slime", Range(0,1)) = 0 _GooA("Slime A", Color) = (.46,.3,.5,1) _GooB("Slime B", Color) = (.3,.2,.36,1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_Mask); SAMPLER(sampler_Mask);
            CBUFFER_START(UnityPerMaterial)
            float4 _DirtyA,_DirtyB,_CleanA,_CleanB,_Edge,_GooA,_GooB; float _Half,_Water,_Goo;
            CBUFFER_END
            struct A { float4 p:POSITION; float3 n:NORMAL; };
            struct V { float4 p:SV_POSITION; float3 w:TEXCOORD0; float3 n:TEXCOORD1; float fog:TEXCOORD2; };
            float h2(float2 p){ p=frac(p*float2(123.34,345.45)); p+=dot(p,p+34.345); return frac(p.x*p.y); }
            float vn(float2 p){ float2 i=floor(p),f=frac(p); f=f*f*(3-2*f);
                return lerp(lerp(h2(i),h2(i+float2(1,0)),f.x),lerp(h2(i+float2(0,1)),h2(i+1),f.x),f.y); }
            float gooH(float2 p){ float t=_Time.y; return vn(p*1.5+t*.06)*.65+vn(p*3.4-t*.05)*.35; }
            V vert(A i){ V o; o.w=TransformObjectToWorld(i.p.xyz); o.p=TransformWorldToHClip(o.w); o.n=TransformObjectToWorldNormal(i.n); o.fog=ComputeFogFactor(o.p.z); return o; }
            half4 frag(V i):SV_Target
            {
                float2 q=i.w.xz; float t=_Time.y;
                float m=SAMPLE_TEXTURE2D(_Mask,sampler_Mask,q/(_Half*2)+.5).r;
                float wob=vn(q*2.3)*.5+vn(q*6)*.25;
                float k=smoothstep(.42,.5,m+(wob-.37)*.35);
                float edge=smoothstep(.28,.45,m+(wob-.37)*.35)*(1-k);
                float d=vn(q*.9+(_Water*t*.12))*.6+vn(q*3.1)*.4;
                float3 dirty=lerp(_DirtyA.rgb,_DirtyB.rgb,smoothstep(.35,.6,d));
                dirty=lerp(dirty,_DirtyB.rgb*.75,smoothstep(.72,.78,vn(q*1.7+9)));
                dirty*=1+saturate(m/.15)*.32; // each cleared layer lets a little light in
                // Slime: a thick wet coat that the scrubber wipes away.
                float gh=gooH(q); float2 gd=float2(gooH(q+float2(.14,0)),gooH(q+float2(0,.14)))-gh;
                float3 gn=normalize(float3(-gd.x*3.2,1,-gd.y*3.2));
                float3 goo=lerp(_GooB.rgb,_GooA.rgb,smoothstep(.3,.62,gh));
                dirty=lerp(dirty,goo,_Goo);
                float2 cq=floor(q/2.0); float chk=fmod(abs(cq.x+cq.y),2);
                float3 cland=lerp(_CleanA.rgb,_CleanB.rgb,chk*.75); cland*=.96+.08*vn(q*5);
                float w1=vn(q*1.3+float2(t*.35,t*.2)), w2=vn(q*1.9-float2(t*.25,t*.3));
                float ca=smoothstep(.035,.0,abs(w1-w2));
                float3 cwat=lerp(_CleanA.rgb,_CleanB.rgb,smoothstep(.3,.7,w1))+ca*.28;
                float3 alb=lerp(dirty,lerp(cland,cwat,_Water),k);
                alb=lerp(alb,_Edge.rgb,edge*lerp(.55,.9,_Goo));
                float3 n=normalize(i.n);
                Light l=GetMainLight(TransformWorldToShadowCoord(i.w));
                float r=saturate(dot(n,l.direction)*1.25)*l.shadowAttenuation;
                float3 col=alb*(SampleSH(n)+l.color*r);
                float gs=dot(gn,normalize(l.direction+normalize(GetWorldSpaceViewDir(i.w))));
                col+=(smoothstep(.985,.993,gs)*.5+smoothstep(.9,.98,gs)*.1)*l.shadowAttenuation*_Goo*(1-k)*(1-edge);
                return half4(MixFog(col,i.fog),1);
            }
            ENDHLSL
        }
    }
}
