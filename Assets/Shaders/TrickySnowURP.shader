Shader "TrickyLines/TrickySnowURP"
{
    Properties
    {
        _BaseColor ("Snow Albedo", Color) = (0.95, 0.98, 1.0, 1)
        _ShadowTint ("Shadow Tint", Color) = (0.55, 0.74, 0.98, 1)
        _RimColor ("Rim Color", Color) = (0.70, 0.90, 1.0, 1)
        _RimPower ("Rim Power", Range(0.5, 8)) = 3.0
        _SparkleIntensity ("Sparkle Intensity", Range(0, 4)) = 1.6
        _SparkleScale ("Sparkle Scale", Range(8, 180)) = 84
        _DetailStrength ("Slope Detail", Range(0, 1)) = 0.32
        _Smoothness ("Smoothness", Range(0, 1)) = 0.48
        _CorduroyStrength ("Corduroy Strength", Range(0, 1)) = 0.22
        _CorduroyScale ("Corduroy Scale", Range(1, 24)) = 6.5
        _Markings ("Course Markings", Range(0, 1)) = 1
        _CourseHalfWidth ("Course Half Width", Float) = 24
        _LineColorA ("Cyan Line", Color) = (0.05, 0.92, 1, 1)
        _LineColorB ("Orange Line", Color) = (1, 0.48, 0.06, 1)
        _KickerX ("Kicker X", Vector) = (0, -8, 7, 0)
        _KickerZ ("Kicker Z", Vector) = (200, 420, 640, 860)
        _KickerX5 ("Kicker X 5", Float) = -3
        _KickerZ5 ("Kicker Z 5", Float) = 1060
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
                float _CorduroyStrength;
                float _CorduroyScale;
                float _Markings;
                float _CourseHalfWidth;
                float4 _LineColorA;
                float4 _LineColorB;
                float4 _KickerX;
                float4 _KickerZ;
                float _KickerX5;
                float _KickerZ5;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float fogFactor : TEXCOORD2;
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
                output.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return output;
            }

            float ChevronMask(float3 posWS, float kx, float kz)
            {
                float dz = kz - posWS.z;
                float along = saturate(1.0 - abs(dz - 9.0) / 7.5);
                float dx = posWS.x - kx;
                float lateral = saturate(1.0 - abs(dx) / 7.2);
                float v = dz + abs(dx) * 0.72;
                float stripe = abs(frac(v * 0.20) - 0.5);
                float band = saturate(1.0 - stripe * 8.0);
                float window = step(2.2, dz) * step(dz, 16.5);
                return band * along * lateral * window;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 normalWS = normalize(input.normalWS);
                float groove = cos(input.positionWS.x * _CorduroyScale);
                float3 groomNormal = normalize(normalWS + float3(groove, 0.0, 0.0) * (0.09 * _CorduroyStrength));
                float3 viewDirWS = GetWorldSpaceNormalizeViewDir(input.positionWS);

                // Per-pixel shadow coords. The run is one huge quad, so a vertex-interpolated
                // cascade coordinate would smear tree shadows across the whole slope.
                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                float ndotl = saturate(dot(groomNormal, mainLight.direction));
                float shadow = mainLight.shadowAttenuation;
                float3 ambient = SampleSH(normalWS);

                float cord = lerp(0.90, 1.0, groove * 0.5 + 0.5);
                float grain = Hash21(floor(input.positionWS.xz * 14.0));
                float detail = lerp(1.0, cord, _CorduroyStrength);
                detail *= lerp(1.0, 0.94 + grain * 0.10, _DetailStrength);

                float3 albedo = _BaseColor.rgb * detail;
                float3 color = albedo * (mainLight.color * ndotl * shadow + ambient);

                float shadowMask = saturate(1.0 - shadow * max(ndotl, 0.15));
                color = lerp(color, color * _ShadowTint.rgb, shadowMask * 0.62);

                float3 halfDir = normalize(mainLight.direction + viewDirWS);
                float spec = pow(saturate(dot(groomNormal, halfDir)), lerp(16.0, 72.0, _Smoothness));
                color += spec * mainLight.color * shadow * 0.22;

                float sparkleCell = Hash21(floor(input.positionWS.xz * _SparkleScale) + floor(viewDirWS.xz * 10.0));
                float sparkleGate = smoothstep(0.955, 0.992, sparkleCell);
                float sparkleView = pow(saturate(dot(viewDirWS, reflect(-mainLight.direction, groomNormal))), 36.0);
                color += sparkleGate * sparkleView * _SparkleIntensity * float3(0.92, 0.97, 1.0);

                float fresnel = pow(1.0 - saturate(dot(normalWS, viewDirWS)), _RimPower);
                color += _RimColor.rgb * fresnel * 0.28 * shadow;

                float edge = _CourseHalfWidth - abs(input.positionWS.x);
                float edgeLine = saturate(1.0 - abs(edge - 1.15) / 0.22) * _Markings;
                float side = step(0.0, input.positionWS.x);
                float3 lineCol = lerp(_LineColorA.rgb, _LineColorB.rgb, side);
                color = lerp(color, lineCol * 1.25, edgeLine * 0.94);

                float c0 = ChevronMask(input.positionWS, _KickerX.x, _KickerZ.x);
                float c1 = ChevronMask(input.positionWS, _KickerX.y, _KickerZ.y);
                float c2 = ChevronMask(input.positionWS, _KickerX.z, _KickerZ.z);
                float c3 = ChevronMask(input.positionWS, _KickerX.w, _KickerZ.w);
                float c4 = ChevronMask(input.positionWS, _KickerX5, _KickerZ5);
                float chevron = max(max(max(c0, c1), max(c2, c3)), c4) * _Markings;
                float3 chevronCol = _LineColorB.rgb;
                chevronCol = lerp(chevronCol, _LineColorA.rgb, step(0.01, c1));
                chevronCol = lerp(chevronCol, _LineColorB.rgb, step(0.01, c2));
                chevronCol = lerp(chevronCol, _LineColorA.rgb, step(0.01, c3));
                color = lerp(color, chevronCol * 1.3, saturate(chevron) * 0.9);

                color = MixFog(color, input.fogFactor);
                return half4(color, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonMaterial.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct ShadowAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct ShadowVaryings
            {
                float4 positionCS : SV_POSITION;
            };

            ShadowVaryings ShadowPassVertex(ShadowAttributes input)
            {
                ShadowVaryings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                float3 lightDirectionWS = _LightDirection;
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                lightDirectionWS = normalize(_LightPosition - positionWS);
                #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
                #if UNITY_REVERSED_Z
                positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                output.positionCS = positionCS;
                return output;
            }

            half4 ShadowPassFragment(ShadowVaryings input) : SV_TARGET
            {
                return 0;
            }
            ENDHLSL
        }
    }

    FallBack "Universal Render Pipeline/Lit"
}
