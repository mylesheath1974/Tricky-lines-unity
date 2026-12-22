Shader "TrickyLines/TrickyAlpineSkyboxURP"
{
    Properties
    {
        _ZenithColor ("Zenith Color", Color) = (0.07843, 0.39216, 0.82353, 1)
        _MidColor ("Sky Cyan", Color) = (0.38824, 0.72157, 1, 1)
        _HorizonColor ("Horizon Color", Color) = (0.86667, 0.94902, 1, 1)
        _SunColor ("Sun Glow", Color) = (1, 0.90980, 0.70980, 1)
        _CloudColor ("Cloud Color", Color) = (0.96, 0.98, 1, 1)
        _SunDirection ("Sun Direction", Vector) = (-0.20, 0.64, 0.74, 0)
        _CloudCoverage ("Cloud Coverage", Range(0, 1)) = 0.46
        _CloudIntensity ("Cloud Intensity", Range(0, 2)) = 0.85
        _SunDiscPower ("Sun Disc Power", Range(32, 4000)) = 900
        _SunGlow ("Sun Glare", Range(0, 3)) = 1.15
        _Exposure ("Exposure", Range(0.2, 3)) = 1.08
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Background"
            "RenderType" = "Background"
            "PreviewType" = "Skybox"
            "RenderPipeline" = "UniversalPipeline"
        }

        Cull Off
        ZWrite Off
        ZTest LEqual

        Pass
        {
            Name "AlpineSkybox"
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _ZenithColor;
                float4 _MidColor;
                float4 _HorizonColor;
                float4 _SunColor;
                float4 _CloudColor;
                float4 _SunDirection;
                float _CloudCoverage;
                float _CloudIntensity;
                float _SunDiscPower;
                float _SunGlow;
                float _Exposure;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 viewDir : TEXCOORD0;
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float Noise21(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1, 0));
                float c = Hash21(i + float2(0, 1));
                float d = Hash21(i + float2(1, 1));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                // Metal + URP reversed-Z clips a skybox that is not pinned to the far plane.
#if defined(UNITY_REVERSED_Z)
                output.positionCS.z = 1.0e-4 * output.positionCS.w;
#else
                output.positionCS.z = output.positionCS.w - 1.0e-4;
#endif
                output.viewDir = input.positionOS.xyz;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 dir = normalize(input.viewDir);
                float3 sunDir = normalize(_SunDirection.xyz);
                float sunDot = saturate(dot(dir, sunDir));
                float height = saturate(dir.y);

                float3 sky = lerp(_HorizonColor.rgb, _MidColor.rgb, smoothstep(0.0, 0.32, height));
                sky = lerp(sky, _ZenithColor.rgb, smoothstep(0.16, 0.88, height));
                // Keep the bowl below the horizon the same ice-bright color as the haze.
                sky = lerp(_HorizonColor.rgb, sky, saturate(dir.y * 10.0 + 0.15));

                float horizon = pow(saturate(1.0 - abs(dir.y) * 2.35), 2.2);
                sky += _SunColor.rgb * horizon * (0.18 + pow(sunDot, 1.35) * 0.55);

                float sunDisc = pow(sunDot, _SunDiscPower);
                float sunGlare = pow(sunDot, 7.0) * _SunGlow;
                sky += _SunColor.rgb * (sunDisc * 6.0 + sunGlare);

                // _TimeParameters is the SRP clock. Built-in _Time is not always declared for Metal.
                float drift = _TimeParameters.x * 0.008;
                float2 cloudUv = dir.xz / max(0.22, dir.y + 0.42);
                float n1 = Noise21(cloudUv * 1.7 + drift);
                float n2 = Noise21(cloudUv * 3.6 - drift * 1.4 + 4.2);
                float cloud = saturate(n1 * 0.65 + n2 * 0.5 - (1.05 - _CloudCoverage));
                cloud *= smoothstep(0.02, 0.22, dir.y);
                float3 cloudCol = lerp(_CloudColor.rgb, _SunColor.rgb, pow(sunDot, 2.2) * 0.55);
                sky = lerp(sky, cloudCol, cloud * _CloudIntensity);

                sky *= _Exposure;
                return half4(sky, 1);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
