#!/usr/bin/env bash
# Regenerates the reflection-free member registry from the curated type list.
set -euo pipefail

root=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd)

exec "${DOTNET:-dotnet}" run --project "$root/tools/ScriptRegistryGenerator" -- \
    "$root/src/RotMud.Server/Scripting/MemberRegistry.Generated.cs" \
    "$root/src/RotMud.Server/Scripting/MemberRegistry.Types.txt"
