Shader "TrickyLines/TrickySnowURP"
{
    Properties
    {
        _BaseColor ("Snow Tint", Color) = (0.95, 0.97, 1.0, 1)
        _SnowPackedAlbedo ("Packed Snow Albedo", 2D) = "white" {}
        _SnowPackedNormal ("Packed Snow Normal", 2D) = "bump" {}
        _SnowPowderAlbedo ("Powder Snow Albedo", 2D) = "white" {}
        _SnowPowderNormal ("Powder Snow Normal", 2D) = "bump" {}
        _IceAlbedo ("Glacier Ice Albedo", 2D) = "white" {}
        _IceNormal ("Glacier Ice Normal", 2D) = "bump" {}
        _RockAlbedo ("Alpine Rock Albedo", 2D) = "gray" {}
        _RockNormal ("Alpine Rock Normal", 2D) = "bump" {}
        _ScatterColor ("Subsurface Shadow Tint", Color) = (0.42, 0.64, 0.92, 1)
        _ScatterStrength ("Subsurface Strength", Range(0, 0.6)) = 0.24
        _SparkleIntensity ("Sun Sparkle Intensity", Range(0, 3)) = 0.95
        _PackedSmoothness ("Packed Snow Smoothness", Range(0, 1)) = 0.44
        _PowderSmoothness ("Powder Snow Smoothness", Range(0, 1)) = 0.22
        _IceSmoothness ("Glacier Ice Smoothness", Range(0, 1)) = 0.78
        _RockSmoothness ("Rock Smoothness", Range(0, 1)) = 0.26
        _RockSlopeStart ("Rock Slope Start Deg", Range(20, 75)) = 40.0
        _RockSlopeEnd ("Rock Slope End Deg", Range(25, 85)) = 56.0
        _ForceRock ("Force Rock Surface", Range(0, 1)) = 0.0
        _SnowOnRock ("Snow On Upward Rock", Range(0, 1)) = 0.72
        _ShowCourseMarkings ("Show Course Markings", Range(0, 1)) = 1.0
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_SnowPackedAlbedo); SAMPLER(sampler_SnowPackedAlbedo);
            TEXTURE2D(_SnowPackedNormal); SAMPLER(sampler_SnowPackedNormal);
            TEXTURE2D(_SnowPowderAlbedo); SAMPLER(sampler_SnowPowderAlbedo);
            TEXTURE2D(_SnowPowderNormal); SAMPLER(sampler_SnowPowderNormal);
            TEXTURE2D(_IceAlbedo);        SAMPLER(sampler_IceAlbedo);
            TEXTURE2D(_IceNormal);        SAMPLER(sampler_IceNormal);
            TEXTURE2D(_RockAlbedo);       SAMPLER(sampler_RockAlbedo);
            TEXTURE2D(_RockNormal);       SAMPLER(sampler_RockNormal);

            TEXTURE2D(_SnowTrailTex); SAMPLER(sampler_SnowTrailTex);
            float4 _SnowTrailCenter;
            float  _SnowTrailSize;

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _ScatterColor;
                half _ScatterStrength;
                half _SparkleIntensity;
                half _PackedSmoothness;
                half _PowderSmoothness;
                half _IceSmoothness;
                half _RockSmoothness;
                half _RockSlopeStart;
                half _RockSlopeEnd;
                half _ForceRock;
                half _SnowOnRock;
                half _ShowCourseMarkings;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
                float  fogFactor  : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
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
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1, 0));
                float c = Hash21(i + float2(0, 1));
                float d = Hash21(i + float2(1, 1));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            half3 SampleTriplanarAlbedo(TEXTURE2D_PARAM(tex, samp), float3 posWS, float3 nWS, float scale)
            {
                float3 w = pow(abs(nWS), 4.0);
                w /= max(w.x + w.y + w.z, 1e-4);
                half3 cx = SAMPLE_TEXTURE2D(tex, samp, posWS.zy * scale).rgb;
                half3 cy = SAMPLE_TEXTURE2D(tex, samp, posWS.xz * scale).rgb;
                half3 cz = SAMPLE_TEXTURE2D(tex, samp, posWS.xy * scale).rgb;
                return cx * w.x + cy * w.y + cz * w.z;
            }

            half3 SampleDetailNormalXZ(TEXTURE2D_PARAM(tex, samp), float2 xz, float scale)
            {
                float2 uv1 = xz * scale;
                float2 uv2 = mul(float2x2(0.8, -0.6, 0.6, 0.8), xz * (scale * 0.37));
                half3 n1 = UnpackNormal(SAMPLE_TEXTURE2D(tex, samp, uv1));
                half3 n2 = UnpackNormal(SAMPLE_TEXTURE2D(tex, samp, uv2));
                return normalize(half3(n1.xy + n2.xy * 0.65, n1.z * n2.z));
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS);
                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = normalize(normInputs.normalWS);
                OUT.uv = IN.uv;
                OUT.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                float3 posWS = IN.positionWS;
                float3 geomN = normalize(IN.normalWS);
                float3 viewDirWS = normalize(GetWorldSpaceViewDir(posWS));
                float camDist = length(_WorldSpaceCameraPos - posWS);
                float detailFade = 1.0 - smoothstep(18.0, 95.0, camDist);

                // Macro alpine wind-drift variation (eliminates any visible tiling!)
                float macroA = ValueNoise(posWS.xz * 0.015);
                float macroB = ValueNoise(posWS.xz * 0.052 + 17.3);
                float macro = macroA * 0.65 + macroB * 0.35;

                // Groomed corridor vs off-piste powder
                float laneDist = abs(IN.uv.x);
                float powderMask = smoothstep(0.68, 0.92, laneDist + (macro - 0.5) * 0.16);

                // Dual-scale photographic snow sampling
                float2 uvA = posWS.xz * 0.11;
                float2 uvB = mul(float2x2(0.8, -0.6, 0.6, 0.8), posWS.xz * 0.041);
                half3 packedCol = lerp(
                    SAMPLE_TEXTURE2D(_SnowPackedAlbedo, sampler_SnowPackedAlbedo, uvA).rgb,
                    SAMPLE_TEXTURE2D(_SnowPackedAlbedo, sampler_SnowPackedAlbedo, uvB).rgb,
                    0.45);
                half3 powderCol = lerp(
                    SAMPLE_TEXTURE2D(_SnowPowderAlbedo, sampler_SnowPowderAlbedo, uvA * 0.85).rgb,
                    SAMPLE_TEXTURE2D(_SnowPowderAlbedo, sampler_SnowPowderAlbedo, uvB * 0.9).rgb,
                    0.45);

                // Lift toward clean linear sunlit snow (~0.78..0.86) while retaining real photographic micro-texture
                half3 snowAlbedo = lerp(packedCol, powderCol, powderMask);
                snowAlbedo = lerp(half3(0.56, 0.61, 0.69), snowAlbedo * 0.78, 0.80) * _BaseColor.rgb;
                snowAlbedo *= (0.90 + 0.16 * macro);

                half3 packedN = SampleDetailNormalXZ(TEXTURE2D_ARGS(_SnowPackedNormal, sampler_SnowPackedNormal), posWS.xz, 0.12);
                half3 powderN = SampleDetailNormalXZ(TEXTURE2D_ARGS(_SnowPowderNormal, sampler_SnowPowderNormal), posWS.xz, 0.10);
                half3 snowDetailN = normalize(lerp(packedN, powderN, powderMask));

                // Subtle groomed corduroy normal ripple inside playable lane
                float corduroy = sin(IN.uv.x * 360.0) * (1.0 - powderMask) * 0.048 * detailFade;
                float driftX = (ValueNoise(posWS.xz * 0.055 + float2(0.2, 0)) - ValueNoise(posWS.xz * 0.055 - float2(0.2, 0))) * 0.95;
                float driftZ = (ValueNoise(posWS.xz * 0.055 + float2(0, 0.2)) - ValueNoise(posWS.xz * 0.055 - float2(0, 0.2))) * 0.95;
                // Large-scale tonal patches, sastrugi wind ripples & real-time board carve trail
                float patchMacro = ValueNoise(posWS.xz * 0.022 + float2(7.3, 19.1));
                float sastrugiX = sin(posWS.x * 0.55 + ValueNoise(posWS.xz * 0.13) * 5.0) * 0.075 * detailFade;
                float sastrugiZ = cos(posWS.z * 0.32 + ValueNoise(posWS.xz * 0.10) * 4.5) * 0.028 * detailFade;

                float trailDepth = 0.0;
                float trailBerm = 0.0;
                float2 trailGrad = float2(0.0, 0.0);
                if (_SnowTrailSize > 1.0 && _ForceRock < 0.5)
                {
                    float2 tUV = (posWS.xz - _SnowTrailCenter.xy) / _SnowTrailSize + 0.5;
                    if (tUV.x > 0.02 && tUV.x < 0.98 && tUV.y > 0.02 && tUV.y < 0.98)
                    {
                        float2 texel = float2(1.0 / 256.0, 1.0 / 256.0);
                        half2 tC = SAMPLE_TEXTURE2D_LOD(_SnowTrailTex, sampler_SnowTrailTex, tUV, 0).rg;
                        half  tL = SAMPLE_TEXTURE2D_LOD(_SnowTrailTex, sampler_SnowTrailTex, tUV - float2(texel.x, 0), 0).r;
                        half  tR = SAMPLE_TEXTURE2D_LOD(_SnowTrailTex, sampler_SnowTrailTex, tUV + float2(texel.x, 0), 0).r;
                        half  tD = SAMPLE_TEXTURE2D_LOD(_SnowTrailTex, sampler_SnowTrailTex, tUV - float2(0, texel.y), 0).r;
                        half  tU = SAMPLE_TEXTURE2D_LOD(_SnowTrailTex, sampler_SnowTrailTex, tUV + float2(0, texel.y), 0).r;
                        trailDepth = tC.r;
                        trailBerm = tC.g;
                        trailGrad = float2(tL - tR, tD - tU) * 1.65;
                    }
                }
                snowDetailN.x += corduroy + driftX + sastrugiX + trailGrad.x;
                snowDetailN.y += driftZ + sastrugiZ + trailGrad.y;

                // Glacial ice factor (summit patches / cave floor)
                float iceMask = saturate((IN.uv.y - 0.30) * 1.45) * (1.0 - _ForceRock);
                half3 iceCol = SAMPLE_TEXTURE2D(_IceAlbedo, sampler_IceAlbedo, posWS.xz * 0.09).rgb;
                half3 iceN = SampleDetailNormalXZ(TEXTURE2D_ARGS(_IceNormal, sampler_IceNormal), posWS.xz, 0.11);

                // Large-scale snow tonal variation (cool shadowed hollows vs sunlit wind-packed crust)
                half3 patchTint = lerp(half3(0.80, 0.87, 0.97), half3(1.02, 1.01, 0.98), patchMacro);
                half3 variedSnow = snowAlbedo * patchTint;
                // Carved board trench cool blue-grey shadow + bright rim berm
                variedSnow = lerp(variedSnow, variedSnow * half3(0.72, 0.82, 0.96), saturate(trailDepth * 0.92));
                variedSnow = lerp(variedSnow, variedSnow * 1.07, saturate(trailBerm * 0.45));
                half3 albedo = lerp(variedSnow, iceCol * half3(0.76, 0.90, 1.0), iceMask * 0.72);
                half3 detailN = normalize(lerp(snowDetailN, iceN, iceMask));
                half smoothness = saturate(lerp(lerp(_PackedSmoothness, _PowderSmoothness, powderMask), _IceSmoothness, iceMask) + smoothstep(0.54, 0.88, patchMacro) * 0.16 - trailDepth * 0.18);

                // Steep alpine granite rock blending (masked OFF inside Halfpipe z=950..1450 and groomed lane!)
                float slopeDeg = degrees(acos(saturate(geomN.y)));
                float inHalfpipe = step(940.0, posWS.z) * step(posWS.z, 1465.0) * (1.0 - smoothstep(0.95, 1.15, laneDist));
                float rockMask = smoothstep(_RockSlopeStart, _RockSlopeEnd, slopeDeg + (macro - 0.5) * 10.0) * (1.0 - inHalfpipe);
                rockMask = max(rockMask, _ForceRock);

                if (rockMask > 0.01)
                {
                    half3 rockCol = SampleTriplanarAlbedo(TEXTURE2D_ARGS(_RockAlbedo, sampler_RockAlbedo), posWS, geomN, 0.065);
                    // Snow settling naturally on upward-facing rock ledges!
                    float ledgeSnow = smoothstep(0.40, 0.74, geomN.y + (macro - 0.5) * 0.30) * _SnowOnRock;
                    half3 snowyRock = lerp(rockCol * 0.86, snowAlbedo * 1.05, ledgeSnow);
                    albedo = lerp(albedo, snowyRock, rockMask);
                    smoothness = lerp(smoothness, lerp(_RockSmoothness, _PowderSmoothness, ledgeSnow), rockMask);
                }

                // Subtle painted-snow boundary lines on main course so racing line stays readable without neon look
                if (_ShowCourseMarkings > 0.5 && _ForceRock < 0.5)
                {
                    float edgeLine = smoothstep(0.032, 0.008, abs(laneDist - 0.80));
                    half3 lineTint = (IN.uv.x < 0.0) ? half3(0.46, 0.74, 0.90) : half3(0.88, 0.58, 0.36);
                    albedo = lerp(albedo, lineTint, edgeLine * 0.14);
                }

                // Perturb geometric normal with detail normal (faded smoothly with distance to prevent shimmer)
                float3 tangent = normalize(cross(abs(geomN.y) < 0.99 ? float3(0,1,0) : float3(1,0,0), geomN));
                float3 bitangent = cross(geomN, tangent);
                float3 normalWS = normalize(geomN + (tangent * detailN.x + bitangent * detailN.y) * (0.95 * lerp(0.32, 1.0, detailFade)));

                // Full URP PBR lighting
                InputData inputData = (InputData)0;
                inputData.positionWS = posWS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = viewDirWS;
                inputData.shadowCoord = TransformWorldToShadowCoord(posWS);
                inputData.fogCoord = IN.fogFactor;
                inputData.bakedGI = SampleSH(normalWS);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(IN.positionCS);

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = albedo;
                surfaceData.metallic = 0.0;
                surfaceData.smoothness = smoothness * lerp(0.80, 1.0, detailFade);
                surfaceData.occlusion = lerp(0.84, 1.0, macro);
                surfaceData.alpha = 1.0;

                half4 col = UniversalFragmentPBR(inputData, surfaceData);

                // Subsurface alpine blue-shadow scatter + crisp sunlit snow crystal sparkle
                Light mainLight = GetMainLight(inputData.shadowCoord);
                float ndl = dot(normalWS, mainLight.direction);
                float shadowAtten = mainLight.shadowAttenuation;
                float wrap = saturate((ndl + 0.38) / 1.38) - saturate(ndl);
                half3 sss = _ScatterColor.rgb * (wrap * _ScatterStrength + (1.0 - shadowAtten) * 0.08) * albedo * (1.0 - rockMask);
                col.rgb += sss;

                // Pinpoint circular micro-crystal snow glints in direct sunlight (zero square blocks!)
                if (detailFade > 0.05 && rockMask < 0.5)
                {
                    float2 spUV = posWS.xz * 68.0;
                    float2 cell = floor(spUV);
                    float2 local = frac(spUV) - 0.5;
                    float circle = smoothstep(0.42, 0.08, length(local));
                    float rnd = Hash21(cell);
                    float3 microN = normalize(normalWS + float3(Hash21(cell + 3.1) - 0.5, 0.25, Hash21(cell + 7.7) - 0.5) * 0.65);
                    float3 halfVec = normalize(mainLight.direction + viewDirWS);
                    float glint = pow(saturate(dot(microN, halfVec)), 140.0) * step(0.88, rnd) * circle;
                    col.rgb += mainLight.color * (glint * _SparkleIntensity * saturate(ndl) * shadowAtten * detailFade * 1.25);
                }

                col.rgb = MixFog(col.rgb, IN.fogFactor);
                return col;
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R
            HLSLPROGRAM
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            ENDHLSL
        }
    }
    Fallback "Universal Render Pipeline/Lit"
}
