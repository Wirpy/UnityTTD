// The ground of bogs: wet grass with water lying in it. The water is pixel art like the rivers,
// and reads as deep by darker steps, a shadow and the bank's wall. See BogWater.hlsl.
// Everything but the forward pass is as in Plain.shader, and stays so.
Shader "UnityTTD/Bog"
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
            // The centre of what is covered, so that a tile's edge does not read the next picture on the sheet.
            centroid float2 uv : TEXCOORD0;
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
                // The alpha of the ground's picture is how far into the bog this place is.
                half4 ground = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                float3 world = input.positionWS;
                float2 across = ddx(world.xz), down = ddy(world.xz);
                float pixel = max(length(across), length(down));
                float3 view = GetWorldSpaceNormalizeViewDir(world);
                float reach = ground.a;

                // Everything here goes in squares as fine as the pixels of the game's pictures, and
                // in a few flat shades, to sit with the other water.
                float2 place = (floor(world.xz * 32) + 0.5) / 32;
                float shore = BogShore(place, reach, across, down);

                // The moss lies flat; only right at a pool is it wet and dark.
                half3 albedo = ground.rgb * _Color.rgb;
                if (shore > -0.07) albedo *= half3(0.55, 0.45, 0.34);
                float3 normal = normalize(input.normalWS);
                half3 colour = SunLit(albedo, world, normal);

                if (shore > 0)
                {
                    // Deeper in steps toward the middle, from the very colour of the rivers.
                    half shade = shore > 0.36 ? 0.62 : shore > 0.16 ? 0.8 : 1;
                    half3 water = BogWaterColour(world.xz, across, down) * shade;
                    // The bank on the side toward the sun throws its shadow on the water.
                    float2 sunward = normalize(GetMainLight().direction.xz + 0.0001);
                    if (BogShore(place + sunward * 0.12, reach, across, down) < 0) water *= 0.7;
                    // Past the far edge, as the camera sees it, the peat wall of the bank shows.
                    float2 away = -normalize(view.xz + 0.0001);
                    if (BogShore(place + away * 0.07, reach, across, down) < 0) water = half3(0.045, 0.028, 0.012);
                    colour = SunLit(water, world, normal);
                }

                // From far off a pixel takes in much of a pool, which would sparkle.
                float farness = saturate(pixel * 14 - 0.6);
                if (farness > 0) colour = lerp(colour, SunLit(BogFar(ground.rgb * _Color.rgb, world.xz, reach, across, down), world, normal), farness);
                return half4(colour, 1);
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
