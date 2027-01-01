# NewGRF to 3D

Turns the vehicles of an OpenTTD NewGRF into 3D models. It reads the `.grf` itself (or the `.tar`
the game downloads it as), so no source files are needed.

    pip install numpy pillow
    python3 convert.py Road_Hog-1.4.1.tar --list              # what is in it
    python3 convert.py Road_Hog-1.4.1.tar --out out           # 10 vehicles spread over the set
    python3 convert.py Road_Hog-1.4.1.tar --out out --pick Highgate Powerstock 590
    python3 convert.py Road_Hog-1.4.1.tar --out out --all

On Windows the game keeps downloaded sets in `Documents\OpenTTD\content_download\newgrf`.

## What comes out

- One `.glb` per vehicle, trailers included. y is up, z forward, one unit is one tile. Colours are on
  the corners, and company colours are materials of their own. It does not depend on a renderer.
- `vehicles.json`: names, speed, power, weight, capacity, year, and the set's licence line.
- `sheet.jpg`: each sprite beside its model, plus two sides the set never drew.

## How good it is

The models are voxel drafts carved from the eight views, not finished models.

| Kind | Tried with | Result |
|---|---|---|
| Trains | Iron Horse 4.31 | Good |
| Buses, trucks, trams | Road Hog 1.4.1 | Good |
| Ships | SHARK 1.0 | Shape right, surfaces noisy, masts lost |
| Aircraft | RAV8 1.00 | Rough: wings are lumpy |

"Outline match" in the output is how well the model's outline covers the drawings (100% is exact).

## What it does not do

- Only vehicles. No houses, industries, stations or scenery yet.
- It does not run the whole NewGRF language: parameter checks are ignored, and graphics that depend
  on the running game are taken for a new vehicle on its own, fully loaded. Wagon overrides are left out.
- Figures that the set works out while the game runs (often cost, sometimes power) are missing or wrong.
- Thin things such as tram poles and masts are carved away.

## Licence

A model made from a set's pictures is covered by that set's licence. Share it only if the licence
allows that. The four sets above are only test input; none of their art is in this repository.

`dos_palette.png` comes from OpenGFX and `windows_palette.png` lists the colours in OpenTTD's
`docs/palettes/openttd.gpl`. The reader was written by looking at how OpenTTD treats the file
format; none of its code is used.
