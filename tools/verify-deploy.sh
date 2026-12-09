#!/usr/bin/env bash
# Proves that a release bundle boots on its own.
#
#   tools/verify-deploy.sh                  package in the pinned Debian image, then verify it
#   tools/verify-deploy.sh --native         package on this host, then verify it
#   tools/verify-deploy.sh --archive FILE   verify an archive package.sh already wrote
#   tools/verify-deploy.sh --bundle DIR     verify a directory already in the release shape
#   tools/verify-deploy.sh --keep           leave the bundle and its log behind
#
# Why a temporary root: the host resolves every relative path against the directory holding
# RotMud.slnx, so a publish left beside this repository boots from the repository's own content/
# and hides whatever the release forgot to ship. The bundle is therefore unpacked under a temporary
# directory, where no RotMud.slnx and no rot14-src/ sit above it, and the script refuses a bundle
# that has either. What boots here is only what the archive carries.
#
# The run asserts the shipped file list, that /healthz reports the whole corpus, that / serves the
# client, that SIGTERM exits zero, and that the database's WAL and shared-memory files are gone.
#
# Exit codes: 0 verified, 1 failed, 2 bad usage.
set -euo pipefail

root=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd)
rid=${RID:-linux-x64}
archive=
bundle=
port=
timeout=60
stop_timeout=40
expected_areas=62
expected_rooms=4072
mode=package
container=1
keep=0
native=0
rid_given=0
work=
pid=
log=

usage() {
    cat >&2 <<'EOF'
usage: tools/verify-deploy.sh [--native | --archive FILE | --bundle DIR] [options]

Unpacks a release bundle outside the repository, boots it, and asserts what it answers.

  --native           package on this host instead of in the Debian build image
  --archive FILE     verify an archive package.sh already wrote
  --bundle DIR       verify a directory already in the release shape
  --rid RID          runtime identifier for a package (default linux-x64)
  --port N           port for the bundle (default: the first free one from 5199)
  --timeout N        seconds to wait for /healthz (default 60)
  --stop-timeout N   seconds to wait for SIGTERM to finish (default 40)
  --areas N          expected area count (default 62)
  --rooms N          expected room count (default 4072)
  --keep             keep the temporary bundle and its log
EOF
}

die() {
    echo "verify-deploy: $*" >&2
    exit 1
}

while (($#)); do
    case $1 in
        --native)
            native=1
            container=0
            shift
            ;;
        --archive)
            archive=${2:?--archive needs a value}
            mode=archive
            shift 2
            ;;
        --bundle)
            bundle=${2:?--bundle needs a value}
            mode=bundle
            shift 2
            ;;
        --rid)
            rid=${2:?--rid needs a value}
            rid_given=1
            shift 2
            ;;
        --port)
            port=${2:?--port needs a value}
            shift 2
            ;;
        --timeout)
            timeout=${2:?--timeout needs a value}
            shift 2
            ;;
        --stop-timeout)
            stop_timeout=${2:?--stop-timeout needs a value}
            shift 2
            ;;
        --areas)
            expected_areas=${2:?--areas needs a value}
            shift 2
            ;;
        --rooms)
            expected_rooms=${2:?--rooms needs a value}
            shift 2
            ;;
        --keep)
            keep=1
            shift
            ;;
        --help | -h)
            usage
            exit 0
            ;;
        *)
            echo "verify-deploy: unknown argument '$1'" >&2
            usage
            exit 2
            ;;
    esac
done

[[ $mode == package || $rid_given -eq 0 ]] || die "--rid belongs to a package."
[[ $mode == package || $native -eq 0 ]] || die "--native cannot be combined with --archive or --bundle."

# The host's health route reports the corpus as soon as the loop starts, so the probe only needs a
# port nothing else holds. Asking the kernel for a free port needs no tool beyond this shell.
free_port() {
    local candidate

    for candidate in $(seq 5199 5299); do
        if ! (exec 3<>"/dev/tcp/127.0.0.1/$candidate") 2>/dev/null; then
            echo "$candidate"
            return 0
        fi
    done

    return 1
}

tail_log() {
    [[ -n $log && -f $log ]] || return 0

    echo "verify-deploy: log: $log" >&2

    local summary
    summary=$(grep -m 4 -E '^(Unhandled exception|fail:|crit:)|Exception:|Could not find file' "$log" || true)

    if [[ -n $summary ]]; then
        echo "verify-deploy: the first error in the log:" >&2
        printf '%s\n' "$summary" >&2
    fi

    echo "verify-deploy: last 10 lines:" >&2
    tail -10 "$log" >&2
}

