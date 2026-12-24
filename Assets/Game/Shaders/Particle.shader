Shader "Scrunch/Particle"
{
    Properties { _Soft("Ring", Float) = 0 }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial) float _Soft; CBUFFER_END
            struct A { float4 p:POSITION; float4 c:COLOR; float2 u:TEXCOORD0; };
            struct V { float4 p:SV_POSITION; float4 c:COLOR; float2 u:TEXCOORD0; };
            V vert(A i){ V o; o.p=TransformObjectToHClip(i.p.xyz); o.c=i.c; o.u=i.u*2-1; return o; }
            half4 frag(V i):SV_Target
            {
                float r=length(i.u);
                float disc=smoothstep(1,.85,r), ring=smoothstep(1,.93,r)*smoothstep(.72,.86,r);
                return half4(i.c.rgb, i.c.a*lerp(disc,ring,_Soft));
            }
            ENDHLSL
        }
    }
}
