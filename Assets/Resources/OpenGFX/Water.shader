// Open water: its picture, darker in steps away from land. See BogWater.hlsl and WorldView.Water.cs.
// Everything but that is as in Plain.shader, and stays so.
Shader "UnityTTD/Water"
{
    Properties
    {
        _Color ("Colour", Color) = (1, 1, 1, 1)
        _MainTex ("Texture", 2D) = "white" {}
        _Fade ("See-through", Float) = 0
        _Gone ("Faded out", Float) = 0
        _Grid ("Only the edges", Float) = 0
        _Tiles ("Tiles across the picture", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Assets/UnityTTD/Shaders/Dissolve.hlsl"

        TEXTURE2D(_MainTex);
        SAMPLER(sampler_MainTex);
        #include "Assets/Resources/OpenGFX/BogWater.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _MainTex_ST;
            half4 _Color;
            // Set for single renderers, to see through them.
            half _Fade;
            // Set for the ground in the underground view: only the edges of each tile are left.
            half _Grid;
            // Set for a picture that is a sheet of many tiles.
            float _Tiles;
            // Set for single renderers, while their square comes or goes.
            float _Gone;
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
            float3 normalWS : TEXCOORD2;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        void Cut(Varyings input)
        {
            Dissolve(input.positionCS.xy, _Gone);
            if (_Grid > 0.5)
            {
                float2 spot = frac(input.uv * _Tiles);
                float2 edge = min(spot, 1 - spot);
                clip(0.025 - min(edge.x, edge.y));
            }
            if (_Fade > 0.5)
            {
                float2 spot = floor(input.positionCS.xy);
                clip(fmod(spot.x, 2) + fmod(spot.y, 2) < 0.5 ? 1 : -1);
            }
        }

        Varyings Vertex(Attributes input)
        {
            Varyings output = (Varyings)0;
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_TRANSFER_INSTANCE_ID(input, output);
            output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
            output.positionCS = TransformWorldToHClip(output.positionWS);
            output.normalWS = TransformObjectToWorldNormal(input.normalOS);
            output.uv = TRANSFORM_TEX(input.uv, _MainTex);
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
            // Forward+. Without it, whatever the GPU Resident Drawer does not draw (renderers with
            // their own values, such as liveries and see-through things) gets no sunlight.
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #include "Assets/UnityTTD/Shaders/SunLight.hlsl"

            half4 Fragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Cut(input);
                half3 albedo = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv).rgb * _Color.rgb;
                albedo *= OpenWaterShade(input.positionWS.xz);
                return half4(SunLit(albedo, input.positionWS, input.normalWS), 1);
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
            #pragma fragment Fragment
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #include "Assets/UnityTTD/Shaders/ShadowPosition.hlsl"

            Varyings ShadowVertex(Attributes input)
            {
                Varyings output = Vertex(input);
                output.positionCS = ShadowPosition(input.positionOS.xyz, input.normalOS);
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Cut(input);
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
            #pragma fragment Fragment
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"

            half4 Fragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Cut(input);
                return input.positionCS.z;
            }
            ENDHLSL
        }
    }
}
