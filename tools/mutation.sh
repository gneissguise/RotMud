#!/usr/bin/env bash
# Runs the scheduled mutation baseline for RotMud.Core and RotMud.Commands, writes the HTML and
# JSON reports under artifacts/mutation, and fails when a project is below tools/mutation-floors.json.
# Pass --full to mutate the whole project instead of the curated baseline slice. A full run is
# hours of work and belongs on a schedule, never in the fast loop.
set -euo pipefail

root=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd)
dotnet=${DOTNET:-dotnet}
out=$root/artifacts/mutation
full=()

while [[ $# -gt 0 ]]; do
    case $1 in
        --full)
            full=(--mutate "**/*.cs")
            shift
            ;;
        *)
            break
            ;;
    esac
done

cd "$root/tests/RotMud.Tests.Unit"

"$dotnet" tool restore

rm -rf "$out"
mkdir -p "$out/core" "$out/commands"

"$dotnet" stryker \
    --config-file "$root/stryker-config.json" \
    --output "$out/core" \
    "${full[@]}" "$@"

"$dotnet" stryker \
    --config-file "$root/stryker-config.commands.json" \
    --output "$out/commands" \
    "${full[@]}" "$@"

gate=()
if [[ ${#full[@]} -gt 0 ]]; then
    gate=(--no-gate)
fi

python3 "$root/tools/mutation_score.py" "${gate[@]}" "$root/tools/mutation-floors.json" \
    "RotMud.Core=$out/core/reports/mutation-report.json" \
    "RotMud.Commands=$out/commands/reports/mutation-report.json"
echo "mutation: reports at $out/core/reports/mutation-report.html and $out/commands/reports/mutation-report.html"
