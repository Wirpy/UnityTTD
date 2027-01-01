// What the far land and the things standing on it share.
#ifndef UNITYTTD_FAR_INCLUDED
#define UNITYTTD_FAR_INCLUDED

// Set by the game. How far each square of tiles has come to be drawn in full, one pixel for each.
TEXTURE2D(_FarDrawn);
// The squares across and up the map, and the tiles along a side of one.
float4 _FarSquares;
// Distances from the camera between which trees and houses are left out.
float4 _FarRange;
// The colour of the crowns of a forest.
half4 _FarCanopy;

float Hash(float2 at)
{
    return frac(sin(dot(at, float2(12.9898, 78.233))) * 43758.5453);
}

// Cuts away what lies on a square drawn in full, one pixel after another as the square comes.
void CutDrawn(float2 screen, float2 place)
{
    int2 square = clamp((int2)floor(place / _FarSquares.z), 0, (int2)_FarSquares.xy - 1);
    float drawn = _FarDrawn.Load(int3(square, 0)).r;
    float turn = frac(52.9829189 * frac(dot(floor(screen), float2(0.06711056, 0.00583715))));
    clip(turn - drawn);
}

// 0 near, 1 where no trees or houses stand any more. A picture taken straight down the view,
// without a lens, has no far and near.
float Farness(float3 positionWS)
{
    if (unity_OrthoParams.w > 0.5) return 1;
    return saturate((distance(positionWS, _WorldSpaceCameraPos) - _FarRange.x) / max(1, _FarRange.y - _FarRange.x));
}

#endif
