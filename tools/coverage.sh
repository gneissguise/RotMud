#!/usr/bin/env bash
# Runs the five suites under the XPlat coverage collector, merges the Cobertura files with
# ReportGenerator, and fails when a production assembly falls below tools/coverage-floors.json.
set -euo pipefail

root=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd)
dotnet=${DOTNET:-dotnet}
out=$root/artifacts/coverage

# The local tool lookup walks up from the current directory, so resolve the manifest by standing
# in the repository no matter where the script was called from.
cd "$root"
report=$out/report
floors=$root/tools/coverage-floors.json

rm -rf "$out"
mkdir -p "$out/raw"

"$dotnet" tool restore

for suite in Unit Integration E2E Security Performance; do
    echo "== coverage RotMud.Tests.$suite"
    "$dotnet" test --project "$root/tests/RotMud.Tests.$suite/RotMud.Tests.$suite.csproj" \
        --coverage \
        --coverage-output "$out/raw/$suite/coverage.cobertura.xml" \
        --coverage-output-format cobertura \
        --nologo
done

mapfile -t files < <(find "$out/raw" -name coverage.cobertura.xml -print | sort)

if [[ ${#files[@]} -eq 0 ]]; then
    echo "coverage: the collector produced no Cobertura files" >&2
    exit 1
fi

reports=$(IFS=';'; echo "${files[*]}")

"$dotnet" reportgenerator \
    -reports:"$reports" \
    -targetdir:"$report" \
    -reporttypes:"Cobertura;Html" \
    -assemblyfilters:"+RotMud.Core;+RotMud.IO;+RotMud.Commands;+RotMud.Scripting;+RotMud.Server" \
    -filefilters:"-**/obj/**" \
    -verbosity:Warning

python3 "$root/tools/coverage_floors.py" "$report/Cobertura.xml" "$floors"
echo "coverage: report at $report/index.html"
