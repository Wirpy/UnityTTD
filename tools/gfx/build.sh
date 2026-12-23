#!/bin/sh
# Rebuild Assets/Resources/OpenGFX from a checkout of OpenGFX.
# Needs gcc, Python 3, and: pip install nml==0.7.6 pillow
#   tools/gfx/build.sh path/to/opengfx
set -e
here=$(cd "$(dirname "$0")" && pwd)
work=$(mktemp -d)
cp -r "$1/." "$work"
cd "$work"
# The Makefile normally fills these in; any value will do for listing sprites.
sed -i 's/{TITLE}/OpenGFX/g; s/{[A-Z_]*VERSION}/1/g' lang/*.lng
gcc -E -C -nostdinc -x c-header -o base.nml ogfx1_base.pnml
nmlc -n -p DOS -l lang --nfo=base.nfo base.nml
python3 "$here/extract.py" . base.nfo "$here/../../Assets/Resources/OpenGFX"
python3 "$here/houses.py"
python3 "$here/vehicles.py"
rm -rf "$work"
