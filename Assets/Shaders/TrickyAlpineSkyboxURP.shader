Shader "TrickyLines/TrickyAlpineSkyboxURP"
{
    Properties
    {
        _ZenithColor ("Zenith Color", Color) = (0.04, 0.21, 0.54, 1)
        _MidColor ("Sky Azure", Color) = (0.18, 0.48, 0.88, 1)
        _HorizonColor ("Horizon Color", Color) = (0.74, 0.87, 0.98, 1)
        _SunColor ("Sun Glow", Color) = (1.0, 0.91, 0.72, 1)
        _CloudColor ("Cloud Color", Color) = (0.95, 0.97, 1.0, 1)
        _SunDirection ("Sun Direction", Vector) = (-0.38, 0.59, 0.71, 0)
        _CloudCoverage ("Cloud Coverage", Range(0, 1)) = 0.62
        _CloudIntensity ("Cloud Intensity", Range(0, 2)) = 0.92
        _SunDiscPower ("Sun Disc Power", Range(32, 4000)) = 1600
        _SunGlow ("Sun Glare", Range(0, 3)) = 0.55
        _Exposure ("Exposure", Range(0.2, 3)) = 0.96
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

            float CloudFbm(float2 p)
            {
                float v = 0.0;
                v += Noise21(p) * 0.55;
                v += Noise21(p * 2.15 + 3.7) * 0.30;
                v += Noise21(p * 4.55 - 2.4) * 0.15;
                return v;
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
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

                // Crisp high-altitude gradient: luminous alpine horizon -> vibrant azure -> deep cobalt zenith
                float3 sky = lerp(_HorizonColor.rgb, _MidColor.rgb, smoothstep(0.0, 0.28, height));
                sky = lerp(sky, _ZenithColor.rgb, smoothstep(0.18, 0.85, height));
                sky = lerp(_HorizonColor.rgb * 0.92, sky, saturate(dir.y * 8.0 + 0.20));

                // Controlled sunlit horizon warmth (no white washout)
                float horizonBand = pow(saturate(1.0 - abs(dir.y) * 2.6), 2.5);
                sky += _SunColor.rgb * horizonBand * (0.08 + pow(sunDot, 2.2) * 0.26);

                // Sharp alpine sun disc + tight aureole halo
                float sunDisc = smoothstep(0.9982, 0.9994, sunDot);
                float sunCorona = pow(sunDot, 36.0) * 0.55;
                float sunGlare = pow(sunDot, 6.0) * (_SunGlow * 0.32);
                sky += _SunColor.rgb * (sunDisc * 3.2 + sunCorona + sunGlare);

                // High-altitude wispy alpine clouds with sunlit tops and cool shadow undersides
                float drift = _TimeParameters.x * 0.006;
                float2 cloudUv = dir.xz / max(0.18, dir.y + 0.34);
                float cMain = CloudFbm(cloudUv * float2(1.15, 1.65) + float2(drift, drift * 0.35));
                float cLit = CloudFbm(cloudUv * float2(1.15, 1.65) + float2(drift, drift * 0.35) + sunDir.xz * 0.08);
                float cloud = smoothstep(0.92 - _CloudCoverage * 0.58, 0.92 - _CloudCoverage * 0.58 + 0.28, cMain);
                cloud *= smoothstep(0.02, 0.20, dir.y) * (1.0 - smoothstep(0.68, 0.95, dir.y) * 0.5);

                float cloudShade = saturate((cLit - cMain) * 2.6 + 0.65);
                float3 cloudShadowCol = float3(0.62, 0.75, 0.90);
                float3 cloudLitCol = lerp(_CloudColor.rgb, _SunColor.rgb, pow(sunDot, 3.0) * 0.45);
                float3 cloudCol = lerp(cloudShadowCol, cloudLitCol, cloudShade);
                sky = lerp(sky, cloudCol, cloud * _CloudIntensity);

                sky *= _Exposure;
                return half4(sky, 1);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
