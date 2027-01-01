// What the game's lit shaders share: the sun, its shadows and the flat sky light, and the
// see-through pattern. Materials' own values are declared by each shader before this is used.
#ifndef UNITYTTD_SUN_LIGHT_INCLUDED
#define UNITYTTD_SUN_LIGHT_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

// Keeps one screen pixel in four, which needs no sorting as glass would. The position is the one
// a fragment shader gets, in pixels.
void SeeThrough(float4 position, half fade)
{
    if (fade > 0.5)
    {
        float2 spot = floor(position.xy);
        clip(fmod(spot.x, 2) + fmod(spot.y, 2) < 0.5 ? 1 : -1);
    }
}

// Matte light from the one directional light and the sky.
half3 SunLit(half3 albedo, float3 positionWS, float3 normalWS)
{
    float3 normal = normalize(normalWS);
    Light sun = GetMainLight(TransformWorldToShadowCoord(positionWS), positionWS, half4(1, 1, 1, 1));
    half3 light = sun.color * (saturate(dot(normal, sun.direction)) * sun.shadowAttenuation * sun.distanceAttenuation);
    return albedo * (light + SampleSH(normal));
}

#endif
