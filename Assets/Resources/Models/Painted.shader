// The 3D models, lit by the scene's sun. Each face repeats one small texture out of a sheet of
// them: texcoord is the place on the texture, 1 for each repeat, and texcoord1 the texture's
// cell on the sheet. It is in Resources so that builds include it.
Shader "UnityTTD/Painted"
{
    Properties
    {
        _MainTex ("Textures", 2D) = "white" {}
        _Averages ("Average colour of each texture", 2D) = "white" {}
        _Cells ("Textures along a side", Float) = 32
        _Size ("Pixels along a texture", Float) = 32
        _Fill ("Light on shaded sides", Range(0, 1)) = 0.12
        _Fade ("See-through", Float) = 0
        _Gone ("Faded out", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" }
        // Leaves are seen from behind through the gaps between others.
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Assets/UnityTTD/Shaders/Dissolve.hlsl"

        TEXTURE2D(_MainTex);
        SAMPLER(sampler_MainTex);
        TEXTURE2D(_Averages);
        SAMPLER(sampler_Averages);

        CBUFFER_START(UnityPerMaterial)
            float _Cells, _Size;
            half _Fill;
            // Set for single renderers, to see through them.
            half _Fade;
            // Set for single renderers, while their square comes or goes.
            float _Gone;
        CBUFFER_END

        // Set by the game, for all materials or for single renderers, so not among the material's own.
        half4 _CompanyColour;
        // The trim: what faces the sky.
        half4 _CompanyColour2;

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float2 place : TEXCOORD0;
            float2 cell : TEXCOORD1;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float2 place : TEXCOORD0;
            float2 cell : TEXCOORD1;
            float3 positionWS : TEXCOORD2;
            float3 normalWS : TEXCOORD3;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        // Texture pixels with an alpha of about 0.75 are livery: they take the company's colour
        // and keep how light or dark they are painted.
        half4 Livery(half4 colour, half4 company)
        {
            if (colour.a < 0.6 || colour.a > 0.9 || company.a < 0.5) return colour;
            half light = dot(colour.rgb, half3(0.3, 0.59, 0.11));
            return half4(saturate(company.rgb * (light / 0.36)), 1);
        }

        // The colour of the surface here, cutting away what is see-through.
        half4 Surface(Varyings input)
        {
            Dissolve(input.positionCS.xy, _Gone);
            if (_Fade > 0.5)
            {
                // Keeps one screen pixel in four, which needs no sorting as glass would.
                float2 spot = floor(input.positionCS.xy);
                clip(fmod(spot.x, 2) + fmod(spot.y, 2) < 0.5 ? 1 : -1);
            }
            float2 cell = floor(input.cell + 0.5);
            // The middle of a pixel, so that neighbours on the sheet never show at the edges.
            float2 pixel = floor(frac(input.place) * _Size) + 0.5;
            half4 company = input.normalWS.y > 0.75 && _CompanyColour2.a > 0.5 ? _CompanyColour2 : _CompanyColour;
            half4 near = Livery(SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, (cell + pixel / _Size) / _Cells), company);
            half4 far = Livery(SAMPLE_TEXTURE2D(_Averages, sampler_Averages, (cell + 0.5) / _Cells), company);

            // Far away many texture pixels share one on the screen and would shimmer.
            float2 step = fwidth(input.place) * _Size;
            half4 colour = lerp(near, far, saturate((max(step.x, step.y) - 1) / 3));
            clip(colour.a - 0.5);
            return colour;
        }

        Varyings Vertex(Attributes input)
        {
            Varyings output = (Varyings)0;
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_TRANSFER_INSTANCE_ID(input, output);
            output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
            output.positionCS = TransformWorldToHClip(output.positionWS);
            output.normalWS = TransformObjectToWorldNormal(input.normalOS);
            output.place = input.place;
            output.cell = input.cell;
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
                half4 colour = Surface(input);
                half3 lit = SunLit(colour.rgb, input.positionWS, input.normalWS);
                half3 glow = colour.rgb * _Fill;

                // Texture pixels with an alpha of about 0.94 are flames and lamps: they flicker,
                // each place in its own time.
                if (colour.a > 0.92 && colour.a < 0.97)
                {
                    float spot = floor(input.positionWS.x * 3) * 1.7 + floor(input.positionWS.z * 3) * 2.3;
                    float flicker = sin(_Time.y * 9 + spot) * sin(_Time.y * 5.3 + spot * 1.9);
                    glow = colour.rgb * (0.55 + 0.45 * flicker);
                }
                return half4(lit + glow, 1);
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
                Surface(input);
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
                Surface(input);
                return input.positionCS.z;
            }
            ENDHLSL
        }
    }
}
