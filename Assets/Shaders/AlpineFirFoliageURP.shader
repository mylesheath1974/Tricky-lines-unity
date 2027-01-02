Shader "AlpineShred/AlpineFirFoliageURP"
{
    Properties
    {
        _BaseMap ("Fir Bough RGBA", 2D) = "white" {}
        _BumpMap ("Fir Normal", 2D) = "bump" {}
        _BaseColor ("Needle Tint", Color) = (0.30, 0.44, 0.37, 1)
        _SnowColor ("Snow On Boughs", Color) = (0.94, 0.96, 1.0, 1)
        _SnowAmount ("Snow Cover", Range(0, 1)) = 0.68
        _Cutoff ("Alpha Cutoff", Range(0.1, 0.9)) = 0.38
    }

    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "RenderPipeline"="UniversalPipeline" "Queue"="AlphaTest" }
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
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _SnowColor;
                half _SnowAmount;
                half _Cutoff;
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

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                float3 posOS = IN.positionOS.xyz;
                // Gentle alpine breeze sway on outer branch tips
                float3 rootWS = TransformObjectToWorld(float3(0,0,0));
                float sway = sin(_Time.y * 1.45 + rootWS.x * 0.23 + rootWS.z * 0.17) * 0.06 * saturate(IN.uv.y);
                posOS.x += sway;

                VertexPositionInputs posInputs = GetVertexPositionInputs(posOS);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS);
                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = normalize(normInputs.normalWS);
                OUT.uv = IN.uv;
                OUT.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN, half facing : VFACE) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                clip(tex.a - _Cutoff);

                float3 nWS = normalize(IN.normalWS) * (facing > 0 ? 1.0 : -1.0);
                // Natural snow resting on upward-facing pine boughs & branch tips
                float clump = frac(sin(dot(floor(IN.positionWS.xz * 2.2), float2(12.9898, 78.233))) * 43758.5453);
                float snowMask = smoothstep(0.26, 0.76, nWS.y * 0.72 + IN.uv.y * 0.30 + (clump - 0.5) * 0.24) * _SnowAmount;
                half3 albedo = lerp(tex.rgb * _BaseColor.rgb * 0.62, _SnowColor.rgb * 0.82, snowMask);

                InputData inputData = (InputData)0;
                inputData.positionWS = IN.positionWS;
                inputData.normalWS = nWS;
                inputData.viewDirectionWS = normalize(GetWorldSpaceViewDir(IN.positionWS));
                inputData.shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                inputData.fogCoord = IN.fogFactor;
                inputData.bakedGI = SampleSH(nWS);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(IN.positionCS);

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = albedo;
                surfaceData.metallic = 0.0;
                surfaceData.smoothness = lerp(0.18, 0.34, snowMask);
                surfaceData.occlusion = lerp(0.65, 1.0, IN.uv.y);
                surfaceData.alpha = 1.0;

                half4 col = UniversalFragmentPBR(inputData, surfaceData);
                // Soft backlit pine needle translucency
                Light mainLight = GetMainLight(inputData.shadowCoord);
                float backLit = pow(saturate(dot(inputData.viewDirectionWS, -mainLight.direction)), 3.0);
                col.rgb += albedo * mainLight.color * (backLit * 0.14 * (1.0 - snowMask));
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
            Cull Off
            HLSLPROGRAM
            #pragma vertex vertS
            #pragma fragment fragS
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor; half4 _SnowColor; half _SnowAmount; half _Cutoff;
            CBUFFER_END
            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            V vertS(A IN) { V O; UNITY_SETUP_INSTANCE_ID(IN); UNITY_TRANSFER_INSTANCE_ID(IN, O); O.pos = TransformObjectToHClip(IN.pos.xyz); O.uv = IN.uv; return O; }
            half4 fragS(V IN) : SV_Target { clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).a - _Cutoff); return 0; }
            ENDHLSL
        }
    }
    Fallback "Universal Render Pipeline/Lit"
}
