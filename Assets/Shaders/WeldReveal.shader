Shader "Custom/WeldReveal"
{
    Properties
    {
        _BaseMap ("Texture", 2D) = "white" {}
        _BaseColor ("Color", Color) = (1,1,1,1)
        _Metallic ("Metallic", Range(0,1)) = 0.8
        _Smoothness ("Smoothness", Range(0,1)) = 0.25

        [Header(Mask)]
        _RevealRadius ("Reveal Radius", Float) = 0.03
        _EdgeSoftness ("Edge Softness", Range(0.001, 0.02)) = 0.005
        [Toggle] _RevealClipEnabled ("Reveal Clip", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            Cull Back
            ZWrite On
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment fragDepth
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4 _RevealPoints[128];
            int    _RevealCount;

            CBUFFER_START(UnityPerMaterial)
                float  _RevealRadius;
                float  _EdgeSoftness;
                float  _RevealClipEnabled;
                float4 _BaseMap_ST;
                float4 _BaseColor;
                float  _Metallic;
                float  _Smoothness;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

                OUT.positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(OUT.positionWS);
                return OUT;
            }

            float4 fragDepth(Varyings IN) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);

                float revealed = 0.0;
                for (int i = 0; i < _RevealCount; i++)
                {
                    float dist = distance(IN.positionWS, _RevealPoints[i].xyz);
                    float c = 1.0 - smoothstep(_RevealRadius - _EdgeSoftness, _RevealRadius, dist);
                    revealed = max(revealed, c);
                }
                clip(_RevealClipEnabled > 0.5 ? revealed - 0.01 : 1.0);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile _ _FORWARD_PLUS

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            float4 _RevealPoints[128];
            int    _RevealCount;

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BaseColor;
                float  _Metallic;
                float  _Smoothness;
                float  _RevealRadius;
                float  _EdgeSoftness;
                float  _RevealClipEnabled;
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
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

                OUT.positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(OUT.positionWS);
                OUT.normalWS   = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv         = TRANSFORM_TEX(IN.uv, _BaseMap);
                return OUT;
            }

            float4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);

                // --- MASK ---
                float revealed = 0.0;
                for (int i = 0; i < _RevealCount; i++)
                {
                    float dist = distance(IN.positionWS, _RevealPoints[i].xyz);
                    float c = 1.0 - smoothstep(
                        _RevealRadius - _EdgeSoftness,
                        _RevealRadius,
                        dist
                    );
                    revealed = max(revealed, c);
                }
                clip(_RevealClipEnabled > 0.5 ? revealed - 0.01 : 1.0);

                // --- TEXTURE ---
                float4 texColor  = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                float3 baseColor = texColor.rgb * _BaseColor.rgb;

                // --- LAMBERT + BLINN-PHONG LIGHTING ---
                float3 normalWS  = normalize(IN.normalWS);
                float3 viewDirWS = GetWorldSpaceNormalizeViewDir(IN.positionWS);

                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight    = GetMainLight(shadowCoord);

                // Diffuse (Lambert)
                float NdotL    = saturate(dot(normalWS, mainLight.direction));
                float3 diffuse = mainLight.color * mainLight.shadowAttenuation * NdotL;

                // Specular (Blinn-Phong)
                float3 halfDir   = normalize(mainLight.direction + viewDirWS);
                float NdotH      = saturate(dot(normalWS, halfDir));
                float shininess  = exp2(_Smoothness * 10.0 + 1.0);
                float specAmount = pow(NdotH, shininess);
                float3 specColor = lerp(float3(0.04, 0.04, 0.04), baseColor, _Metallic);
                float3 specular  = mainLight.color * specAmount * specColor;

                // Metallic bo'lsa diffuse kamayadi
                float3 diffuseColor = baseColor * lerp(1.0, 0.0, _Metallic);

                // Ambient
                float3 ambient = float3(0.15, 0.15, 0.15) * baseColor;

                // Additional lights (Point Light, Spot Light — arc light shu yerda)
                uint additionalLightCount = GetAdditionalLightsCount();
                for (uint i = 0u; i < additionalLightCount; i++)
                {
                    Light addLight = GetAdditionalLight(i, IN.positionWS);
                    float addNdotL = saturate(dot(normalWS, addLight.direction));
                    float3 addDiffuse = addLight.color * addLight.distanceAttenuation * addNdotL;

                    float3 addHalf = normalize(addLight.direction + viewDirWS);
                    float addNdotH = saturate(dot(normalWS, addHalf));
                    float3 addSpecular = addLight.color * addLight.distanceAttenuation
                                        * pow(addNdotH, shininess) * specColor;

                    diffuse  += addDiffuse;
                    specular += addSpecular;
                }

                float3 finalColor = diffuseColor * diffuse + specular + ambient;
                return float4(finalColor, 1.0);
            }
            ENDHLSL
        }
    }
}