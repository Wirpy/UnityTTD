# Graphics

`atlas*.png` and `sprites.json` are cut from [OpenGFX](https://github.com/OpenTTD/OpenGFX),
copyright the OpenGFX team, under the GNU GPL version 2 (see `LICENSE` in the root of this
repository). OpenGFX's readme lists the contributors. Do not edit these files by hand;
rebuild them with `tools/gfx/build.sh`.
`houses.json` (block shapes for 35 houses) comes from `tools/gfx/houses.py`. The game reads
`models.bytes`, `houses.png`, `palette.png` and the ground pictures `grass.png`, `water.png`,
`rough.png`, `rocks.png` and `field1.png` to `field4.png` (farmland), written by `tools/gfx/meshes.py`.

`effects.png` (smoke, sparks and explosions) and `icons.png` (the game's buttons) are cut from
OpenGFX by `tools/gfx/interface.py`, with their lists `effects.txt` and `icons.txt`.
So is `vehicles.png` (vehicles seen from the side, with the parts that take the company's colour
as grey pictures of their own), with its list `vehicles.txt`. Where two
buttons would look alike, a second OpenGFX picture is laid in the corner of one.

`stone.png` (the rock on the sides of foundations) is our own pattern, made by `tools/gfx/stone.py`.
`crag.png` (the bare rock of mountain tops), `bog.png` and `heath.png` are our own patterns over
OpenGFX's grass, made by `tools/gfx/wild.py`.
`reeds.png` and `heather.png` are our own drawings by the same script.
