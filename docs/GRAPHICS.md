# Graphics guide

What we learned from [SovietGFX](https://github.com/Wirpy/SovietGFX), and how it applies here.
SovietGFX is a base graphics set for OpenTTD, made with Claude. It redraws about 4,000 sprites,
most of them from Blender models written as Python scripts. Its own guide is
[docs/THEMING.md](https://github.com/Wirpy/SovietGFX/blob/master/docs/THEMING.md). Read at commit `f9892b0`.

The big difference: SovietGFX turns 3D models into flat sprites for a fixed camera. UnityTTD draws
in 3D, with a camera that turns. Its models and habits help us; its sprite steps do not.

## The look

wirpy's rule: every model is designed after its OpenGFX / OpenTTD sprite, with the same shape, parts and
colours. It is modelled cleanly and finished on every side. SovietGFX shows how to model; its Soviet
designs do not go into the game in place of OpenGFX's.

wirpy chose textured models over plain colours: small, sharp pixel textures in the sprite's own colours.
They are built by the scripts in `tools/models`. `kit.py` has the shapes, `textures.py` the patterns, and
`buildings.py`, `industries.py`, `vehicles.py`, `engines.py`, `trees.py`, `transport.py`, `bridges.py`,
`headquarters.py` and `scenery.py` the models. `build.py` writes what the game reads.
What a truck or wagon carries is always a separate model.

OpenGFX's six company blues are marked in the textures with alpha 192, so that the game can recolour them.
Use those blues only for things that should take the company's colour.

## What we could reuse

SovietGFX is GPL version 2, like this repository, so its models and scripts may be used here if we
credit "SovietGFX by Hexperience, based on OpenGFX", keep the licence, and note what we changed.

Twelve models were built with Blender 5.3 (`pip install bpy`) and looked at from two opposite sides.
All built without changes. None has been tried in Unity.

| Model | Triangles | Usable from every side? |
|---|---|---|
| Bus (`veh.py`, ikarus260) | 3,320 | Yes |
| Coal lorry (`trucks.py`, kamaz) | 4,122 | Yes |
| Steam engine (`rail_loco.py`, er) | 5,644 | Yes |
| Coal wagon (`rail.py`, coal) | 2,180 | Yes |
| Cooling tower | 4,216 | Yes, plainer behind |
| Mine headframe | 2,692 | Yes, plainer behind |
| Five-storey block, two-storey house, cottage | 548 to 3,804 | No: no windows on the two back walls |
| Birch, oak, spruce | 26,196 to 107,668 | Yes, but far too heavy |

For comparison, the vehicles carved from OpenGFX sprites in PR 7 have 924 to 1,624 triangles.

To bring a model into the game:

- **Join it into one mesh.** Each window is a separate object (46 to 295 in the houses tested).
- **Carry the colours over.** Materials are Blender node graphs, which Unity cannot read. Use one
  plain colour per face, or bake a texture.
- **Give buildings all four walls.** `kit.windows()` and `kit.bands()` only decorate the +X and +Y walls.
- **Make light trees.** Keep the trunk and crown shape with far fewer leaf clumps, or use cut-outs far away.
- **Choose the mood in one place.** `kit.grade()` greys every colour. With it off, the models look bright.
- **Replace magenta** (`#a800a8`) with the company colour, as a separate material.
- **Convert the scale.** Their tile is 16 units wide, with z up. Ours is 1 unit wide, with y up. Even-numbered
  directions in `rail.py` are stretched by 1.41 for the sprite camera, so build with an odd `dir`.

## Rules worth following

1. **Look at it in the running game before calling it done.** Their bugs looked fine on sheets and stills:
   flicker, wrong lanes, mirrored signals, rails that stepped at crossings.
2. **Do not replace something with something worse.** Keep the old graphic until the new one is clearly better.
3. **Build one shape once.** Crossings, bridges and stations must use the plain track's own code. Their
   copied crossing sat half a metre low.
4. **Use one tree for the whole game**, so parks and industries match the forest.
5. **Change light and colours before shapes.** Most of the mood comes from there.
6. **Face signals the right way.** The lamps face the train they protect. Check each direction against
   OpenTTD, and make signal types easy to tell apart.
7. **Start smoke at the chimney.** Keep the smoke position with the model, not in the industry code.
8. **Make slopes readable on bare ground**, not only on grass. They still have this problem.
9. **Do not use a one-off landmark for something towns build often.**
10. **Check that you are testing the newest build.** Old builds fooled them twice.
11. **Say openly that AI helped make the graphics**, and call early releases 0.x.

## Things to check in our game

- **Shimmer when zoomed out.** They needed calm, separate water pictures for distant views. Our grass and
  water have mipmaps (smaller copies for distance) with point filtering. The textured models fade to each
  texture's average colour far away (`Painted.shader`); check that this is enough.
- **Light on the models.** `Painted.shader` uses the scene's sun and adds a little light to shaded sides
  (`_Fill`). Check the brightness beside the ground, and that see-through leaves cast proper shadows.
- **Flat surfaces fighting.** Ground, ballast, road and rails need clearly different heights.

## What does not apply

Palettes, sprite offsets, bounding boxes, redraw flicker, junction overlay order, GRF building and
BaNaNaS releases all belong to OpenTTD's 2D drawing.

## Rendering

The game uses Unity's Universal Render Pipeline (URP) with Forward+ and the GPU Resident Drawer. Its
shaders are written for URP: `Models/Painted`, `Plain/Plain`, `OpenGFX/Cutout` and `OpenGFX/Billboard` under `Assets/Resources`.
The sun's light and shadows are in `Assets/UnityTTD/Shaders`. A new shader needs `ShadowCaster` and
`DepthOnly` passes that cut away the same pixels as its colour pass, and the DOTS instancing pragmas.
The colour space stays Gamma.

## Large maps from far off

Beyond the squares of tiles drawn in full, a large map is shown by one sheet with the real hills
(`WorldView.Far.cs`), with trees as pictures and houses as boxes (`WorldView.FarThings.cs`). Their
pictures, sizes and colours are made from the models and ground textures by `tools/gfx/far.py`:
run it again after `tools/models/build.py` or a change to a ground picture.
