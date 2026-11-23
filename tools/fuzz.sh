#!/usr/bin/env bash
# Runs the SharpFuzz harness. The seeded pass needs no AFL: it replays the committed corpus,
# mutates it, feeds random bytes to every target, and checks the allocation bound. Set
# FUZZ_AFL_SECONDS to also run AFL when afl-fuzz is installed. Crash files land in
# artifacts/fuzz/crashes and belong in tests/RotMud.Tests.Security/Fuzz/Corpus.
set -euo pipefail

root=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd)
dotnet=${DOTNET:-dotnet}
out=$root/artifacts/fuzz
iterations=${FUZZ_ITERATIONS:-2000}
seed=${FUZZ_SEED:-1}
afl_seconds=${FUZZ_AFL_SECONDS:-}
bin=$root/tests/RotMud.Fuzz/bin/Release/net10.0

cd "$root"
"$dotnet" tool restore
"$dotnet" build "$root/tests/RotMud.Fuzz/RotMud.Fuzz.csproj" -c Release --nologo

"$dotnet" "$bin/RotMud.Fuzz.dll" --seeded "$iterations" "$seed"

if [[ -z "$afl_seconds" ]]; then
    echo "fuzz: seeded pass only; set FUZZ_AFL_SECONDS to add an AFL run"
    exit 0
fi

if ! command -v afl-fuzz >/dev/null; then
    echo "fuzz: FUZZ_AFL_SECONDS is set but afl-fuzz is not installed" >&2
    exit 1
fi

mkdir -p "$out/findings"
"$dotnet" sharpfuzz "$bin/RotMud.IO.dll" RotMud.IO
"$dotnet" sharpfuzz "$bin/RotMud.Commands.dll" RotMud.Commands
"$dotnet" sharpfuzz "$bin/RotMud.Server.dll" RotMud.Server

AFL_I_DONT_CARE_ABOUT_MISSING_CRASHES=1 AFL_SKIP_CPUFREQ=1 \
    afl-fuzz -i "$root/tests/RotMud.Tests.Security/Fuzz/Corpus" \
             -o "$out/findings" -V "$afl_seconds" \
             -- "$dotnet" "$bin/RotMud.Fuzz.dll" @@
