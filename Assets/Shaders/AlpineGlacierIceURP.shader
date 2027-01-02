Shader "AlpineShred/AlpineGlacierIceURP"
{
    Properties
    {
        _BaseMap ("Glacier Ice Albedo", 2D) = "white" {}
        _BumpMap ("Glacier Ice Normal", 2D) = "bump" {}
        _BaseColor ("Ice Surface Tint", Color) = (0.72, 0.90, 0.98, 1)
        _ScatterColor ("Subsurface Turquoise Glow", Color) = (0.28, 0.72, 0.92, 1)
        _ScatterIntensity ("Subsurface Intensity", Range(0, 2.5)) = 0.95
        _Smoothness ("Ice Smoothness", Range(0, 1)) = 0.82
        _BumpScale ("Normal Strength", Range(0, 2)) = 1.15
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Cull Off
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _SHADOWS_SOFT
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _ScatterColor;
                half _ScatterIntensity;
                half _Smoothness;
                half _BumpScale;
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
                float  fogFactor  : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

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
                OUT.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN, half facing : VFACE) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                float3 posWS = IN.positionWS;
                float3 geomN = normalize(IN.normalWS) * (facing > 0 ? 1.0 : -1.0);
                float3 viewDirWS = normalize(GetWorldSpaceViewDir(posWS));

                // World-space triplanar ice texture + crystalline normal facets (works even without UVs!)
                float3 w = pow(abs(geomN), 4.0);
                w /= max(w.x + w.y + w.z, 1e-4);
                float sc = 0.085;
                half3 ax = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, posWS.zy * sc).rgb;
                half3 ay = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, posWS.xz * sc).rgb;
                half3 az = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, posWS.xy * sc).rgb;
                half3 texCol = (ax * w.x + ay * w.y + az * w.z) * _BaseColor.rgb;

                half3 nx = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, posWS.zy * sc), _BumpScale);
                half3 ny = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, posWS.xz * sc), _BumpScale);
                half3 nz = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, posWS.xy * sc), _BumpScale);
                half3 detailN = normalize(nx * w.x + ny * w.y + nz * w.z);

                float3 t = normalize(cross(abs(geomN.y) < 0.99 ? float3(0,1,0) : float3(1,0,0), geomN));
                float3 b = cross(geomN, t);
                float3 normalWS = normalize(geomN + (t * detailN.x + b * detailN.y) * 0.55);

                InputData inputData = (InputData)0;
                inputData.positionWS = posWS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = viewDirWS;
                inputData.shadowCoord = TransformWorldToShadowCoord(posWS);
                inputData.fogCoord = IN.fogFactor;
                inputData.bakedGI = SampleSH(normalWS);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(IN.positionCS);

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = texCol;
                surfaceData.metallic = 0.04;
                surfaceData.smoothness = _Smoothness;
                surfaceData.occlusion = 1.0;
                surfaceData.alpha = 1.0;

                half4 col = UniversalFragmentPBR(inputData, surfaceData);

                // Luminous translucent glacier subsurface scattering + icy Fresnel rim!
                float fresnel = pow(1.0 - saturate(dot(normalWS, viewDirWS)), 2.5);
                float iceDepth = 0.55 + 0.45 * saturate(texCol.b);
                half3 scatter = _ScatterColor.rgb * (_ScatterIntensity * iceDepth * (0.48 + 0.52 * fresnel));
                col.rgb += scatter;
                col.rgb = MixFog(col.rgb, IN.fogFactor);
                return col;
            }
            ENDHLSL
        }
    }
    Fallback "Universal Render Pipeline/Lit"
}
