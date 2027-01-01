#!/usr/bin/env bash
# Compiles the game's C# against the real libraries of the project's Unity version, without
# Unity being installed or signed in. Catches compile errors only: nothing is run or drawn.
#
# Usage: tools/unity-check.sh
#
# The first run downloads about 5 GB (Unity's editor image from Docker Hub, built by GameCI) and
# keeps about 250 MB of it in $UNITY_CHECK_CACHE (default ~/.cache/unity-check).
# Needs bash 4, curl, tar and python3, on Linux x86-64.
set -euo pipefail
cd "$(dirname "$0")/.."

version=$(sed -n 's/^m_EditorVersion: *//p' ProjectSettings/ProjectVersion.txt | tr -d '\r')
cache=${UNITY_CHECK_CACHE:-$HOME/.cache/unity-check}/$version
data=$cache/opt/unity/Editor/Data

if [ ! -f "$cache/complete" ]; then
    echo "Fetching Unity $version libraries (one time, a few minutes)..."
    rm -rf "$cache"
    mkdir -p "$cache"
    repo=https://registry-1.docker.io/v2/unityci/editor
    token=$(curl -fsS "https://auth.docker.io/token?service=registry.docker.io&scope=repository:unityci/editor:pull" |
        python3 -I -c 'import json,sys; print(json.load(sys.stdin)["token"])')
    get() {
        curl -fsSL -H "Authorization: Bearer $token" \
            -H "Accept: application/vnd.oci.image.index.v1+json, application/vnd.oci.image.manifest.v1+json, application/vnd.docker.distribution.manifest.list.v2+json, application/vnd.docker.distribution.manifest.v2+json" "$@"
    }
    manifest=$(get "$repo/manifests/$version-base-3" | python3 -I -c '
import json, sys
print(next(m["digest"] for m in json.load(sys.stdin)["manifests"] if m["platform"]["architecture"] == "amd64"))')
    # The editor is by far the largest layer.
    layer=$(get "$repo/manifests/$manifest" | python3 -I -c '
import json, sys
print(max(json.load(sys.stdin)["layers"], key=lambda l: l["size"])["digest"])')
    get "$repo/blobs/$layer" | tar -xz -C "$cache" --wildcards \
        '*Editor/Data/Managed/*' '*Editor/Data/NetStandard/*' '*Editor/Data/NetCoreRuntime/*' \
        '*Editor/Data/DotNetSdkRoslyn/*' '*BuiltInPackages/com.unity.modules.*/package.json' \
        '*BuiltInPackages/com.unity.ext.nunit/*'
    touch "$cache/complete"
fi

# This script only knows these three assemblies, editor scripts and the built-in packages.
unknown=$(find Assets -name '*.cs' ! -path 'Assets/UnityTTD/Core/*' ! -path 'Assets/UnityTTD/Game/*' ! -path 'Assets/UnityTTD/Tests/*' \
    ! -path 'Assets/UnityTTD/Editor/*')
unknown+=$(find Assets -name '*.asmdef' ! -name 'UnityTTD.Core.asmdef' ! -name 'UnityTTD.Game.asmdef' ! -name 'UnityTTD.Tests.asmdef')
unknown+=$(grep -o '"com\.[^"]*": *"' Packages/manifest.json | grep -v -e 'com\.unity\.modules\.' -e 'com\.unity\.test-framework' -e 'com\.unity\.render-pipelines\.universal' \
    -e 'com\.unity\.inputsystem' || true)
if [ -n "$unknown" ]; then
    printf 'Teach tools/unity-check.sh about these first, or they go unchecked:\n%s\n' "$unknown" >&2
    exit 1
fi

out=$(mktemp -d)
trap 'rm -rf "$out"' EXIT
standard=$data/NetStandard
common=(-nologo -noconfig -nostdlib -langversion:9.0 -target:library
    "-r:$standard/ref/2.1.0/netstandard.dll"
    "-define:UNITY_6000_3,UNITY_6000_3_OR_NEWER")

# A module that is a package is only there if the manifest lists it. The others are always there.
engine=()
for dll in "$data"/Managed/UnityEngine/UnityEngine.*Module.dll; do
    name=$(basename "$dll" Module.dll)
    name=${name#UnityEngine.}
    package=com.unity.modules.${name,,}
    if [ -d "$data/Resources/PackageManager/BuiltInPackages/$package" ] && ! grep -q "\"$package\"" Packages/manifest.json; then
        continue
    fi
    engine+=("-r:$dll")
done

editor=(-define:UNITY_EDITOR)
for dll in "$data"/Managed/UnityEngine/UnityEditor*.dll; do
    editor+=("-r:$dll")
done

failed=0
compile() {
    local label=$1 assembly=$2 folder=$3
    shift 3
    local sources
    mapfile -t sources < <(find "Assets/UnityTTD/$folder" -name '*.cs' | sort)
    if "$data/NetCoreRuntime/dotnet" "$data/DotNetSdkRoslyn/csc.dll" "${common[@]}" "$@" "-out:$out/$assembly.dll" "${sources[@]}"; then
        echo "OK      $label (${#sources[@]} files)"
    else
        echo "FAILED  $label"
        failed=1
    fi
}

# Core has noEngineReferences, so it gets no Unity libraries.
compile "UnityTTD.Core" UnityTTD.Core Core
# The game is compiled as the editor does it, then as a built game would, with no editor code.
game=("${engine[@]}" "-r:$out/UnityTTD.Core.dll")
compile "UnityTTD.Game in a built game" UnityTTD.Game Game "${game[@]}"
compile "UnityTTD.Game in the editor" UnityTTD.Game Game "${game[@]}" "${editor[@]}"
# Editor scripts have no asmdef, so Unity puts them in an assembly of their own that sees the rest.
if [ -n "$(find Assets/UnityTTD/Editor -name '*.cs' 2>/dev/null)" ]; then
    compile "editor scripts" Assembly-CSharp-Editor Editor "${game[@]}" "${editor[@]}" "-r:$out/UnityTTD.Game.dll"
fi
nunit=$(find "$data/Resources/PackageManager/BuiltInPackages/com.unity.ext.nunit" -name nunit.framework.dll)
compile "UnityTTD.Tests" UnityTTD.Tests Tests "${editor[@]}" -define:UNITY_INCLUDE_TESTS \
    "-r:$out/UnityTTD.Core.dll" "-r:$nunit" "-r:$standard/compat/2.1.0/shims/netfx/mscorlib.dll"
exit $failed
