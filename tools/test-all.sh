#!/usr/bin/env bash
# Runs all five suites in the documented order: Unit, Integration, E2E, Security,
# then Performance. Extra arguments are passed to every dotnet test invocation.
set -euo pipefail

root=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd)
dotnet=${DOTNET:-dotnet}

"$dotnet" build "$root/RotMud.slnx" --nologo

for suite in Unit Integration E2E Security Performance; do
    echo "== RotMud.Tests.$suite"
    "$dotnet" test --project "$root/tests/RotMud.Tests.$suite/RotMud.Tests.$suite.csproj" \
        --no-build --nologo "$@"
done
