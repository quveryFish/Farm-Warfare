// Небо над фермою: перехід кольорів, сонце й хмари, що повільно пливуть.
Shader "Farm/Sky"
{
    Properties
    {
        _Top("Верх", Color) = (0.17, 0.38, 0.72, 1)
        _Horizon("Горизонт", Color) = (0.72, 0.82, 0.88, 1)
        _Ground("Низ", Color) = (0.42, 0.45, 0.38, 1)
        _SunColor("Сонце", Color) = (1, 0.88, 0.66, 1)
        _CloudLight("Хмари", Color) = (1, 0.97, 0.92, 1)
        _CloudDark("Тінь хмар", Color) = (0.62, 0.68, 0.78, 1)
        _Clouds("Кількість хмар", Range(0, 1)) = 0.5
        _Speed("Швидкість хмар", Range(0, 0.1)) = 0.012
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Top, _Horizon, _Ground, _SunColor, _CloudLight, _CloudDark;
                half _Clouds, _Speed;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 direction : TEXCOORD0;
            };

            Varyings Vertex(float4 positionOS : POSITION)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(positionOS.xyz);
                output.direction = positionOS.xyz;
                return output;
            }

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
            }

            float Fbm(float2 p)
            {
                float sum = 0, weight = 0.5;
                for (int i = 0; i < 5; i++)
                {
                    sum += Noise(p) * weight;
                    p = mul(float2x2(1.6, 1.2, -1.2, 1.6), p) + 7.3;
                    weight *= 0.5;
                }
                return sum;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float3 direction = normalize(input.direction);
                float height = direction.y;
                half3 sky = lerp(_Horizon.rgb, _Top.rgb, pow(saturate(height), 0.55));

                float3 sun = _MainLightPosition.xyz;
                float toSun = saturate(dot(direction, sun));
                sky += _SunColor.rgb * (pow(toSun, 8) * 0.12 + pow(toSun, 90) * 0.25);

                if (height > 0.01)
                {
                    float2 uv = direction.xz / (height + 0.16) * 1.15 + _Time.y * _Speed;
                    float density = Fbm(uv);
                    float level = 0.78 - _Clouds * 0.5;
                    float cover = smoothstep(level, level + 0.22, density) * smoothstep(0.01, 0.16, height);
                    // Бік хмари, повернутий до сонця, світліший
                    float side = saturate((density - Fbm(uv + sun.xz * 0.16)) * 3.5 + 0.55);
                    half3 cloud = lerp(_CloudDark.rgb, _CloudLight.rgb, side) + _SunColor.rgb * pow(toSun, 6) * 0.25;
                    sky = lerp(sky, cloud, cover * 0.92);
                }

                sky += _SunColor.rgb * smoothstep(0.9994, 0.9998, toSun) * 6;
                sky = lerp(sky, _Ground.rgb, smoothstep(0, -0.08, height));
                return half4(sky, 1);
            }
            ENDHLSL
        }
    }
}
