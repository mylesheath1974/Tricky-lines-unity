Shader "TrickyLines/TrickySnowURP"
{
    Properties
    {
        _BaseColor ("Snow Albedo", Color) = (0.93, 0.97, 1.0, 1)
        _ShadowTint ("Shadow Tint", Color) = (0.42, 0.62, 0.92, 1)
        _RimColor ("Rim Color", Color) = (0.55, 0.88, 1.0, 1)
        _RimPower ("Rim Power", Range(0.5, 8)) = 3.2
        _SparkleIntensity ("Sparkle Intensity", Range(0, 4)) = 1.35
        _SparkleScale ("Sparkle Scale", Range(8, 180)) = 72
        _DetailStrength ("Slope Detail", Range(0, 1)) = 0.28
        _Smoothness ("Smoothness", Range(0, 1)) = 0.42
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float4 _ShadowTint;
                float4 _RimColor;
                float _RimPower;
                float _SparkleIntensity;
                float _SparkleScale;
                float _DetailStrength;
                float _Smoothness;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float fogFactor : TEXCOORD3;
                float4 shadowCoord : TEXCOORD4;
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs nrmInputs = GetVertexNormalInputs(input.normalOS);
                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.normalWS = nrmInputs.normalWS;
                output.uv = input.uv;
                output.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                output.shadowCoord = TransformWorldToShadowCoord(posInputs.positionWS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 normalWS = normalize(input.normalWS);
                float3 viewDirWS = GetWorldSpaceNormalizeViewDir(input.positionWS);

                Light mainLight = GetMainLight(input.shadowCoord);
                float ndotl = saturate(dot(normalWS, mainLight.direction));
                float wrap = saturate(ndotl * 0.65 + 0.35);
                float shadow = mainLight.shadowAttenuation;

                float slopeMask = saturate(1.0 - normalWS.y);
                float track = sin(input.positionWS.z * 0.085) * 0.5 + 0.5;
                float grain = Hash21(floor(input.positionWS.xz * 18.0));
                float detail = lerp(1.0, 0.86 + grain * 0.22 + track * 0.08, _DetailStrength);
                detail *= lerp(1.0, 0.92, slopeMask);

                float3 albedo = _BaseColor.rgb * detail;
                float3 lit = albedo * (mainLight.color * wrap * shadow + 0.22);
                float3 shadowed = lerp(_ShadowTint.rgb * albedo, lit, wrap);
                float3 color = lerp(shadowed, lit, shadow);

                float3 halfDir = normalize(mainLight.direction + viewDirWS);
                float spec = pow(saturate(dot(normalWS, halfDir)), lerp(12.0, 64.0, _Smoothness));
                color += spec * mainLight.color * shadow * 0.18;

                float sparkleCell = Hash21(floor(input.positionWS.xz * _SparkleScale) + floor(viewDirWS.xz * 12.0));
                float sparkleGate = step(0.978, sparkleCell);
                float sparkleView = pow(saturate(dot(viewDirWS, reflect(-mainLight.direction, normalWS))), 48.0);
                float sparkle = sparkleGate * sparkleView * _SparkleIntensity;
                color += sparkle * float3(0.85, 0.95, 1.0);

                float fresnel = pow(1.0 - saturate(dot(normalWS, viewDirWS)), _RimPower);
                color += _RimColor.rgb * fresnel * 0.45;

                color = MixFog(color, input.fogFactor);
                return half4(color, 1);
            }
            ENDHLSL
        }
    }

    FallBack "Universal Render Pipeline/Lit"
}
