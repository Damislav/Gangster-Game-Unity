Shader "Breakwater/Spray"
{
    SubShader
    {
        Tags { "RenderPipeline"="HDRenderPipeline" "RenderType"="Transparent" "Queue"="Transparent+30" }
        Pass
        {
            Name "ForwardOnly"
            Tags { "LightMode"="ForwardOnly" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
            #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"
            struct Vertex {float4 pos:POSITION; float3 uv:TEXCOORD0; float4 tint:COLOR;};
            struct Data {float4 pos:SV_POSITION; float3 uv:TEXCOORD0; float4 tint:COLOR;};
            Data Vert(Vertex v)
            {
                Data o;
                o.pos=TransformObjectToHClip(v.pos.xyz);
                o.uv=v.uv;
                o.tint=v.tint;
                return o;
            }
            float Noise(float2 p)
            {
                float2 f=frac(p);
                f=f*f*(3-2*f);
                float2 q=floor(p);
                float4 v=frac(sin(dot(q,float2(41,63))+float4(0,41,63,104))*2324);
                return lerp(lerp(v.x,v.y,f.x),lerp(v.z,v.w,f.x),f.y);
            }
            float4 Frag(Data i):SV_Target
            {
                float r=length(i.uv.xy);
                float a=saturate(1-r);
                if (i.uv.z>1.5)
                {
                    float d=Noise(i.uv.xy*4)+.48*Noise(i.uv.xy*11)+.16*Noise(i.uv.xy*25);
                    a=saturate((1.05-r)*2+d*.54-.68);
                    i.tint.rgb*=.49+d*.71;
                }
                else if (i.uv.z>.5) a=saturate(1-abs(r-.82)*9);
                return float4(i.tint.rgb,i.tint.a*a);
            }
            ENDHLSL
        }
    }
}
