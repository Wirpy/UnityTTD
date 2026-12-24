---
name: game-graphics
description: Make, change or review UnityTTD's 3D graphics (houses, vehicles, trees, track, stations, industries, ground, water, light). Use before modelling anything new, converting an OpenGFX sprite, reusing a SovietGFX model, or fixing something that looks wrong.
---

# UnityTTD graphics

Read `docs/GRAPHICS.md` first. Models are made by the scripts in `tools/models`; read the notes at the top of
them too, and use their shapes, paints and `House` parts.

## Before you model
1. Look up how OpenTTD draws and places the thing. Do not copy or translate its source code.
2. Open its OpenGFX sprite, in every view there is. The model follows that sprite's shape, parts and colours.
3. Look for parts to build on in this repository. SovietGFX's `tools/sgfx/models` shows technique only:
   do not put its designs in the game.

## While you model
- Write models as scripts, so they can be rebuilt.
- Model every side: the camera turns.
- Build shared shapes (track, road, trees, wheels) once and call them everywhere.
- Keep the company colour as its own material.
- Join each model into one mesh, and report its triangle count. Trees must be very light.
- Credit reused OpenGFX or SovietGFX work in a `CREDITS.md` beside the files. Both are GPL version 2.

## Before you call it done
- Look at it from all four sides, up close and zoomed out.
- Put it next to its original sprite, from the same angle: `tools/models/preview.py out.jpg --behind <numbers>`,
  with `--check` to find faces turned inside out.
- Run `tools/models/build.py` and commit what it writes.
- Compare it with what it replaces. If it is not clearly better, keep the old one.
- Check what applies: vehicles in their lane and facing forward, rails meeting at crossings and
  bridges, signals facing the train they protect, smoke at the chimney, slopes readable, no shimmer.
- Say plainly what was checked in Unity and what was only seen in a preview.
