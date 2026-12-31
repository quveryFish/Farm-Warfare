// Прозора оболонка: видно лише краї. Для щита та невидимості
Shader "Farm/Bubble"
{
    Properties
    {
        [HDR] _Color("Color", Color) = (0.4, 0.75, 1, 1)
        _Fill("Center opacity", Range(0, 1)) = 0.08
        _Rim("Rim opacity", Range(0, 1)) = 0.8
        _Power("Rim sharpness", Range(0.5, 8)) = 2.5
        _Bands("Moving bands", Range(0, 1)) = 0.3
        _Scale("Bands per metre", Float) = 5
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _Fill;
                float _Rim;
                float _Power;
                float _Bands;
                float _Scale;
            CBUFFER_END

            struct Input
            {
                float4 position : POSITION;
                float3 normal : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Middle
            {
                float4 clip : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 normal : TEXCOORD1;
            };

            Middle Vertex(Input v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Middle o;
                o.world = TransformObjectToWorld(v.position.xyz);
                o.clip = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(v.normal);
                return o;
            }

            half4 Fragment(Middle i) : SV_Target
            {
                float facing = saturate(dot(normalize(i.normal), normalize(GetWorldSpaceViewDir(i.world))));
                float rim = pow(1 - facing, _Power);
                float bands = sin(i.world.y * _Scale * 6.28 - _Time.y * 3 + sin(i.world.x * 4 + i.world.z * 3)) * 0.5 + 0.5;
                float alpha = lerp(_Fill, _Rim, rim) * lerp(1, bands * bands + 0.35, _Bands);
                return half4(_Color.rgb, saturate(alpha) * _Color.a);
            }
            ENDHLSL
        }
    }
}
