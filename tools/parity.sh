#!/usr/bin/env bash
# Play one scenario against the original ROT 1.4 engine and the RotMud port, side by side, and
# write a comparison report. This is an on-demand comparison harness, not a gate: no test suite
# starts it, and every suite passes with nothing running.
#
#   tools/parity.sh                 run the scenario from clean state and write artifacts/parity/<time>
#   tools/parity.sh --check         verify docker, compose, dotnet, websocat, python3, and the step file
#   tools/parity.sh --keep          leave both engines running and print their endpoints
#   tools/parity.sh --scenario FILE use another step file
#   tools/parity.sh --out DIR       write the run under another directory
#
# The original engine runs under its own compose project and its own volumes, so the normal
# rotmud-rot14 stack is untouched. Both engines use ephemeral loopback ports. The port uses a
# throwaway SQLite database under the run directory.
set -euo pipefail

root=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd)
docker=${DOCKER:-docker}
dotnet=${DOTNET:-dotnet}
python=${PYTHON:-python3}
websocat=${WEBSOCAT:-websocat}

scenario=$root/tools/parity/scenario.steps
out=""
keep=0
check=0

usage() {
    echo "usage: tools/parity.sh [--check] [--keep] [--scenario FILE] [--out DIR]" >&2
}

while [[ $# -gt 0 ]]; do
    case $1 in
        --check)
            check=1
            shift
            ;;
        --keep)
            keep=1
            shift
            ;;
        --scenario)
            scenario=${2:?--scenario needs a file}
            shift 2
            ;;
        --out)
            out=${2:?--out needs a directory}
            shift 2
            ;;
        -h | --help)
            sed -n '2,20p' "${BASH_SOURCE[0]}" | sed 's/^# \{0,1\}//'
            exit 0
            ;;
        *)
            echo "parity: unknown argument $1" >&2
            usage
            exit 2
            ;;
    esac
done

require() {
    local tool=$1
    if ! command -v "$tool" >/dev/null 2>&1; then
        echo "parity: '$tool' is not on PATH" >&2
        exit 1
    fi
}

if [[ $check -eq 1 ]]; then
    require "$docker"
    require "$dotnet"
    require "$python"
    require "$websocat"
    require curl

    "$docker" compose version >/dev/null
    MUD_ROT14_PROJECT=rotmud-parity-check "$root/tools/rot14-stack.sh" --check
    "$python" "$root/tools/parity/driver.py" --check --scenario "$scenario"
    echo "parity: $dotnet $($dotnet --version 2>/dev/null | head -1)"
    echo "parity: $websocat $($websocat --version 2>/dev/null | head -1)"
    echo "parity: $python $($python --version 2>&1)"
    exit 0
fi

require "$docker"
require "$dotnet"
require "$python"
require "$websocat"
require curl

if [[ ! -f $scenario ]]; then
    echo "parity: no step file at $scenario" >&2
    exit 1
fi

if [[ -z $out ]]; then
    out=$root/artifacts/parity/$(date +%Y%m%d-%H%M%S)
fi

mkdir -p "$out/work" "$out/logs"

pick_port() {
    "$python" - <<'PY'
import socket
s = socket.socket()
s.bind(("127.0.0.1", 0))
print(s.getsockname()[1])
s.close()
PY
}

original_port=$(pick_port)
original_www_port=$(pick_port)
port_port=$(pick_port)
project=rotmud-parity-$(date +%s)-$$
parity_seed=${MUD_PARITY_SEED:-424242}
parity_trace=/opt/rot14/log/parityrng.log

port_pid=""
container=""
started_original=0

stop_port() {
    if [[ -n $port_pid ]] && kill -0 "$port_pid" 2>/dev/null; then
        kill -TERM "$port_pid" 2>/dev/null || true
        for _ in $(seq 1 120); do
            if ! kill -0 "$port_pid" 2>/dev/null; then
                break
            fi
            sleep 0.25
        done
        if kill -0 "$port_pid" 2>/dev/null; then
            kill -KILL "$port_pid" 2>/dev/null || true
        fi
    fi
    port_pid=""
}

copy_original_artifacts() {
    if [[ -z $container ]] || ! "$docker" inspect "$container" >/dev/null 2>&1; then
        return
    fi
    "$docker" cp "$container:/opt/rot14/log" "$out/original-log" >/dev/null 2>&1 || true
    "$docker" cp "$container:/opt/rot14/player/Paritytest" "$out/original-player.txt" >/dev/null 2>&1 || true
}