# kill -0 still answers for a child that has exited and is waiting to be reaped, so the state comes
# from ps: a Z entry is a corpse, and a missing entry is a process that is gone.
server_alive() {
    local state

    [[ -n $pid ]] || return 1
    state=$(ps -o stat= -p "$pid" 2>/dev/null) || return 1
    [[ -n $state && ${state:0:1} != Z ]]
}

fail() {
    echo "verify-deploy: FAIL $*" >&2
    tail_log
    exit 1
}

pass() {
    echo "verify-deploy: PASS $*"
}

cleanup() {
    local status=$?

    if server_alive; then
        echo "verify-deploy: stopping the server (pid $pid)" >&2
        kill -TERM "$pid" 2>/dev/null || true

        local waited=0
        while server_alive && [[ $waited -lt 10 ]]; do
            sleep 1
            waited=$((waited + 1))
        done

        if server_alive; then
            echo "verify-deploy: the server ignored SIGTERM for 10s; sending SIGKILL (pid $pid)" >&2
            kill -KILL "$pid" 2>/dev/null || true
        fi

        wait "$pid" 2>/dev/null || true
    fi

    pid=

    if [[ -n $work ]]; then
        if [[ $keep -eq 1 ]]; then
            echo "verify-deploy: kept $work" >&2
        else
            rm -rf "$work"
        fi
    fi

    exit "$status"
}

trap cleanup EXIT

if [[ $mode == package ]]; then
    command -v dotnet >/dev/null 2>&1 || die "dotnet is not on PATH."
fi

if [[ $mode == archive ]]; then
    [[ -f $archive ]] || die "$archive does not exist."
    archive=$(cd -- "$(dirname -- "$archive")" && pwd)/$(basename -- "$archive")
fi

if [[ $mode == bundle ]]; then
    [[ -d $bundle ]] || die "$bundle is not a directory."
    bundle=$(cd -- "$bundle" && pwd)
fi

work=$(mktemp -d "${TMPDIR:-/tmp}/rotmud-verify.XXXXXX")
log=$work/server.log

# Package first, unless the operator brought an archive or a directory. The packaging is
# package.sh, so this script cannot drift from the shape a release actually has.
if [[ $mode == package ]]; then
    package_args=(--out "$work/package")

    if [[ $container -eq 0 ]]; then
        package_args=(--native "${package_args[@]}")
    fi

    package_args+=(--rid "$rid")

    "$root/tools/release/package.sh" "${package_args[@]}"

    archive=$(ls -1 "$work"/package/rotmud-*-"$rid".tar.gz 2>/dev/null | head -1)
    [[ -n $archive && -f $archive ]] || die "package.sh wrote no archive under $work/package."
    mode=archive
fi

if [[ $mode == archive ]]; then
    checksum=$archive.sha256

    if [[ -f $checksum ]]; then
        (cd -- "$(dirname -- "$archive")" && sha256sum -c --status "$(basename -- "$checksum")") ||
            die "$archive does not match $checksum."
        pass "checksum matches $(basename -- "$checksum")"
    else
        echo "verify-deploy: $checksum is missing; verifying an unverified archive" >&2
    fi

    bundle=$work/bundle
    mkdir -p "$bundle"
    tar -xzf "$archive" -C "$bundle" --strip-components=1
    pass "unpacked $(basename -- "$archive")"
fi

echo "verify-deploy: bundle $bundle"

# A directory inside this repository is not a bundle: the host would find RotMud.slnx above it and
# resolve content/ against the checkout, so a missing file in the bundle would never show. The same
# goes for the reference tree the port is built from.
ancestor=$bundle
while :; do
    [[ -e $ancestor/RotMud.slnx ]] &&
        die "$bundle sits under $ancestor, where the host would read the repository's content/ instead."
    [[ $ancestor == / ]] && break
    ancestor=$(dirname -- "$ancestor")
done

[[ -e $bundle/rot14-src ]] && die "$bundle carries rot14-src/, which a release must never ship."
pass "no RotMud.slnx above the bundle and no rot14-src inside it"

required=(
    RotMud.Server
    libe_sqlite3.so
    appsettings.json
    LICENSE
    THIRD-PARTY-NOTICES.md
    install.sh
    update.sh
    uninstall.sh
    rotmud-db.sh
    content/area/area.lst
    content/area/olc.hlp
    content/area/help.are
    content/area/group.are
    content/area/rot.are
    content/area/social.are
    content/licensing.are
    content/game-help.are
    content/migrations/0001_initial_schema/up.sql
    content/migrations/0002_seed_characters/up.sql
    content/wwwroot/index.html
    content/wwwroot/style.css
    content/wwwroot/terminal.js
    content/wwwroot/vendor/xterm/xterm.js
    content/wwwroot/vendor/xterm/xterm.css
    content/wwwroot/vendor/xterm/addon-fit.js
    content/wwwroot/vendor/xterm/addon-webgl.js
)

