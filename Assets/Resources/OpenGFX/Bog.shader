// The ground of bogs: wet grass with water lying in it. The pools have depth (their bottom shifts
// with the view, their banks slope and throw shadows) and the water moves. See BogWater.hlsl.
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

                // The shore, in squares as fine as the pixels of the game's pictures.
                float2 place = (floor(world.xz * 32) + 0.5) / 32;
                float shore = BogShore(place, reach, across, down);
                const float step_ = 0.09;
                float2 deeper = float2(BogShore(place + float2(step_, 0), reach, across, down) - BogShore(place - float2(step_, 0), reach, across, down),
                    BogShore(place + float2(0, step_), reach, across, down) - BogShore(place - float2(0, step_), reach, across, down)) / (2 * step_);

                half3 albedo = ground.rgb * _Color.rgb;
                float3 normal = normalize(input.normalWS);

                // Hummocks: the moss rises and falls, which the sun picks out.
                const float2 east = float2(0.06, 0), north = float2(0, 0.06);
                float2 rise = float2(
                    SAMPLE_TEXTURE2D_GRAD(_BogPools, sampler_BogPools, (place + east) * 0.17, across * 0.17, down * 0.17).g
                    - SAMPLE_TEXTURE2D_GRAD(_BogPools, sampler_BogPools, (place - east) * 0.17, across * 0.17, down * 0.17).g,
                    SAMPLE_TEXTURE2D_GRAD(_BogPools, sampler_BogPools, (place + north) * 0.17, across * 0.17, down * 0.17).g
                    - SAMPLE_TEXTURE2D_GRAD(_BogPools, sampler_BogPools, (place - north) * 0.17, across * 0.17, down * 0.17).g);
                float inBog = saturate((reach - 0.4) * 2.5);

                // The bank: wet peat that falls away into the water.
                float bank = saturate((shore + 0.2) / 0.2);
                albedo *= lerp(1, half3(0.5, 0.38, 0.27), bank);
                float3 bumped = normalize(normal + float3(-rise.x, 0, -rise.y) * 2.5 * inBog
                    + float3(deeper.x, 0, deeper.y) * 0.9 * bank);
                half3 colour = SunLit(albedo, world, bumped);

                if (shore > 0)
                {
                    float depth = saturate(shore / 0.45);
                    // The bottom lies below the ground, so it shifts as the camera moves round.
                    // The shift follows the smooth shore, and grows gently: otherwise the far side is drawn out into stripes.
                    float sunk = saturate(BogShore(world.xz, reach, across, down) / 0.9);
                    float2 below = world.xz - view.xz / max(view.y, 0.35) * sunk * 0.14;
                    float ripple = BogRipple(below, across, down);
                    float2 waves = float2(BogRipple(below + float2(0.07, 0), across, down), BogRipple(below + float2(0, 0.07), across, down)) - ripple;
                    half3 water = BogWaterColour(below + waves * 0.35, across, down);
                    // A little brown in the shallows, and in the middle much as open water is, to match the rivers.
                    half3 deep = lerp(water * half3(0.95, 0.85, 0.68) + half3(0.02, 0.012, 0.004), water * 0.85, depth);
                    float3 surface = normalize(float3(-waves.x * 1.6, 1, -waves.y * 1.6));
                    half3 wet = SunLit(deep, world, surface);
                    // The bank on the far side from the light throws its shadow on the water.
                    float2 sunward = GetMainLight().direction.xz;
                    float shaded = BogShore(place + sunward * 0.14, reach, across, down) < 0 ? 0.55 : 1;
                    wet *= shaded;
                    // The sky and the sun on the water.
                    float3 half_ = normalize(GetMainLight().direction + view);
                    wet += pow(saturate(dot(surface, half_)), 180) * 0.7 * shaded;
                    wet = lerp(wet, SampleSH(float3(0, 1, 0)) * half3(0.5, 0.65, 0.9), pow(1 - saturate(dot(surface, view)), 4) * 0.5);
                    // A thin line where the water meets the moss.
                    wet += (1 - saturate(shore / 0.045)) * 0.05;
                    colour = wet;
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
