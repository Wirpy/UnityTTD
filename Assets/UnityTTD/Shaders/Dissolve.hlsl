// Dithered fading between a square of tiles drawn in full and the far land it takes the place
// of. Both go by the same pattern, one keeping the pixels the other leaves.
#ifndef UNITYTTD_DISSOLVE_INCLUDED
#define UNITYTTD_DISSOLVE_INCLUDED

// A number from 0 to just under 1 that differs from each screen pixel to the next.
float Turn(float2 screen)
{
    return frac(52.9829189 * frac(dot(floor(screen), float2(0.06711056, 0.00583715))));
}

// Leaves out this share of the pixels of something drawn in full: 0 none, 1 all.
void Dissolve(float2 screen, float gone)
{
    if (gone > 0) clip(1 - gone - Turn(screen) - 0.001);
}

#endif
