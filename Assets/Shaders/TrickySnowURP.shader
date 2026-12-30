Shader "TrickyLines/TrickySnowURP"
{
    Properties
    {
        _BaseColor ("Snow Albedo", Color) = (0.93, 0.96, 1.0, 1)
        _ShadowTint ("Shadow Tint", Color) = (0.40, 0.56, 0.78, 1)
        _GlacierTint ("Glacier Ice Tint", Color) = (0.72, 0.90, 1.0, 1)
        _RimColor ("Rim Color", Color) = (0.82, 0.93, 1.0, 1)
        _RimPower ("Rim Power", Range(0.5, 8)) = 3.2
        _SparkleIntensity ("Sparkle Intensity", Range(0, 4)) = 1.05
        _SparkleScale ("Sparkle Scale", Range(8, 180)) = 72
        _DetailStrength ("Slope Detail", Range(0, 1)) = 0.42
        _Smoothness ("Smoothness", Range(0, 1)) = 0.46
        _CorduroyStrength ("Corduroy Strength", Range(0, 1)) = 0.42
        _CorduroyScale ("Corduroy Scale", Range(1, 24)) = 6.5
        _Markings ("Course Markings", Range(0, 1)) = 1
        _CourseHalfWidth ("Course Half Width", Float) = 24
        _LineColorA ("Cyan Line", Color) = (0.04, 0.84, 0.98, 1)
        _LineColorB ("Orange Line", Color) = (0.98, 0.46, 0.06, 1)
        _KickerX ("Kicker X", Vector) = (10.2, -3.6, -23.7, 1.4)
        _KickerZ ("Kicker Z", Vector) = (190, 500, 700, 1500)
        _KickerX5 ("Kicker X 5", Float) = 9.8
        _KickerZ5 ("Kicker Z 5", Float) = 1760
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
                float4 _GlacierTint;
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
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float fogFactor : TEXCOORD2;
                float2 courseUV : TEXCOORD3;
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float SnowHeight(float2 xz, float powderMask)
            {
                float macro = ValueNoise(xz * float2(0.08, 0.05)) * 0.65
                            + ValueNoise(xz * float2(0.20, 0.13) + 7.3) * 0.35;
                float2 windUv = float2(xz.x * 0.30 + xz.y * 0.13, xz.y * 0.17 - xz.x * 0.08);
                float ripple = ValueNoise(windUv * 1.4) * 0.6 + ValueNoise(windUv * 3.0 + 4.1) * 0.4;
                float micro = ValueNoise(xz * 2.1 + 13.7);
                return macro * 0.58 + ripple * (0.26 + 0.52 * powderMask) + micro * 0.10;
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
                output.courseUV = input.uv;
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
                float3 baseNormal = normalize(input.normalWS);
                float2 xz = input.positionWS.xz;
                float3 toCam = _WorldSpaceCameraPos - input.positionWS;
                float camDist = length(toCam);
                float3 viewDirWS = toCam / max(camDist, 0.0001);

                // courseUV.x holds signed normalized lateral distance [-1..1] along the curved mountain run
                // (for non-terrain meshes with _Markings == 0, powderMask defaults cleanly)
                float laneSigned = input.courseUV.x;
                float laneAbs = abs(laneSigned);
                float glacierTint = saturate(input.courseUV.y) * _Markings;

                float powderMask = _Markings > 0.5
                    ? smoothstep(0.76, 0.98, laneAbs)
                    : 0.5;
                float groomMask = (1.0 - powderMask) * _Markings;

                // Distance-faded procedural snow normals
                float detailFade = saturate(1.0 - (camDist - 25.0) / 95.0);
                float eps = 0.30;
                float hC = SnowHeight(xz, powderMask);
                float hX = SnowHeight(xz + float2(eps, 0.0), powderMask);
                float hZ = SnowHeight(xz + float2(0.0, eps), powderMask);
                float bumpAmp = lerp(0.30, 0.66, powderMask) * _DetailStrength * detailFade;
                float3 procPerturb = float3((hC - hX) / eps, 0.0, (hC - hZ) / eps) * bumpAmp;

                // Curved corduroy following laneSigned * _CourseHalfWidth
                float cordFade = saturate(1.0 - (camDist - 18.0) / 68.0);
                float cordCoord = (_Markings > 0.5 ? laneSigned * _CourseHalfWidth : xz.x);
                float cordPhase = cordCoord * _CorduroyScale + sin(xz.y * 0.065) * 0.25;
                float groove = cos(cordPhase);
                float grooveSlope = -sin(cordPhase);
                float cordStrength = _CorduroyStrength * groomMask * cordFade;
                float3 cordPerturb = float3(grooveSlope * 0.10 * cordStrength, 0.0, 0.0);

                float3 snowNormal = normalize(baseNormal + procPerturb + cordPerturb);

                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                float ndotl = saturate(dot(snowNormal, mainLight.direction));
                float rawNdotl = saturate(dot(baseNormal, mainLight.direction));
                float shadow = mainLight.shadowAttenuation;

                float valley = smoothstep(0.26, 0.78, hC);
                float cordShade = lerp(0.93, 1.02, groove * 0.5 + 0.5);
                float surfaceDetail = lerp(1.0, cordShade, cordStrength * 0.75);
                surfaceDetail *= lerp(0.94, 1.03, valley);

                float bermShade = lerp(1.0, 0.94, powderMask * 0.65);
                float3 baseAlb = lerp(_BaseColor.rgb, _BaseColor.rgb * _GlacierTint.rgb, glacierTint * 0.65);
                float3 albedo = baseAlb * surfaceDetail * bermShade;

                float3 directLight = mainLight.color * (ndotl * shadow * 0.94);
                float3 ambient = SampleSH(snowNormal) * 0.52;
                float litFactor = saturate(shadow * smoothstep(0.05, 0.52, rawNdotl));
                float3 shadowBounce = _ShadowTint.rgb * 0.68;
                float3 indirectLight = lerp(shadowBounce, ambient, litFactor);

                float3 color = albedo * (directLight + indirectLight);

                // Subtle icy glow bounce inside the Ice Cave floor
                color += float3(0.06, 0.24, 0.38) * max(0.0, glacierTint - 0.55) * 0.55;

                float3 halfDir = normalize(mainLight.direction + viewDirWS);
                float spec = pow(saturate(dot(snowNormal, halfDir)), lerp(28.0, 96.0, _Smoothness + glacierTint * 0.25));
                color += spec * mainLight.color * shadow * (0.16 + glacierTint * 0.12);

                float sparkleFade = saturate(1.0 - (camDist - 6.0) / 32.0);
                if (_SparkleIntensity > 0.01 && sparkleFade > 0.01)
                {
                    float2 spCell = floor(xz * _SparkleScale);
                    float2 spView = floor(viewDirWS.xz * 9.0);
                    float sparkleHash = Hash21(spCell + spView * 1.9);
                    float sparkleGate = smoothstep(0.976, 0.997, sparkleHash);
                    float sparkleSpec = pow(saturate(dot(viewDirWS, reflect(-mainLight.direction, baseNormal))), 14.0);
                    color += sparkleGate * (0.25 + sparkleSpec * 1.1) * _SparkleIntensity * sparkleFade * shadow * float3(1.0, 0.99, 0.96);
                }

                float fresnel = pow(1.0 - saturate(dot(snowNormal, viewDirWS)), _RimPower);
                color += _RimColor.rgb * fresnel * 0.14 * shadow;

                // Curved course boundary lines (cyan left, orange right) following the mountain S-curves & halfpipe lips!
                float edgeLine = saturate(1.0 - abs(laneAbs - 0.94) / 0.016) * _Markings;
                float side = step(0.0, laneSigned);
                float3 lineCol = lerp(_LineColorA.rgb, _LineColorB.rgb, side);
                color = lerp(color, lineCol * (0.82 + 0.30 * shadow), edgeLine * 0.88);

                // Kicker approach chevrons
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
                color = lerp(color, chevronCol * 0.98, saturate(chevron) * 0.86);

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
