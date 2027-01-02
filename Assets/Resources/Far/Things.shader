// The simple trees and houses that stand beyond where tiles are drawn in full: a tree is a flat
// picture turned to the camera, a building a box. A vertex colour with no alpha marks a tree, and
// the alpha of a box says what it is. It is in Resources so that builds include it.
Shader "UnityTTD/Far things"
{
    Properties
    {
        _MainTex ("Pictures of trees", 2D) = "white" {}
        _Distant ("1 for the layer beyond the nearer one", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" "DisableBatching" = "True" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Assets/Resources/Far/Far.hlsl"

        TEXTURE2D(_MainTex);
        SAMPLER(sampler_MainTex);

        // Set by the game, 1 for shown and 0 for hidden: trees, houses and industries, stations and
        // depots, statues and masts.
        float4 _FarShown;
        // Set by the game: the time now, and when a block of these was first made.
        float _FarNow;
        float _Born;
        // Set by the game: when each block of the nearer layer was made, one pixel for each.
        TEXTURE2D(_FarMade);

        CBUFFER_START(UnityPerMaterial)
            float _Distant;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            half4 colour : COLOR;
            float2 uv : TEXCOORD0;
            // How far a tree's corner lies from its foot, across and up the screen.
            float2 offset : TEXCOORD1;
            // The middle of the tile it stands on.
            float2 foot : TEXCOORD2;
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            half4 colour : COLOR;
            float2 uv : TEXCOORD0;
            float3 positionWS : TEXCOORD1;
            float2 foot : TEXCOORD2;
            // 1 where it stands whole, falling to 0 as it is left out.
            float keep : TEXCOORD3;
        };

        Varyings Shaped(Attributes input, bool shadow)
        {
            Varyings output = (Varyings)0;
            float3 at = TransformObjectToWorld(input.positionOS.xyz);
            bool tree = input.colour.a < 0.5;
            // Each goes at a distance of its own, so that they thin out and end in no line.
            float3 foot = float3(input.foot.x, at.y, input.foot.y);
            float goes = 0.125 + 0.875 * Hash(input.foot + (tree ? input.positionOS.xz : 0));
            float stays = saturate((goes - Farness(foot)) * 8);
            if (_Distant > 0.5)
            {
                // The distant layer comes as the nearer one goes, and stays until that one is there.
                float made = _FarMade.Load(int3(floor(input.foot / _FarRange.z), 0)).r;
                output.keep = 1 - stays * saturate((_FarNow - made) * 8);
            }
            else output.keep = stays * saturate((_FarNow - _Born) * 8);
            bool gone = output.keep <= 0 || (tree ? _FarShown.x : input.colour.a > 0.9 ? _FarShown.y
                : input.colour.a > 0.7 ? _FarShown.z : _FarShown.w) < 0.5;
            if (tree)
            {
                at += UNITY_MATRIX_V[0].xyz * input.offset.x + UNITY_MATRIX_V[1].xyz * input.offset.y;
                // Brought towards the camera, so that the ground does not cut off its foot.
                if (!shadow) at += normalize(_WorldSpaceCameraPos - at) * 0.4;
            }
            output.positionWS = at;
            output.positionCS = gone ? float4(0, 0, 0, 0) : TransformWorldToHClip(at);
if (shadow)
            {
            // Seen from the sun, which turns a tree's picture to face it.
            #if UNITY_REVERSED_Z
            output.positionCS.z = min(output.positionCS.z, output.positionCS.w * UNITY_NEAR_CLIP_VALUE);
            #else
            output.positionCS.z = max(output.positionCS.z, output.positionCS.w * UNITY_NEAR_CLIP_VALUE);
            #endif
            }
            output.colour = input.colour;
            output.uv = input.uv;
            output.foot = input.foot;
            return output;
        }

        Varyings Vertex(Attributes input) { return Shaped(input, false); }

        half4 Surface(Varyings input)
        {
            CutDrawn(input.positionCS.xy, input.foot);
            clip(input.keep - Turn(input.positionCS.xy) - 0.001);
            if (input.colour.a > 0.5) return input.colour;
            half4 colour = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
            clip(colour.a - 0.4);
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
            #pragma target 3.5
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Assets/UnityTTD/Shaders/SunLight.hlsl"

            half4 Fragment(Varyings input) : SV_Target
            {
                half4 colour = Surface(input);
                // A tree's picture has its light and shade painted in.
                float3 normal = float3(0, 1, 0);
                if (input.colour.a > 0.5)
                {
                    normal = normalize(cross(ddy(input.positionWS), ddx(input.positionWS)));
                    if (dot(normal, _WorldSpaceCameraPos - input.positionWS) < 0) normal = -normal;
                }
                // A model drawn in full has windows, eaves and its own shade, and so looks darker than
                // its average colours on plain faces. Bring these down to match.
                colour.rgb *= input.colour.a > 0.5 ? 0.7 : 0.9;
                // The little fill is as the models near by have.
                return half4(SunLit(colour.rgb, input.positionWS, normal) + colour.rgb * 0.12, 1);
            }
            ENDHLSL
        }

        Pass
        {
            // Near by they throw shadows, as what is drawn in full does.
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex ShadowVertex
            #pragma fragment Fragment
            #pragma target 3.5

            Varyings ShadowVertex(Attributes input) { return Shaped(input, true); }

            half4 Fragment(Varyings input) : SV_Target
            {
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

            half4 Fragment(Varyings input) : SV_Target
            {
                Surface(input);
                return input.positionCS.z;
            }
            ENDHLSL
        }
    }
}
