---
name: game-graphics
description: Make, change or review UnityTTD's 3D graphics (houses, vehicles, trees, track, stations, industries, ground, water, light). Use before modelling anything new, converting an OpenGFX sprite, reusing a SovietGFX model, or fixing something that looks wrong.
---

# UnityTTD graphics

Read `docs/GRAPHICS.md` first. If `tools/gfx` exists, read the notes at the top of its scripts too.

## Before you model
1. Look up how OpenTTD draws and places the thing. Do not copy or translate its source code.
2. Look for an existing shape to build on: this repository first, then SovietGFX's `tools/sgfx/models`.
3. Keep to the look wirpy has chosen. Ask before changing it.

## While you model
- Write models as scripts, so they can be rebuilt.
- Model every side: the camera turns.
- Build shared shapes (track, road, trees, wheels) once and call them everywhere.
- Keep the company colour as its own material.
- Join each model into one mesh, and report its triangle count. Trees must be very light.
- Credit reused OpenGFX or SovietGFX work in a `CREDITS.md` beside the files. Both are GPL version 2.

## Before you call it done
- Look at it from all four sides, up close and zoomed out.
- Compare it with what it replaces. If it is not clearly better, keep the old one.
- Check what applies: vehicles in their lane and facing forward, rails meeting at crossings and
  bridges, signals facing the train they protect, smoke at the chimney, slopes readable, no shimmer.
- Say plainly what was checked in Unity and what was only seen in a preview.
