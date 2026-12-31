// Листя, трава й посіви: картинка з прозорістю, видима з обох боків, що гойдається на вітрі.
Shader "Farm/Foliage"
{
    Properties
    {
        [MainTexture] _BaseMap("Малюнок", 2D) = "white" {}
        [MainColor] _BaseColor("Колір", Color) = (1, 1, 1, 1)
        _Cutoff("Поріг прозорості", Range(0, 1)) = 0.4
        _Bend("Нахил на вітрі, м на метр висоти", Range(0, 0.5)) = 0.08
        _Flutter("Тремтіння листя, м", Range(0, 0.2)) = 0.03
        _Translucency("Просвічування", Range(0, 1)) = 0.5
        _TintVariation("Різниця відтінків", Range(0, 1)) = 0.25
    }

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _Cutoff;
            half _Bend;
            half _Flutter;
            half _Translucency;
            half _TintVariation;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float2 uv : TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float2 uv : TEXCOORD0;
            float3 positionWS : TEXCOORD1;
            half3 normalWS : TEXCOORD2;
            half2 tintFog : TEXCOORD3;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        // Уся рослина хилиться від кореня, а кожен листок ще й тремтить сам
        float3 Wind(float3 positionWS, float height)
        {
            float gust = sin(_Time.y * 0.9 + positionWS.x * 0.13 + positionWS.z * 0.09) * 0.6 + 0.4
                       + sin(_Time.y * 2.3 + positionWS.x * 0.4 - positionWS.z * 0.3) * 0.25;
            positionWS.xz += float2(0.85, 0.5) * gust * _Bend * max(height, 0);
            positionWS += sin(_Time.y * float3(3.1, 2.7, 3.7) + positionWS.yzx * 2.7) * _Flutter * saturate(height);
            return positionWS;
        }

        Varyings Vertex(Attributes input)
        {
            Varyings output;
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_TRANSFER_INSTANCE_ID(input, output);
            float3 root = TransformObjectToWorld(float3(0, 0, 0));
            float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
            output.positionWS = Wind(positionWS, positionWS.y - root.y);
            output.normalWS = TransformObjectToWorldNormal(input.normalOS);
            output.positionCS = TransformWorldToHClip(output.positionWS);
            output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
            output.tintFog = half2(frac(sin(dot(floor(root.xz * 2), float2(12.99, 78.23))) * 43758.5), ComputeFogFactor(output.positionCS.z));
            return output;
        }

        half4 Sample(Varyings input)
        {
            half4 color = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv) * _BaseColor;
            clip(color.a - _Cutoff);
            return color;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            half4 Fragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                half3 albedo = Sample(input).rgb;
                albedo *= lerp(1, lerp(half3(0.78, 0.86, 0.72), half3(1.22, 1.10, 0.95), input.tintFog.x), _TintVariation);

                half3 normal = normalize(input.normalWS);
                Light light = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half facing = dot(normal, light.direction);
                // Світло огинає листя, а з тіньового боку трохи просвічує крізь нього
                half diffuse = saturate(facing * 0.7 + 0.3);
                half3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half through = pow(saturate(dot(view, -light.direction)), 4) * _Translucency;
                half3 lit = light.color * light.shadowAttenuation * (diffuse + through);

                half occlusion = 1;
                #if defined(_SCREEN_SPACE_OCCLUSION)
                occlusion = SampleAmbientOcclusion(GetNormalizedScreenSpaceUV(input.positionCS));
                #endif
                half3 color = albedo * (lit + SampleSH(normal) * occlusion);
                return half4(MixFog(color, input.tintFog.y), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex ShadowVertex
            #pragma fragment ShadowFragment
            #pragma multi_compile_instancing

            float3 _LightDirection;

            Varyings ShadowVertex(Attributes input)
            {
                Varyings output = Vertex(input);
                float4 position = TransformWorldToHClip(ApplyShadowBias(output.positionWS, _LightDirection, _LightDirection));
                output.positionCS = ApplyShadowClamping(position);
                return output;
            }

            half4 ShadowFragment(Varyings input) : SV_Target
            {
                Sample(input);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment DepthFragment
            #pragma multi_compile_instancing

            half DepthFragment(Varyings input) : SV_Target
            {
                Sample(input);
                return input.positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment NormalsFragment
            #pragma multi_compile_instancing

            half4 NormalsFragment(Varyings input) : SV_Target
            {
                Sample(input);
                return half4(normalize(input.normalWS), 0);
            }
            ENDHLSL
        }
    }
}
