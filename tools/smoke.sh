#!/usr/bin/env bash
# The smoke gate: one session against the real endpoint, booted on an ephemeral port with a
# throwaway database, and nothing kept afterwards. It is the check to run after a build, before a
# deploy, or when something feels wrong, because it either passes in seconds or names the check
# that failed.
#
#   tools/smoke.sh                          one pass, nothing kept
#   tools/smoke.sh --release                the release gate: apply the shipped migrations to a
#                                           throwaway copy of a database, then the same pass
#   tools/smoke.sh --release --database P   seed that copy from the database at P
#   tools/smoke.sh --check                  only verify k6 is installed and every script inspects
#   tools/smoke.sh --help                   print this text
#
# Everything else is passed to tools/k6.sh, which owns the server boot, the health wait, the SIGTERM
# and the teardown.
#
# The release variant is the upgrade a deploy does before it serves a player: the copy is made with
# SQLite's own backup, `--migrate up` applies whatever the shipped scripts add to it, `--migrate
# status` has to agree that nothing is pending, and only then does the server boot against it. The
# source file is never handed to the server and never written, so pointing this at a production
# backup is safe.
#
# The run has a wall-clock budget, MUD_SMOKE_BUDGET seconds (60): the boot, the scenario, and the
# teardown have to fit inside it, because a liveness check that takes a minute is waiting on
# something rather than checking anything. The Release build is timed and reported separately and is
# not part of the budget, since `dotnet build RotMud.slnx` is the gate for that.
set -euo pipefail

root=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd)
dotnet=${DOTNET:-dotnet}
budget=${MUD_SMOKE_BUDGET:-60}
server=$root/src/RotMud.Server/bin/Release/net10.0/RotMud.Server.dll
release=0
source_db=""

usage() {
    echo "usage: tools/smoke.sh [--release [--database PATH]] [--check]" >&2
}

while [[ $# -gt 0 ]]; do
    case $1 in
        --release)
            release=1
            shift
            ;;
        --database)
            if [[ $# -lt 2 ]]; then
                echo "smoke: --database needs a path" >&2
                exit 2
            fi

            source_db=$2
            shift 2
            ;;
        --check)
            exec "$root/tools/k6.sh" --ephemeral smoke --check
            ;;
        --help | -h)
            usage
            exit 0
            ;;
        *)
            echo "smoke: unknown option $1" >&2
            usage
            exit 2
            ;;
    esac
done

if [[ -n $source_db && $release -eq 0 ]]; then
    echo "smoke: --database seeds the copy the --release variant runs against; add --release" >&2
    exit 2
fi

if [[ -n $source_db && ! -f $source_db ]]; then
    echo "smoke: no database at $source_db" >&2
    exit 2
fi

work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT

started=$SECONDS

"$dotnet" build "$root/src/RotMud.Server/RotMud.Server.csproj" -c Release --nologo \
    >"$work/build.log" 2>&1 || {
    echo "smoke: the server did not build:" >&2
    tail -20 "$work/build.log" >&2
    exit 1
}

built=$SECONDS
echo "smoke: built the host in $((built - started))s"

copy=$work/rotmud.db
args=(--ephemeral smoke)

if [[ $release -eq 1 ]]; then
    if [[ -n $source_db ]]; then
        python3 - "$source_db" "$copy" <<'PY'
import sqlite3
import sys

source, target = sys.argv[1], sys.argv[2]

# SQLite's own backup API rather than cp: a live file's latest commits can still be in its write
# ahead log, so the copy a release gate migrates has to be the database rather than the tail of it.
with sqlite3.connect(source) as reader, sqlite3.connect(target) as writer:
    reader.backup(writer)
PY
        echo "smoke: copied $source_db to a throwaway copy"
    else
        echo "smoke: no --database, so the throwaway copy starts empty"
    fi

    migrate() {
        RotMud__DatabasePath="$copy" Logging__LogLevel__Default=Warning \
            "$dotnet" "$server" --migrate "$@"
    }

    echo "smoke: applying the shipped migrations to the copy"

    if ! migrate up; then
        echo "smoke: the shipped migrations did not apply to the copy" >&2
        exit 1
    fi

    # up prints what it applied; status is what says the ledger and the shipped scripts agree, which
    # is the same pair of checks the next boot makes.
    if ! ledger=$(migrate status); then
        echo "smoke: --migrate status refused the copy" >&2
        exit 1
    fi

    echo "$ledger"

    if [[ $ledger != *" 0 pending."* ]]; then
        echo "smoke: the copy is not at the newest shipped version after --migrate up" >&2
        exit 1
    fi

    # A migration that dropped rows boots a fresh session happily, so the copy is counted against
    # the source before the server is allowed to serve it.
    if [[ -n $source_db ]]; then
        python3 - "$source_db" "$copy" <<'PY'
import sqlite3
import sys

source, target = sys.argv[1], sys.argv[2]


def characters(path):
    try:
        with sqlite3.connect(path) as connection:
            return connection.execute('select count(*) from characters').fetchone()[0]
    except sqlite3.Error:
        return None


before, after = characters(source), characters(target)

if before is None or after is None:
    raise SystemExit(0)

if after < before:
    print(
        f'smoke: the copy holds {after} characters, fewer than the {before} the source has',
        file=sys.stderr,
    )
    raise SystemExit(1)

print(f'smoke: the copy holds {after} characters, {before} of them in the source')
PY
    fi

    args+=(--database "$copy")
fi

set +e
"$root/tools/k6.sh" "${args[@]}"
exit_code=$?
set -e

ran=$(($SECONDS - built))

if [[ $exit_code -eq 0 && $ran -gt $budget ]]; then
    echo "smoke: the run took ${ran}s, over the ${budget}s budget" >&2
    exit_code=1
fi

if [[ $exit_code -eq 0 ]]; then
    echo "smoke: passed in ${ran}s of a ${budget}s run budget"
else
    echo "smoke: failed (exit $exit_code) after ${ran}s of a ${budget}s run budget" >&2
fi

exit $exit_code
