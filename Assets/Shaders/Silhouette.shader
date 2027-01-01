// Силует поверх стін: так індик бачить ворогів
Shader "Farm/Silhouette"
{
    Properties
    {
        [HDR] _Color("Color", Color) = (1, 0.25, 0.1, 1)
        _Fill("Center opacity", Range(0, 1)) = 0.35
        _Power("Rim sharpness", Range(0.5, 8)) = 1.6
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+100" "RenderType" = "Transparent" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Back
            // Частини моделі перетинаються: кожен піксель фарбуємо лише раз
            Stencil { Ref 1 ReadMask 1 WriteMask 1 Comp NotEqual Pass Replace }

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _Fill;
                float _Power;
            CBUFFER_END

            struct Input
            {
                float4 position : POSITION;
                float3 normal : NORMAL;
            };

            struct Middle
            {
                float4 clip : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 normal : TEXCOORD1;
            };

            Middle Vertex(Input v)
            {
                Middle o;
                o.world = TransformObjectToWorld(v.position.xyz);
                o.clip = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(v.normal);
                return o;
            }

            half4 Fragment(Middle i) : SV_Target
            {
                float facing = saturate(dot(normalize(i.normal), normalize(GetWorldSpaceViewDir(i.world))));
                return half4(_Color.rgb, lerp(_Fill, 1, pow(1 - facing, _Power)) * _Color.a);
            }
            ENDHLSL
        }
    }
}
