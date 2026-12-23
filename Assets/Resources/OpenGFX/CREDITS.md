# Graphics

`atlas*.png` and `sprites.json` are cut from [OpenGFX](https://github.com/OpenTTD/OpenGFX),
copyright the OpenGFX team, under the GNU GPL version 2 (see `LICENSE` in the root of this
repository). OpenGFX's readme lists the contributors. Do not edit these files by hand;
rebuild them with `tools/gfx/build.sh`.
`houses.json` (block shapes for 35 houses) comes from `tools/gfx/houses.py`. The game reads
`models.bytes`, `houses.png` and `palette.png`, written by `tools/gfx/meshes.py`.