missing=()

for file in "${required[@]}"; do
    [[ -e $bundle/$file ]] || missing+=("$file")
done

((${#missing[@]} == 0)) || die "the bundle is missing ${missing[*]}"

pass "the bundle holds the ${#required[@]} files a deployment needs"

for forbidden in content/data content/logs appsettings.Development.json; do
    [[ -e $bundle/$forbidden ]] && die "the bundle must not contain $forbidden."
done

debug_file=$(find "$bundle" -maxdepth 2 \( -name '*.dbg' -o -name '*.pdb' \) -print -quit)

[[ -z $debug_file ]] || die "the bundle carries debug symbols: $debug_file"
pass "no runtime state and no debug symbols in the bundle"

if [[ -z $port ]]; then
    port=$(free_port) || die "no free port between 5199 and 5299."
fi

echo "verify-deploy: booting $bundle/RotMud.Server on 127.0.0.1:$port"

(
    cd "$bundle"
    exec env ASPNETCORE_URLS="http://127.0.0.1:$port" ./RotMud.Server
) >"$log" 2>&1 &
pid=$!

body=
for ((attempt = 1; attempt <= timeout; attempt++)); do
    if curl -fsS --max-time 2 "http://127.0.0.1:$port/healthz" >"$work/health.json" 2>/dev/null; then
        body=$(cat "$work/health.json")
        break
    fi

    server_alive || fail "the server exited during boot."
    sleep 1
done

[[ -n $body ]] || fail "/healthz did not answer within ${timeout}s."
[[ $body == *'"status":"ok"'* ]] || fail "/healthz answered without status ok: $body"

areas=$(printf '%s' "$body" | grep -o '"areas":[0-9]*' | cut -d: -f2 || true)
rooms=$(printf '%s' "$body" | grep -o '"rooms":[0-9]*' | cut -d: -f2 || true)

[[ -n $areas && -n $rooms ]] || fail "/healthz answered without area and room counts: $body"

listed=$(grep -cvE '^[[:space:]]*(\*|\$|$)' "$bundle/content/area/area.lst" || true)

[[ $areas -eq $listed ]] || fail "area.lst lists $listed files but /healthz reports $areas areas"
[[ $areas -eq $expected_areas ]] || fail "/healthz reports $areas areas; expected $expected_areas"
[[ $rooms -eq $expected_rooms ]] || fail "/healthz reports $rooms rooms; expected $expected_rooms"

pass "/healthz areas=$areas rooms=$rooms"

# The database path in the shipped settings is relative, so the file appearing inside the bundle is
# the proof that the host resolved content/ against the bundle and not against a checkout.
[[ -f $bundle/content/data/rotmud.db ]] ||
    fail "no database at content/data/rotmud.db; the host did not resolve content/ inside the bundle."

grep -qF "Content root path: $bundle" "$log" ||
    fail "the boot log does not name $bundle as the content root."

pass "the database and the content root are inside the bundle"

status=$(curl -s -o /dev/null -w '%{http_code}' --max-time 5 "http://127.0.0.1:$port/" || true)

[[ $status == 200 ]] || fail "/ answered '$status'; the browser client is not being served from content/wwwroot."
pass "/ serves the client"

echo "verify-deploy: sending SIGTERM to pid $pid"

# A stopped server is a child that still answers kill -0 until it is reaped, so the cap polls the
# process state instead. The escalation only fires for a server that is genuinely alive, says so,
# and nothing here is a silent force kill.
(
    waited=0
    while server_alive && [[ $waited -lt $stop_timeout ]]; do
        sleep 1
        waited=$((waited + 1))
    done

    if server_alive; then
        echo "verify-deploy: the server ignored SIGTERM for ${stop_timeout}s; sending SIGKILL" >&2
        kill -KILL "$pid" 2>/dev/null || true
    fi
) &
watcher=$!

kill -TERM "$pid"

status=0
wait "$pid" || status=$?
pid=

kill "$watcher" 2>/dev/null || true
wait "$watcher" 2>/dev/null || true

[[ $status -eq 0 ]] || fail "the server exited $status after SIGTERM; the graceful stop did not finish."

for partner in -wal -shm; do
    [[ -e $bundle/content/data/rotmud.db$partner ]] &&
        fail "content/data/rotmud.db$partner survived the stop; the WAL was not folded."
done

pass "SIGTERM exited zero and folded the WAL"

echo "verify-deploy: verified $(basename -- "${archive:-$bundle}") areas=$areas rooms=$rooms"
