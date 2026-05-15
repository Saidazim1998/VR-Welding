Shader "WeldBead/Bead"
{
    Properties
    {
        _BaseMap          ("Base Texture",   2D)           = "white" {}
        _BaseColor        ("Tint Color",     Color)        = (1, 0.52, 0.04, 1)
        _EmissionStrength ("Glow Strength",  Range(0, 6))  = 2.0
        _Smoothness       ("Smoothness",     Range(0, 1))  = 0.55
        _SpecularColor    ("Specular Color", Color)        = (0.9, 0.8, 0.5, 1)
        _RimPower         ("Rim Power",      Range(1, 6))  = 3.0
    }

    SubShader
    {
        Tags
        {
            "RenderType"     = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue"          = "Geometry+1"
        }

        Cull Off

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex   vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BaseColor;
                float  _EmissionStrength;
                float  _Smoothness;
                float4 _SpecularColor;
                float  _RimPower;
            CBUFFER_END

            struct Attributes
            {
                float4 posOS    : POSITION;
                float3 normalOS : NORMAL;
                float2 uv       : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 posCS    : SV_POSITION;
                float3 posWS    : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv       : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

                VertexPositionInputs posData  = GetVertexPositionInputs(IN.posOS.xyz);
                VertexNormalInputs   normData = GetVertexNormalInputs(IN.normalOS);

                OUT.posCS    = posData.positionCS;
                OUT.posWS    = posData.positionWS;
                OUT.normalWS = normData.normalWS;
                OUT.uv       = TRANSFORM_TEX(IN.uv, _BaseMap);
                return OUT;
            }

            half4 frag(Varyings IN, bool isFrontFace : SV_IsFrontFace) : SV_Target
            {
                float3 N = normalize(IN.normalWS) * (isFrontFace ? 1.0 : -1.0);
                float3 V = normalize(GetWorldSpaceViewDir(IN.posWS));

                // Tekstura × tint
                half4 texColor = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                float3 baseColor = texColor.rgb * _BaseColor.rgb;

                // Asosiy yorug'lik
                Light mainLight = GetMainLight();
                float3 L    = normalize(mainLight.direction);
                float NdotL = saturate(dot(N, L));
                float3 lit  = baseColor * (NdotL * 0.65 + 0.35);

                // Specular
                float3 H     = normalize(L + V);
                float  NdotH = saturate(dot(N, H));
                float  spec  = pow(NdotH, _Smoothness * 128.0);
                float3 specular = _SpecularColor.rgb * spec * 0.6;

                // Rim
                float  rim     = pow(1.0 - saturate(dot(N, V)), _RimPower);
                float3 rimCol  = baseColor * rim * 0.35;

                // Emission
                float3 emission = baseColor * _EmissionStrength;

                return half4(lit + specular + rimCol + emission, 1.0);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
