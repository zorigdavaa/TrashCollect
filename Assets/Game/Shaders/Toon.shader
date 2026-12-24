// One shader for every solid object. Vertex colour = albedo, vertex alpha < 1 = glow.
// _BaseColor tints per instance; its alpha above 1 flashes the object white.
Shader "Scrunch/Toon"
{
    Properties { _BaseColor("Tint", Color) = (1,1,1,1) }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        UNITY_INSTANCING_BUFFER_START(Props)
            UNITY_DEFINE_INSTANCED_PROP(float4, _BaseColor)
        UNITY_INSTANCING_BUFFER_END(Props)
        float4 _Dust; // instance tint alpha below 1 buries the object in this colour
        struct A { float4 p:POSITION; float3 n:NORMAL; float4 c:COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            struct V { float4 p:SV_POSITION; float3 w:TEXCOORD0; float3 n:TEXCOORD1; float fog:TEXCOORD2; float4 c:COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            V vert(A i)
            {
                V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_TRANSFER_INSTANCE_ID(i,o);
                o.w = TransformObjectToWorld(i.p.xyz); o.p = TransformWorldToHClip(o.w);
                o.n = TransformObjectToWorldNormal(i.n); o.c = i.c; o.fog = ComputeFogFactor(o.p.z); return o;
            }
            half4 frag(V i):SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float4 tint = UNITY_ACCESS_INSTANCED_PROP(Props,_BaseColor);
                float3 n = normalize(i.n), v = normalize(GetWorldSpaceViewDir(i.w));
                float3 alb = i.c.rgb * tint.rgb;
                alb = lerp(_Dust.rgb * (.5 + .38*dot(alb, float3(.3,.6,.1))), alb, saturate(tint.a));
                Light l = GetMainLight(TransformWorldToShadowCoord(i.w));
                float ndl = dot(n,l.direction);
                float ramp = (smoothstep(-.05,.12,ndl)*.72 + smoothstep(.45,.62,ndl)*.28) * lerp(.0,1,l.shadowAttenuation);
                float3 col = alb * (SampleSH(n) + l.color*ramp);
                float spec = smoothstep(.93,.96, dot(n, normalize(l.direction+v))) * l.shadowAttenuation;
                col += spec * .22 * l.color;
                float rim = smoothstep(.62,.85, 1-saturate(dot(n,v))) * saturate(n.y+.4);
                col += alb * rim * .35;
                col = lerp(alb*2.2, col, saturate(i.c.a));
                col = lerp(col, float3(1.5,1.5,1.4), saturate(tint.a-1));
                return half4(MixFog(col,i.fog),1);
            }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="ShadowCaster" } ZWrite On ColorMask 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            float3 _LightDirection;
            float4 vert(A i):SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 w = TransformObjectToWorld(i.p.xyz), n = TransformObjectToWorldNormal(i.n);
                float4 h = TransformWorldToHClip(w + _LightDirection*_ShadowBias.x + n*(1-saturate(dot(_LightDirection,n)))*_ShadowBias.y);
                #if UNITY_REVERSED_Z
                h.z = min(h.z, UNITY_NEAR_CLIP_VALUE*h.w);
                #else
                h.z = max(h.z, UNITY_NEAR_CLIP_VALUE*h.w);
                #endif
                return h;
            }
            half4 frag():SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="DepthOnly" } ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            float4 vert(A i):SV_POSITION { UNITY_SETUP_INSTANCE_ID(i); return TransformObjectToHClip(i.p.xyz); }
            half4 frag():SV_Target { return 0; }
            ENDHLSL
        }
    }
}
