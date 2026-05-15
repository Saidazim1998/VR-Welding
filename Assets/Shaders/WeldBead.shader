Shader "WeldBead/Lit"
{
    Properties
    {
        _BaseColor      ("Base Color",       Color)       = (0.25, 0.15, 0.08, 1)
        _NormalMap      ("Normal Map",       2D)          = "bump" {}
        _NormalStrength ("Normal Strength",  Range(0, 3)) = 1.0
        _SpecularMap    ("Specular Map",     2D)          = "white" {}
        _Smoothness     ("Smoothness",       Range(0, 1)) = 0.65
        _SpecularStr    ("Specular Strength",Range(0, 3)) = 1.0
        _EmissiveColor  ("Emissive (hot glow)", Color)   = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags
        {
            "RenderType"     = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue"          = "Geometry"
        }
        LOD 200

        // ── Forward Lit ───────────────────────────────────────
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex   vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float  _NormalStrength;
                float  _Smoothness;
                float  _SpecularStr;
                float4 _EmissiveColor;
                float4 _NormalMap_ST;
                float4 _SpecularMap_ST;
            CBUFFER_END

            TEXTURE2D(_NormalMap);   SAMPLER(sampler_NormalMap);
            TEXTURE2D(_SpecularMap); SAMPLER(sampler_SpecularMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS  : SV_POSITION;
                float2 uv           : TEXCOORD0;
                float3 positionWS   : TEXCOORD1;
                float3 normalWS     : TEXCOORD2;
                float3 tangentWS    : TEXCOORD3;
                float3 bitangentWS  : TEXCOORD4;
                float  fogFactor    : TEXCOORD5;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs  = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs   normInputs = GetVertexNormalInputs(IN.normalOS, IN.tangentOS);

                OUT.positionHCS  = posInputs.positionCS;
                OUT.positionWS   = posInputs.positionWS;
                OUT.uv           = IN.uv;
                OUT.normalWS     = normInputs.normalWS;
                OUT.tangentWS    = normInputs.tangentWS;
                OUT.bitangentWS  = normInputs.bitangentWS;
                OUT.fogFactor    = ComputeFogFactor(posInputs.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                // Normal map — TBN matritsasi orqali world space ga o'tkazish
                float3 normalTS = UnpackNormalScale(
                    SAMPLE_TEXTURE2D(_NormalMap,   sampler_NormalMap,   IN.uv),
                    _NormalStrength);
                float3x3 TBN    = float3x3(
                    normalize(IN.tangentWS),
                    normalize(IN.bitangentWS),
                    normalize(IN.normalWS));
                float3 N = normalize(mul(normalTS, TBN));

                // Specular map
                float specVal  = SAMPLE_TEXTURE2D(_SpecularMap, sampler_SpecularMap, IN.uv).r;
                float smooth   = _Smoothness * specVal;

                // Main light
                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light  mainLight   = GetMainLight(shadowCoord);
                float3 L = normalize(mainLight.direction);
                float3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));
                float3 H = normalize(L + V);

                float NdotL = saturate(dot(N, L));
                float NdotH = saturate(dot(N, H));

                // Blinn-Phong diffuse + specular
                float3 diffuse  = _BaseColor.rgb * NdotL * mainLight.color * mainLight.shadowAttenuation;
                float  specPow  = exp2(smooth * 10.0 + 2.0);
                float3 specular = pow(NdotH, specPow) * _SpecularStr * specVal * mainLight.color;

                // Ambient (SH)
                float3 ambient  = SampleSH(N) * _BaseColor.rgb;

                // Qo'shimcha yorug'liklar (point/spot)
                #ifdef _ADDITIONAL_LIGHTS
                int lightCount = GetAdditionalLightsCount();
                for (int i = 0; i < lightCount; i++)
                {
                    Light light  = GetAdditionalLight(i, IN.positionWS);
                    float NdotLi = saturate(dot(N, normalize(light.direction)));
                    diffuse += _BaseColor.rgb * NdotLi * light.color * light.distanceAttenuation;
                }
                #endif

                float3 color = ambient + diffuse + specular + _EmissiveColor.rgb;
                color = MixFog(color, IN.fogFactor);
                return half4(color, 1.0);
            }
            ENDHLSL
        }

        // ── Shadow Caster ─────────────────────────────────────
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex   ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }

        // ── Depth Only ────────────────────────────────────────
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex   DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
