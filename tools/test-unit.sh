#!/usr/bin/env bash
# Runs the RotMud.Tests.Unit suite. Extra arguments are passed to dotnet test,
# so a focused run is for example: tools/test-unit.sh --filter "Speed=Slow".
set -euo pipefail

root=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd)

exec "${DOTNET:-dotnet}" test \
    --project "$root/tests/RotMud.Tests.Unit/RotMud.Tests.Unit.csproj" \
    --nologo "$@"
