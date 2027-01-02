// The water that lies in bogs, for the ground drawn in full and from far off. Where it lies comes
// from BogPools.cs; what it looks like from the game's own water picture.
#ifndef UNITYTTD_BOG_WATER_INCLUDED
#define UNITYTTD_BOG_WATER_INCLUDED

// Tiles along a side of the square that the pools repeat over, and how water keeps back from the
// bog's edge: both as in BogPools.cs.
#define BOG_SPAN 32.0
#define BOG_REACH 0.75
#define BOG_RAGGED 1.4
#define BOG_SHRINK 3.0

TEXTURE2D(_BogPools);
SAMPLER(sampler_BogPools);
TEXTURE2D(_BogWaterPicture);
// Read with sampler_PointRepeat, which the render pipeline declares.
float4 _BogSlide;
float _BogTime;

// Tiles from the nearest shore, above 0 in the water. reach is how far into the bog the place is.
float BogShore(float2 place, float reach, float2 across, float2 down)
{
    float2 pool = SAMPLE_TEXTURE2D_GRAD(_BogPools, sampler_BogPools, place / BOG_SPAN, across / BOG_SPAN, down / BOG_SPAN).rg;
    // Ragged only toward the bog's edge: in the middle it would punch holes in the pools.
    float ragged = (pool.g - 0.5) * BOG_RAGGED * saturate((1 - reach) * 4);
    return min((pool.r - 0.5) * 2, (reach + ragged - BOG_REACH) * BOG_SHRINK);
}

// The height of small waves: two sheets of it that pass each other.
float BogRipple(float2 place, float2 across, float2 down)
{
    float2 one = place * 0.21 + float2(0.013, 0.009) * _BogTime;
    float2 two = place.yx * 0.33 - float2(0.011, -0.014) * _BogTime;
    return SAMPLE_TEXTURE2D_GRAD(_BogPools, sampler_BogPools, one, across * 0.21, down * 0.21).g
        + SAMPLE_TEXTURE2D_GRAD(_BogPools, sampler_BogPools, two, across.yx * 0.33, down.yx * 0.33).g;
}

half3 BogWaterColour(float2 place, float2 across, float2 down)
{
    return SAMPLE_TEXTURE2D_GRAD(_BogWaterPicture, sampler_PointRepeat, frac(place + _BogSlide.xy), across, down).rgb;
}

// From far off only how much of the place is water is left.
half3 BogFar(half3 ground, float2 place, float reach, float2 across, float2 down)
{
    float share = SAMPLE_TEXTURE2D_GRAD(_BogPools, sampler_BogPools, place / BOG_SPAN, across / BOG_SPAN, down / BOG_SPAN).a;
    return lerp(ground, BogWaterColour(place, across, down) * 0.9, share * smoothstep(BOG_REACH - 0.1, BOG_REACH + 0.1, reach));
}

#endif