stop_original() {
    copy_original_artifacts
    if [[ $started_original -eq 1 && $keep -eq 0 ]]; then
        MUD_ROT14_PROJECT=$project MUD_ROT14_PORT=$original_port \
            MUD_ROT14_WWW_PORT=$original_www_port MUD_PARITY_SEED=$parity_seed \
            MUD_PARITY_TRACE=$parity_trace \
            "$root/tools/rot14-stack.sh" down --purge >/dev/null 2>&1 || true
    fi
}

cleanup() {
    local status=$?
    stop_port
    stop_original
    exit "$status"
}

trap cleanup EXIT INT TERM

echo "parity: building the port"
"$dotnet" build "$root/src/RotMud.Server/RotMud.Server.csproj" -c Release --nologo \
    >"$out/logs/build.log" 2>&1 || {
    echo "parity: the port did not build:" >&2
    tail -30 "$out/logs/build.log" >&2
    exit 1
}

echo "parity: starting the original engine on 127.0.0.1:$original_port"
started_original=1
MUD_ROT14_PROJECT=$project MUD_ROT14_PORT=$original_port \
    MUD_ROT14_WWW_PORT=$original_www_port MUD_PARITY_SEED=$parity_seed \
    MUD_PARITY_TRACE=$parity_trace \
    "$root/tools/rot14-stack.sh" up >"$out/logs/original-up.log" 2>&1
container=$("$docker" compose -p "$project" -f "$root/tools/rot14-stack/compose.yaml" ps -q rot14)

echo "parity: starting the port on 127.0.0.1:$port_port"
server=$root/src/RotMud.Server/bin/Release/net11.0/RotMud.Server.dll

ASPNETCORE_ENVIRONMENT=Development \
    RotMud__AllowAnyLogin=false \
    RotMud__ParitySeed="$parity_seed" \
    RotMud__ParityTracePath="$out/logs/port-rng.log" \
    RotMud__DatabasePath="$out/work/rotmud.db" \
    RotMud__AreasDirectory="$root/rot14-src/area" \
    RotMud__AreasListPath="$root/rot14-src/area/area.lst" \
    RotMud__LicensingHelpPath="$root/content/licensing.are" \
    RotMud__ExtraHelpPath="$root/content/game-help.are" \
    RotMud__MigrationsDirectory="$root/content/migrations" \
    Logging__File__Enabled=false \
    "$dotnet" "$server" --urls "http://127.0.0.1:$port_port" \
    >"$out/logs/port-server.log" 2>&1 &
port_pid=$!

ready=""
for _ in $(seq 1 240); do
    if curl -fsS --max-time 2 "http://127.0.0.1:$port_port/healthz" >/dev/null 2>&1; then
        ready=1
        break
    fi
    if ! kill -0 "$port_pid" 2>/dev/null; then
        echo "parity: the port exited before /healthz answered:" >&2
        tail -30 "$out/logs/port-server.log" >&2
        exit 1
    fi
    sleep 0.5
done

if [[ -z $ready ]]; then
    echo "parity: the port did not answer /healthz within 120 seconds" >&2
    tail -30 "$out/logs/port-server.log" >&2
    exit 1
fi

echo "parity: playing the scenario"
status=0
"$python" "$root/tools/parity/driver.py" run \
    --scenario "$scenario" \
    --original "127.0.0.1:$original_port" \
    --port "ws://127.0.0.1:$port_port/ws" \
    --out "$out" \
    --port-db "$out/work/rotmud.db" \
    --websocat "$websocat" || status=$?

copy_original_artifacts

"$python" "$root/tools/parity/driver.py" rng --out "$out" || status=$?

if [[ $keep -eq 1 ]]; then
    echo "parity: keeping both engines"
    echo "parity: original telnet 127.0.0.1:$original_port"
    echo "parity: port         ws://127.0.0.1:$port_port/ws"
    echo "parity: port pid     $port_pid"
    echo "parity: compose project $project"
    echo "parity: stop the original with MUD_ROT14_PROJECT=$project MUD_ROT14_PORT=$original_port MUD_ROT14_WWW_PORT=$original_www_port $root/tools/rot14-stack.sh down --purge"
    trap - EXIT INT TERM
    exit "$status"
fi

stop_port
stop_original
trap - EXIT INT TERM

echo "parity: report $out/report.md"
exit "$status"
