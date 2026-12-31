// Сітка 1x1 м у світових координатах: блоки можна вільно масштабувати, клітинки не розтягуються.
Shader "FarmWarfare/PrototypeGrid"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (0.5, 0.5, 0.5, 1)
        _LineColor ("Line Color", Color) = (1, 1, 1, 0.35)
        _LineWidth ("Line Width (m)", Range(0.005, 0.1)) = 0.025
        [HideInInspector] _Cull ("Cull", Float) = 2
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForwardOnly" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _LineColor;
                float _LineWidth;
                float _Cull;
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

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 normal = normalize(input.normalWS);
                float3 weight = abs(normal);

                // Проєкція вздовж осі, до якої поверхня повернута найбільше
                float2 uv = input.positionWS.xz;
                if (weight.x > weight.y && weight.x > weight.z) uv = input.positionWS.zy;
                else if (weight.z > weight.y) uv = input.positionWS.xy;

                float2 distanceToLine = abs(frac(uv + 0.5) - 0.5);
                float2 pixel = max(fwidth(uv), 1e-5);
                float2 lines = 1.0 - smoothstep(_LineWidth * 0.5, _LineWidth * 0.5 + pixel, distanceToLine);
                // Вдалині лінії згасають, щоб не було муару
                lines *= saturate(1.0 - pixel * 2.0);
                float grid = max(lines.x, lines.y) * _LineColor.a;

                half3 albedo = lerp(_BaseColor.rgb, _LineColor.rgb, grid);

                Light light = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half3 diffuse = light.color * saturate(dot(normal, light.direction))
                    * light.shadowAttenuation * light.distanceAttenuation;
                half3 color = albedo * (diffuse + SampleSH(normal));

                return half4(MixFog(color, input.fogFactor), 1);
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
