Shader "TrickyLines/TrickyAlpineSkyboxURP"
{
    Properties
    {
        _ZenithColor ("Zenith Color", Color) = (0.03, 0.04, 0.14, 1)
        _MidColor ("Mid Sky Color", Color) = (0.08, 0.10, 0.28, 1)
        _HorizonColor ("Horizon / Fog Color", Color) = (0.16, 0.22, 0.42, 1)
        _HorizonGlow ("Frost Horizon Glow", Color) = (0.55, 0.82, 1.0, 1)
        _AuroraCyan ("Aurora Cyan", Color) = (0.12, 0.95, 1.0, 1)
        _AuroraMagenta ("Aurora Magenta", Color) = (0.95, 0.22, 0.78, 1)
        _StarColor ("Star Color", Color) = (0.92, 0.96, 1.0, 1)
        _AuroraIntensity ("Aurora Intensity", Range(0, 3)) = 1.35
        _StarIntensity ("Star Intensity", Range(0, 3)) = 1.15
        _HorizonGlowStrength ("Horizon Glow Strength", Range(0, 3)) = 1.25
        _AuroraSpeed ("Aurora Speed", Range(0, 2)) = 0.18
        _Exposure ("Exposure", Range(0.2, 3)) = 1.05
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
                float4 _HorizonGlow;
                float4 _AuroraCyan;
                float4 _AuroraMagenta;
                float4 _StarColor;
                float _AuroraIntensity;
                float _StarIntensity;
                float _HorizonGlowStrength;
                float _AuroraSpeed;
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
                float y = dir.y;
                float horizon = saturate(1.0 - abs(y) * 1.55);
                float zenithMask = saturate(y);

                float3 sky = lerp(_HorizonColor.rgb, _MidColor.rgb, saturate(y * 1.35 + 0.15));
                sky = lerp(sky, _ZenithColor.rgb, pow(zenithMask, 1.15));

                float frost = pow(horizon, 2.4) * _HorizonGlowStrength;
                sky += _HorizonGlow.rgb * frost * 0.55;
                sky = lerp(sky, _HorizonColor.rgb, pow(horizon, 3.2) * 0.72);

                // _TimeParameters is the SRP clock. Built-in _Time is not always declared for Metal.
                float t = _TimeParameters.x * _AuroraSpeed;
                // atan2(0, 0) is NaN on Metal when the view looks straight up the zenith.
                float azimuthDenom = abs(dir.z) + abs(dir.x) < 1e-4 ? 1.0 : dir.z;
                float azimuth = atan2(dir.x, azimuthDenom);
                float ribbonA = sin(azimuth * 2.4 + y * 6.5 + t * 1.7);
                float ribbonB = sin(azimuth * 3.6 - y * 4.2 - t * 1.15 + 1.7);
                float band = saturate(y * 1.8 - 0.08) * saturate(1.15 - y);
                float auroraMask = saturate(ribbonA * 0.55 + ribbonB * 0.45);
                auroraMask = pow(auroraMask, 2.6) * band;
                float auroraWarp = Noise21(float2(azimuth * 1.8 + t, y * 5.0));
                auroraMask *= 0.55 + auroraWarp * 0.7;

                float3 auroraCol = lerp(_AuroraCyan.rgb, _AuroraMagenta.rgb, saturate(ribbonB * 0.5 + 0.5));
                sky += auroraCol * auroraMask * _AuroraIntensity;

                float2 starUv = float2(azimuth * 18.0, y * 28.0);
                float2 starCell = floor(starUv);
                float starHash = Hash21(starCell);
                float2 starLocal = frac(starUv) - 0.5;
                float starDist = length(starLocal);
                float starCore = saturate(1.0 - starDist * 7.5);
                float starGate = step(0.972, starHash);
                float twinkle = 0.55 + 0.45 * sin(_TimeParameters.x * (2.0 + starHash * 6.0) + starHash * 20.0);
                float starMask = starGate * starCore * saturate(y * 2.4) * twinkle;
                sky += _StarColor.rgb * starMask * _StarIntensity;

                sky *= _Exposure;
                return half4(sky, 1);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
