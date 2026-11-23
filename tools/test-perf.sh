#!/usr/bin/env bash
# Runs the RotMud.Tests.Performance suite. Extra arguments are passed to dotnet test,
# so a focused run is for example: tools/test-perf.sh --filter "Speed=Slow".
set -euo pipefail

root=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd)

exec "${DOTNET:-dotnet}" test \
    "$root/tests/RotMud.Tests.Performance/RotMud.Tests.Performance.csproj" \
    --nologo "$@"
