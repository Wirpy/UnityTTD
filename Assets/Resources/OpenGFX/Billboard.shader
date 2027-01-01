// Smoke, sparks and explosions: a sprite turned to face whatever camera draws it, so that a
// vehicle's own view sees it head on too. Brought a little towards that camera, so that the
// ground does not cut an explosion in half. It is in Resources so that builds include it.
Shader "UnityTTD/Billboard"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
    }
    SubShader
    {
        // Batching would lose the place of each sprite, which the shader turns it about.
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" "DisableBatching" = "True" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_MainTex);
        SAMPLER(sampler_MainTex);

        struct Attributes
        {
            float4 positionOS : POSITION;
            float2 uv : TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float2 uv : TEXCOORD0;
        };

        Varyings Vertex(Attributes input)
        {
            Varyings output = (Varyings)0;
            UNITY_SETUP_INSTANCE_ID(input);
            float3 middle = TransformWorldToView(TransformObjectToWorld(float3(0, 0, 0)));
            output.positionCS = TransformWViewToHClip(middle + float3(input.positionOS.xy, 0.35));
            output.uv = input.uv;
            return output;
        }

        half4 Surface(Varyings input)
        {
            half4 colour = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
            clip(colour.a - 0.5);
            return colour;
        }
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_instancing

            half4 Fragment(Varyings input) : SV_Target
            {
                return Surface(input);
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
            #pragma fragment Fragment
            #pragma multi_compile_instancing

            half4 Fragment(Varyings input) : SV_Target
            {
                Surface(input);
                return input.positionCS.z;
            }
            ENDHLSL
        }
    }
}
