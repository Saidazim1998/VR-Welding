// HeatGlow.shader — URP  (Quest 2 single-pass instanced safe)
// _HeatAmount = 1 (qizil-oq cho'g') → 0 (sovuq metal)
// CutHeatEffect.cs bu qiymatni vaqt o'tishi bilan tushiradi

Shader "MetalCut/HeatGlow"
{
    Properties
    {
        [HDR] _HotColor      ("Hot Color",      Color)      = (2.5, 1.2, 0.15, 1)
        _CoolColor           ("Cool Color",     Color)      = (0.22, 0.20, 0.18, 1)
        _HeatAmount          ("Heat Amount",    Range(0,1)) = 1
        _EmissionBoost       ("Emission Boost", Float)      = 5
    }

    SubShader
    {
        Tags
        {
            "RenderType"     = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue"          = "Geometry"
        }

        // ── Forward Lit ──────────────────────────────────────────────────
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex   vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _HotColor;
                float4 _CoolColor;
                float  _HeatAmount;
                float  _EmissionBoost;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS  : SV_POSITION;
                float3 normalWS    : TEXCOORD0;
                float3 positionWS  : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs pos = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.normalWS   = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                half heat = _HeatAmount;

                // Base color: sovuqdan issiqqa
                half3 baseColor = lerp(_CoolColor.rgb, _HotColor.rgb, heat);

                // Lambert yoritish
                half3 normalWS = normalize(i.normalWS);
                float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                Light  mainLight   = GetMainLight(shadowCoord);
                half   NdotL       = saturate(dot(normalWS, mainLight.direction));
                half3  lit         = baseColor * (mainLight.color * NdotL * 0.75h + 0.3h);

                // Emission: kvadratik kamaytirish → ko'z o'rganishiga taqlid
                // heat=1 → to'la yonish, heat=0.5 → 25%, heat=0 → 0
                half3 emission = _HotColor.rgb * (heat * heat) * _EmissionBoost;

                return half4(lit + emission, 1.0h);
            }
            ENDHLSL
        }

        // ── Shadow Caster ─────────────────────────────────────────────────
        // Offset 1,1 rasterizer-side depth bias — ApplyShadowBias shart emas
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest  LEqual
            Offset 1, 1
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex   vertShadow
            #pragma fragment fragShadow
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct AttrSH
            {
                float4 posOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct VarySH
            {
                float4 posCS : SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            VarySH vertShadow(AttrSH v)
            {
                VarySH o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.posCS = TransformObjectToHClip(v.posOS.xyz);
                return o;
            }

            half4 fragShadow(VarySH i) : SV_Target { return 0; }
            ENDHLSL
        }
    }

    FallBack "Universal Render Pipeline/Lit"
}
