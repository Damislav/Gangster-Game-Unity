// Soft procedural smoke, fire and dust for particle systems. Colour and fade come from the particles.
Shader "Rossi/Street smoke"
{
    Properties
    {
        _Glow ("Brightness", Float) = 1
        _Additive ("Additive share", Range(0, 1)) = 0
        _Detail ("Billow detail", Range(0, 1)) = .7
        _Soft ("Metres of soft edge at walls and ground, 0 is off", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="HDRenderPipeline" "RenderType"="Transparent" "Queue"="Transparent+20" }
        Pass
        {
            Name "ForwardOnly"
            Tags { "LightMode"="ForwardOnly" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
            #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"
            float _Glow, _Additive, _Detail, _Soft;
            struct Vertex { float4 pos : POSITION; float2 uv : TEXCOORD0; float4 tint : COLOR; };
            struct Data { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float4 tint : COLOR; float seed : TEXCOORD1; };
            Data Vert(Vertex v)
            {
                Data o;
                o.pos = TransformObjectToHClip(v.pos.xyz);
                o.uv = v.uv * 2 - 1;
                o.tint = v.tint;
                o.seed = v.tint.a * 3;            // the fade also moves the pattern, so a puff keeps changing
                return o;
            }
            float Noise(float2 p)
            {
                float2 f = frac(p), q = floor(p);
                f = f * f * (3 - 2 * f);
                float4 v = frac(sin(dot(q, float2(41, 63)) + float4(0, 41, 63, 104)) * 2324);
                return lerp(lerp(v.x, v.y, f.x), lerp(v.z, v.w, f.x), f.y);
            }
            float4 Frag(Data i) : SV_Target
            {
                float r = length(i.uv);
                float d = Noise(i.uv * 2.3 + i.seed) * .55 + Noise(i.uv * 5.1 - i.seed) * .3 + Noise(i.uv * 11) * .15;
                float a = saturate((1 - r) * 1.7) * lerp(1, saturate(d * 2.2 - .45), _Detail) * i.tint.a;
                // A flat puff that cuts through the street would end in a hard line, so it fades out shortly before it touches something.
                if (_Soft > 0) a *= saturate((LinearEyeDepth(LoadCameraDepth(i.pos.xy), _ZBufferParams) - i.pos.w) / _Soft);
                float3 rgb = i.tint.rgb * _Glow * lerp(1, .6 + d * .8, _Detail);
                return float4(rgb * a, a * (1 - _Additive));
            }
            ENDHLSL
        }
    }
}
