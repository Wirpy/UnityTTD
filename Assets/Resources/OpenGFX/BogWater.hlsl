// The water that lies in bogs, for the ground drawn in full and from far off. Where it lies comes
// from BogPools.cs; what it looks like from the game's own water picture.
#ifndef UNITYTTD_BOG_WATER_INCLUDED
#define UNITYTTD_BOG_WATER_INCLUDED

// Tiles along a side of the square that the pools repeat over, and how water keeps back from the
// bog's border and wanders where it is cut off: all as in BogPools.cs.
#define BOG_SPAN 32.0
#define BOG_KEEP 0.85
#define BOG_SHRINK 3.0
#define BOG_WANDER 0.32
#define BOG_THIN 0.14

TEXTURE2D(_BogPools);
SAMPLER(sampler_BogPools);
TEXTURE2D(_BogWaterPicture);
// Read with sampler_PointRepeat, which the render pipeline declares.
float4 _BogSlide;

// Open water: how far the tiles lie from land (red, as WorldView.Water.cs measures it), and
// which tiles are bog (green).
TEXTURE2D(_WaterShore);
SAMPLER(sampler_WaterShore);
float4 _WaterShoreScale;

// How far into the bog a place lies: 0.5 at its border, 1 in the middle of a tile of it.
float BogReach(float2 place)
{
    float2 noise = float2(
        SAMPLE_TEXTURE2D_LOD(_BogPools, sampler_BogPools, place * 0.5 / BOG_SPAN, 0).g,
        SAMPLE_TEXTURE2D_LOD(_BogPools, sampler_BogPools, (place.yx * 0.5 + float2(11.3, 5.7)) / BOG_SPAN, 0).g);
    float2 moved = place + clamp((noise - 0.5) * 3, -1, 1) * BOG_WANDER;
    return SAMPLE_TEXTURE2D_LOD(_WaterShore, sampler_WaterShore, moved * _WaterShoreScale.xy, 0).g;
}

// Tiles from the nearest shore of a bog's pool, above 0 in the water.
float BogShore(float2 place, float2 across, float2 down)
{
    float pool = (SAMPLE_TEXTURE2D_GRAD(_BogPools, sampler_BogPools, place / BOG_SPAN, across / BOG_SPAN, down / BOG_SPAN).r - 0.5) * 2;
    float within = BogReach(place) - BOG_KEEP;
    // A pool cut down to less than BOG_THIN across is left out: it would be all bank.
    float sliver = (max(pool, 0) + within - BOG_THIN) * BOG_SHRINK * 4;
    return min(pool, min(within * BOG_SHRINK, sliver));
}

// A place moved to the middle of its square of the game's pictures' pixels.
float2 PixelPlace(float2 world)
{
    return (floor(world * 32) + 0.5) / 32;
}

// The steps of depth, by the tiles from the shore: the colour of the water itself at the edge.
half WaterStep(float shore, float first, float second)
{
    return shore > second ? 0.62 : shore > first ? 0.8 : 1;
}

half OpenWaterShade(float2 world)
{
    float2 place = PixelPlace(world);
    float shore = SAMPLE_TEXTURE2D_LOD(_WaterShore, sampler_WaterShore, place * _WaterShoreScale.xy, 0).r * 255 / 64 - 0.5;
    // Uneven, so that the steps do not follow the tiles too closely.
    shore += (SAMPLE_TEXTURE2D_LOD(_BogPools, sampler_BogPools, place / BOG_SPAN, 0).g - 0.5) * 0.3;
    return WaterStep(shore, 0.14, 0.34);
}

half3 BogWaterColour(float2 place, float2 across, float2 down)
{
    return SAMPLE_TEXTURE2D_GRAD(_BogWaterPicture, sampler_PointRepeat, frac(place + _BogSlide.xy), across, down).rgb;
}

// From far off only how much of the place is water is left.
half3 BogFar(half3 ground, float2 place, float2 across, float2 down)
{
    float share = SAMPLE_TEXTURE2D_GRAD(_BogPools, sampler_BogPools, place / BOG_SPAN, across / BOG_SPAN, down / BOG_SPAN).a;
    return lerp(ground, BogWaterColour(place, across, down) * 0.85, share * smoothstep(BOG_KEEP - 0.1, BOG_KEEP + 0.1, BogReach(place)));
}

#endif
