// The land of a large map from far off: one sheet with the real hills, painted tile by tile, with
// roads and rails drawn on it. Where a square of tiles is drawn in full it is cut away again, a
// few pixels at a time, so that the change is soft. It is in Resources so that builds include it.
Shader "UnityTTD/Far land"
{
    Properties
    {
        _Flat ("A colour for each tile", 2D) = "gray" {}
        _Info ("What is on each tile", 2D) = "black" {}
        _Grass ("Grass", 2D) = "white" {}
        _Water ("Water", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry+10" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Assets/Resources/Far/Far.hlsl"

        TEXTURE2D(_Flat);
        SAMPLER(sampler_Flat);
        TEXTURE2D(_Info);
        TEXTURE2D(_Grass);
        SAMPLER(sampler_Grass);
        TEXTURE2D(_Water);
        SAMPLER(sampler_Water);
        TEXTURE2D(_field1); TEXTURE2D(_field2); TEXTURE2D(_field3); TEXTURE2D(_field4);
        TEXTURE2D(_rough); TEXTURE2D(_rocks); TEXTURE2D(_crag); TEXTURE2D(_bog); TEXTURE2D(_heath);

        #include "Assets/Resources/OpenGFX/BogWater.hlsl"

        CBUFFER_START(UnityPerMaterial)
            // The tile at the corner of this material's textures, and the tiles along their sides.
            float4 _Page;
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
        };

        Varyings Vertex(Attributes input)
        {
            Varyings output;
            output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
            output.positionCS = TransformWorldToHClip(output.positionWS);
            output.normalWS = TransformObjectToWorldNormal(input.normalOS);
            return output;
        }
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            // The skirts that close the cracks between blocks are seen from either side.
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma target 3.5
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Assets/UnityTTD/Shaders/SunLight.hlsl"

            // How much of a pixel is covered by a strip this far from its middle line.
            float Strip(float away, float half_, float pixel)
            {
                return saturate((half_ - away) / max(pixel, 0.001) + 0.5);
            }

            float Along(float2 at, float2 from, float2 to)
            {
                float2 line_ = to - from;
                return length(at - from - line_ * saturate(dot(at - from, line_) / dot(line_, line_)));
            }

            // The same picture, and the same part of it, as the tile has when drawn in full.
            half4 Pictured(int which, int first, int second, float2 spot, float2 across, float2 down)
            {
                float2 at = spot;
                if (which >= 6)
                {
                    uint number = (uint)(first + second * 256);
                    at = (float2(number % 32u, number / 32u) + spot) / 32;
                    across /= 32;
                    down /= 32;
                }
                else if (first == 1) at = float2(spot.y, 1 - spot.x);
                else if (first == 2) at = 1 - spot;
                else if (first == 3) at = float2(1 - spot.y, spot.x);
                #define FROM(texture) SAMPLE_TEXTURE2D_GRAD(texture, sampler_Grass, at, across, down)
                [branch] switch (which)
                {
                    case 0: return FROM(_field1);
                    case 1: return FROM(_field2);
                    case 2: return FROM(_field3);
                    case 3: return FROM(_field4);
                    case 4: return FROM(_rough);
                    case 5: return FROM(_rocks);
                    case 6: return FROM(_crag);
                    case 7: return FROM(_bog);
                    default: return FROM(_heath);
                }
                #undef FROM
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float2 place = input.positionWS.xz;
                CutDrawn(input.positionCS.xy, place);

                float2 across = ddx(place), down = ddy(place);
                // Tiles that one pixel of the screen spans.
                float pixel = max(length(across), length(down));
                float2 tile = floor(place), spot = place - tile;
                float2 inside = clamp(tile - _Page.xy, 0, _Page.z - 1);
                float4 info = _Info.Load(int3(inside, 0));
                int kind = (int)(info.r * 255 + 0.5), roads = (int)(info.g * 255 + 0.5), rails = (int)(info.b * 255 + 0.5);

                half3 grass = SAMPLE_TEXTURE2D_GRAD(_Grass, sampler_Grass, spot, across, down).rgb;
                half3 flat_ = _Flat.Load(int3(inside, 0)).rgb;
                float farness = Farness(input.positionWS);
                half3 colour = flat_;
                if (kind == 0) colour = grass;
                else if (kind == 2)
                {
                    colour = SAMPLE_TEXTURE2D_GRAD(_Water, sampler_Water, spot, across, down).rgb * OpenWaterShade(place);
                    // Banks across the corners, south-west round by north: see WorldView.Banks.cs.
                    int banks = (int)(info.a * 255 + 0.5);
                    if (banks != 0)
                    {
                        float reach = (banks & (banks - 1)) == 0 ? 0.85 : 0.45;
                        const float2 corners_[4] = { float2(0, 0), float2(0, 1), float2(1, 1), float2(1, 0) };
                        [loop] for (int i = 0; i < 4; i++)
                        {
                            float2 off = abs(spot - corners_[i]);
                            if ((banks & (1 << i)) && off.x + off.y < reach * 0.9) colour = grass;
                        }
                    }
                }
                else if (kind == 3)
                {
                    // Where the trees themselves are left out, their colour lies on the ground.
                    float mottle = Hash(floor(place * 3));
                    half3 crowns = _FarCanopy.rgb * (0.75 + 0.5 * mottle);
                    colour = lerp(grass, crowns, lerp(0.12, 0.85, farness));
                }
                else if (kind == 4) colour = lerp(grass, flat_, lerp(0.45, 1, farness));

                if (kind >= 5)
                {
                    float4 picture = Pictured(kind - 5, roads, rails, spot, across, down);
                    colour = picture.rgb;
                    // The bog's water is not in its picture.
                    if (kind - 5 == 7) colour = BogFar(colour, place, picture.a, across, down);
                    // Those two held which part of the picture.
                    roads = 0;
                    rails = 0;
                }

                if (roads != 0)
                {
                    float away = 10;
                    const float2 ways[8] = { float2(1, 0), float2(1, 1), float2(0, 1), float2(-1, 1),
                        float2(-1, 0), float2(-1, -1), float2(0, -1), float2(1, -1) };
                    [loop] for (int i = 0; i < 8; i++)
                    {
                        if (roads & (1 << i)) away = min(away, Along(spot, 0.5, 0.5 + ways[i] * 0.5));
                    }
                    colour = lerp(colour, half3(0.43, 0.43, 0.44), Strip(away, 0.31, pixel));
                }
                if (rails != 0)
                {
                    float away = 10;
                    const float2 east = float2(1, 0.5), north = float2(0.5, 1), west = float2(0, 0.5), south = float2(0.5, 0);
                    // The pieces of TrackPieces, in its order.
                    if (rails & 1) away = min(away, Along(spot, west, east));
                    if (rails & 2) away = min(away, Along(spot, south, north));
                    if (rails & 4) away = min(away, Along(spot, north, east));
                    if (rails & 8) away = min(away, Along(spot, north, west));
                    if (rails & 16) away = min(away, Along(spot, south, west));
                    if (rails & 32) away = min(away, Along(spot, south, east));
                    colour = lerp(colour, half3(0.33, 0.27, 0.22), Strip(away, 0.17, pixel));
                }

                // From far off a pixel takes in many tiles, which would sparkle one by one.
                half3 wide = SAMPLE_TEXTURE2D_GRAD(_Flat, sampler_Flat, (place - _Page.xy) / _Page.z,
                    across / _Page.z, down / _Page.z).rgb;
                colour = lerp(colour, wide, saturate(pixel * 2 - 0.7));
                return half4(SunLit(colour, input.positionWS, input.normalWS), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment

            half4 Fragment(Varyings input) : SV_Target
            {
                CutDrawn(input.positionCS.xy, input.positionWS.xz);
                return input.positionCS.z;
            }
            ENDHLSL
        }
    }
}
