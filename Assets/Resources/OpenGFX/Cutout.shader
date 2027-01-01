// The sprites already carry their own shading, so the models are drawn as they are,
// leaving out see-through pixels. It is in Resources so that builds include it.
Shader "UnityTTD/Cutout"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Fade ("See-through", Float) = 0
        _Gone ("Faded out", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Assets/UnityTTD/Shaders/Dissolve.hlsl"

        TEXTURE2D(_MainTex);
        SAMPLER(sampler_MainTex);

        CBUFFER_START(UnityPerMaterial)
            // Set for single renderers, to see through them.
            half _Fade;
            // Set for single renderers, while their square comes or goes.
            float _Gone;
        CBUFFER_END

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
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        half4 Surface(Varyings input)
        {
            Dissolve(input.positionCS.xy, _Gone);
            if (_Fade > 0.5)
            {
                // Keeps one screen pixel in four.
                float2 spot = floor(input.positionCS.xy);
                clip(fmod(spot.x, 2) + fmod(spot.y, 2) < 0.5 ? 1 : -1);
            }
            half4 colour = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
            clip(colour.a - 0.5);
            return colour;
        }

        Varyings Vertex(Attributes input)
        {
            Varyings output = (Varyings)0;
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_TRANSFER_INSTANCE_ID(input, output);
            output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
            output.uv = input.uv;
            return output;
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
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"

            half4 Fragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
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
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"

            half4 Fragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Surface(input);
                return input.positionCS.z;
            }
            ENDHLSL
        }
    }
}
