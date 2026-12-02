#!/usr/bin/env bash
# Runs the RotMud.Tests.Performance allocation budgets, then every BenchmarkDotNet benchmark with
# the short job and compares the results with benchmarks/baselines/benchmarks.json. Pass --no-bench
# to skip the benchmark run, or other arguments to filter dotnet test.
set -euo pipefail

root=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd)
dotnet=${DOTNET:-dotnet}
bench=1

while [[ $# -gt 0 ]]; do
    case $1 in
        --no-bench)
            bench=0
            shift
            ;;
        *)
            break
            ;;
    esac
done

"$dotnet" test \
    --project "$root/tests/RotMud.Tests.Performance/RotMud.Tests.Performance.csproj" \
    --nologo "$@"

if [[ $bench -eq 0 ]]; then
    exit 0
fi

out=$root/artifacts/bench

rm -rf "$out"

"$dotnet" run -c Release --project "$root/benchmarks/RotMud.Benchmarks" -- \
    --filter '*' --job short --exporters json --artifacts "$out"

python3 "$root/tools/bench_compare.py" \
    "$root/benchmarks/baselines/benchmarks.json" \
    "$out"/results/*-report-full-compressed.json
