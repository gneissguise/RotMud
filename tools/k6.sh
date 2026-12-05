#!/usr/bin/env bash
# Runs a Grafana k6 scenario against a throwaway server: it builds the host, boots it on an
# ephemeral port with a temporary database, waits for /healthz, runs the scenario, samples the
# process for a memory climb, and stops the server with SIGTERM. The scripts are in tests/k6.
#
#   tools/k6.sh performance   fixed low load, per-command round trip
#   tools/k6.sh load          ramps to 200 concurrent sessions
#   tools/k6.sh stress        arrival-rate staircase; records the highest rate that held
#   tools/k6.sh smoke         one session, one pass, for tools/smoke.sh
#   tools/k6.sh --check       only verify that k6 is installed and every script inspects
#
# Add --prometheus <url> to push the run's metrics to a remote-write receiver as well as printing
# them, which is what tools/k6-stack.sh starts and what the provisioned Grafana dashboard reads. The
# summary, the gates, and the exit code are unchanged; the stack is an addition, never a dependency.
#
# Add --web-dashboard to serve k6's own live UI for the length of the run, which needs no container
# and shows the run while it is happening rather than after it.
#
# Add --ephemeral to keep nothing: the server log and the k6 summary go to the temporary directory
# and are removed with it. tools/smoke.sh uses it, because a smoke run is a confidence check rather
# than a record.
#
# Add --database P to boot against the database at P instead of a fresh one inside the temporary
# directory. The file belongs to the caller: this script never writes to it beyond what the server
# does, and never deletes it. tools/smoke.sh --release uses it to run against a copy it migrated.
#
# The host runs as Development with RotMud:AllowAnyLogin, the same transient login the probe hosts
# use, so a session costs no Argon2id hash and no database write. Point this at a throwaway server
# only: the scenarios churn connections and commands.
#
# The staircase is also the memory gate. The first run of a shape warms the managed heap, which is
# most of the growth a server ever shows, so after the staircase the highest rate that held runs a
# second time and the settled RSS of the two identical runs is compared. Same workload, same
# session count: anything the heap keeps on the second run is a climb.
#
# Environment: MUD_STRESS_STEPS, MUD_STRESS_DURATION, MUD_RSS_GROWTH_MB, MUD_SETTLE_SECONDS.
set -euo pipefail

root=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd)
dotnet=${DOTNET:-dotnet}
out=$root/artifacts/k6
scripts=(performance load stress smoke)
ephemeral=0
scenario=""
database=""
prometheus=""
dashboard=0

while [[ $# -gt 0 ]]; do
    case $1 in
        --ephemeral)
            ephemeral=1
            shift
            ;;
        --prometheus)
            if [[ $# -lt 2 ]]; then
                echo "k6: --prometheus needs a URL" >&2
                exit 2
            fi

            prometheus=$2
            shift 2
            ;;
        --web-dashboard)
            dashboard=1
            shift
            ;;
        --database)
            if [[ $# -lt 2 ]]; then
                echo "k6: --database needs a path" >&2
                exit 2
            fi

            database=$2
            shift 2
            ;;
        performance | load | stress | smoke | --check)
            scenario=$1
            shift
            ;;
        *)
            echo "usage: tools/k6.sh [--ephemeral] [--database PATH] [--prometheus URL] [--web-dashboard] performance|load|stress|smoke|--check" >&2
            exit 2
            ;;
    esac
done

if [[ -z $scenario ]]; then
    echo "usage: tools/k6.sh [--ephemeral] [--database PATH] [--prometheus URL] [--web-dashboard] performance|load|stress|smoke|--check" >&2
    exit 2
fi

if [[ -n $database && ! -f $database ]]; then
    echo "k6: no database at $database" >&2
    exit 2
fi

if ! command -v k6 >/dev/null 2>&1; then
    echo "k6 is not on PATH. Install it from https://grafana.com/docs/k6/latest/set-up/install-k6/." >&2
    exit 1
fi

echo "k6: $(k6 version)"

# Every scenario declares the ceilings it is judged by, and this asserts that rather than trusting
# the file: a scenario nobody gated reports numbers nothing fails on. The smoke run is the one
# exemption from the latency ceilings, because a cold start can be slow without being wrong.
for name in "${scripts[@]}"; do
    K6_NO_USAGE_REPORT=true k6 inspect "$root/tests/k6/$name.js" \
        | python3 "$root/tools/k6_gates.py" thresholds "$name"
done

echo "k6: ${#scripts[@]} scripts declare their checks, error rates, and ceilings"

if [[ $scenario == --check ]]; then
    exit 0
fi

work=$(mktemp -d)

if [[ $ephemeral -eq 1 ]]; then
    out=$work/reports
fi

mkdir -p "$out"
server_pid=""
sampler_pid=""
exit_code=0

cleanup() {
    if [[ -n $sampler_pid ]]; then
        kill "$sampler_pid" 2>/dev/null || true
    fi

    if [[ -n $server_pid ]] && kill -0 "$server_pid" 2>/dev/null; then
        kill -KILL "$server_pid" 2>/dev/null || true
    fi

    rm -rf "$work"
}

trap cleanup EXIT

"$dotnet" build "$root/src/RotMud.Server/RotMud.Server.csproj" -c Release --nologo >"$work/build.log" 2>&1 || {
    echo "the server did not build:" >&2
    tail -20 "$work/build.log" >&2
    exit 1
}

port=$(python3 -c 'import socket; s = socket.socket(); s.bind(("127.0.0.1", 0)); print(s.getsockname()[1]); s.close()')
host=http://127.0.0.1:$port
log=$out/server-$scenario.log
db=${database:-$work/rotmud.db}

if [[ -n $database ]]; then
    echo "k6: using the database at $database, which this script does not keep or remove"
fi

ASPNETCORE_ENVIRONMENT=Development \
    RotMud__AllowAnyLogin=true \
    RotMud__ReuseDevelopmentCharacters=true \
    RotMud__TestControl__Enabled=true \
    RotMud__TestControl__Token=k6-test-control \
    RotMud__DatabasePath="$db" \
    Logging__File__Enabled=false \
    "$dotnet" "$root/src/RotMud.Server/bin/Release/net11.0/RotMud.Server.dll" \
    --urls "$host" >"$log" 2>&1 &

server_pid=$!

ready=""

for _ in $(seq 1 240); do
    if curl -fsS --max-time 2 "$host/healthz" >/dev/null 2>&1; then
        ready=1
        break
    fi

    if ! kill -0 "$server_pid" 2>/dev/null; then
        echo "the server exited before /healthz answered:" >&2
        tail -20 "$log" >&2
        exit 1
    fi

    sleep 0.5
done

if [[ -z $ready ]]; then
    echo "the server did not answer /healthz within 120 seconds:" >&2
    tail -20 "$log" >&2
    exit 1
fi

echo "k6: server $host, log $log"

# A run is worth reporting only if it measured a playable world, so the area count and the live
# character count are asserted before the scenario starts rather than assumed.
#
# The check is polled rather than read once, because the first pulse is what instances the mobiles:
# an area resets on the pulse after boot, so the health payload can describe a booted world with no
# bodies in it for a moment. Reading once made that moment a failed run, which is a fault in this
# script rather than in the server.
world_snapshot=""
world_verdict=""
world_ok=0

for _ in $(seq 1 40); do
    world_snapshot=$(curl -fsS --max-time 5 "$host/healthz" 2>/dev/null || true)

    if [[ -z $world_snapshot ]]; then
        sleep 0.25
        continue
    fi

    set +e
    world_verdict=$(python3 "$root/tools/k6_gates.py" world "$world_snapshot" 2>&1)
    world_status=$?
    set -e

    if [[ $world_status -eq 0 ]]; then
        world_ok=1
        break
    fi

    sleep 0.25
done

echo "$world_verdict" | sed 's/^/k6: /'

if [[ $world_ok -eq 0 ]]; then
    echo "k6: the world was not playable within 10 seconds of the health check answering" >&2
    exit 1
fi

rss_kb() {
    awk '/^VmRSS:/ { print $2 }' "/proc/$server_pid/status" 2>/dev/null || echo 0
}

peak_file=$work/peak
baseline_kb=$(rss_kb)
echo "$baseline_kb" >"$peak_file"

(
    while kill -0 "$server_pid" 2>/dev/null; do
        current=$(awk '/^VmRSS:/ { print $2 }' "/proc/$server_pid/status" 2>/dev/null || echo 0)
        previous=$(cat "$peak_file" 2>/dev/null || echo 0)

        if [[ ${current:-0} -gt ${previous:-0} ]]; then
            echo "$current" >"$peak_file"
        fi

        sleep 0.25
    done
) &

sampler_pid=$!
settle=${MUD_SETTLE_SECONDS:-3}

run_scenario() {
    local step=$1
    shift

    local outputs=()

    if [[ -n $prometheus ]]; then
        outputs+=(-o experimental-prometheus-rw)
    fi

    if [[ $dashboard -eq 1 ]]; then
        outputs+=(-o web-dashboard)
    fi

    # The run is tagged so a dashboard can filter it without parsing a metric name. The tag is
    # `suite` rather than `scenario` because k6 already reserves `scenario` for its executor's own
    # name, which would overwrite the label with `default` on every run.
    # The trend stats are asked for explicitly, because the remote-write output sends the ones it
    # is told to rather than every percentile k6 computes.
    K6_NO_USAGE_REPORT=true \
        MUD_BASE_URL="ws://127.0.0.1:$port/ws" \
        MUD_LOGIN_REUSE=true \
        MUD_METRICS_URL="$host/metrics" \
        MUD_TEST_CONTROL_URL="$host/test" \
        MUD_TEST_CONTROL_TOKEN=k6-test-control \
        MUD_SCENARIO="$scenario" \
        MUD_SUMMARY_PATH="$out/$step.json" \
        K6_PROMETHEUS_RW_SERVER_URL="$prometheus" \
        K6_PROMETHEUS_RW_TREND_STATS="p(95),p(99),min,max" \
        K6_PROMETHEUS_RW_PUSH_INTERVAL="5s" \
        k6 run "${outputs[@]}" --tag "suite=$scenario" --tag "step=$step" \
        "$root/tests/k6/$scenario.js" "$@"
}

# Prints "<healthy|breach|broken> <iterations>" for one exported summary. A failed check, a
# server.error frame, or a stalled handshake is broken; a latency or error-rate threshold is a
# breach, which is what capacity looks like.
classify_step() {
    python3 - "$out/stress-$1.json" <<'PY'
import json
import sys

try:
    metrics = json.load(open(sys.argv[1])).get('metrics', {})
except (OSError, ValueError):
    print('broken 0')
    raise SystemExit(0)

def value(name, stat, fallback):
    return metrics.get(name, {}).get('values', {}).get(stat, fallback)

checks = value('checks', 'rate', 1.0)
protocol = value('protocol_errors', 'count', 0)
timeouts = value('login_timeouts', 'count', 0)
sessions = int(value('iterations', 'count', 0))
healthy = checks >= 1.0 and protocol == 0 and timeouts == 0
print(f"{'healthy' if healthy else 'broken'} {sessions}")
PY
}

if [[ $scenario == stress ]]; then
    steps=${MUD_STRESS_STEPS:-"2 5 10 20 40 80 160 320"}
    duration=${MUD_STRESS_DURATION:-20s}
    held=none
    stopped=""
    saturated=""

    for rate in $steps; do
        echo "k6: stress step ${rate}/s for $duration"

        set +e
        run_scenario "stress-$rate" -e "MUD_RATE=$rate" -e "MUD_DURATION=$duration"
        status=$?
        set -e

        sleep "$settle"

        read -r kind sessions <<<"$(classify_step "$rate")"
        current_kb=$(rss_kb)

        echo "k6: ${rate}/s served ${sessions} sessions, settled at $((current_kb / 1024)) MiB"

        if [[ $status -eq 0 && $kind == healthy ]]; then
            # A step inside the ceilings can still have measured the pool rather than the server: a
            # constant-arrival-rate executor that could not launch its rate reports good latency for
            # the sessions it managed. Only a step that launched what it named counts as held.
            set +e
            python3 "$root/tools/k6_gates.py" stress "$out/stress-$rate.json" "$rate" | sed 's/^/k6: /'
            launch=$?
            set -e

            if [[ $launch -eq 0 ]]; then
                held=$rate
                held_kb=$current_kb
                continue
            fi

            echo "k6: the harness ran out of room at ${rate}/s, so the knee is at or below it"
            saturated=$rate
            break
        fi

        if [[ $status -eq 99 && $kind == healthy ]]; then
            echo "k6: capacity reached at ${rate}/s"
            stopped=$rate
            break
        fi

        echo "k6: stress step ${rate}/s failed without reaching a ceiling (exit $status)" >&2
        exit_code=1
        stopped=$rate
        break
    done

    echo "k6: highest arrival rate that held the thresholds: ${held}/s"

    if [[ -n $stopped ]]; then
        echo "k6: staircase stopped at ${stopped}/s"
    elif [[ -n $saturated ]]; then
        echo "k6: staircase stopped at ${saturated}/s, where the virtual-user pool ran out before the server did"
    elif [[ $exit_code -eq 0 ]]; then
        echo "k6: the top step held; raise MUD_STRESS_STEPS to look for the ceiling"
    fi

    if [[ $held != none ]]; then
        echo "k6: repeating ${held}/s to check that the heap settles"

        set +e
        run_scenario "stress-repeat" -e "MUD_RATE=$held" -e "MUD_DURATION=$duration"
        repeat_status=$?
        set -e

        sleep "$settle"
        repeat_kb=$(rss_kb)
        climb_mb=$(( (repeat_kb - held_kb) / 1024 ))
        max_climb=${MUD_RSS_GROWTH_MB:-32}

        echo "k6: ${held}/s settled at $((held_kb / 1024)) MiB, the repeat at $((repeat_kb / 1024)) MiB: climb ${climb_mb} MiB of ${max_climb} MiB"

        if [[ $repeat_status -ne 0 ]]; then
            echo "k6: the repeat of ${held}/s failed after the same rate held" >&2
            exit_code=1
        fi

        if (( climb_mb > max_climb )); then
            echo "k6: the heap kept ${climb_mb} MiB across two identical runs, over the ${max_climb} MiB ceiling" >&2
            exit_code=1
        fi
    fi
else
    set +e
    run_scenario "$scenario"
    status=$?
    set -e
    exit_code=$status

    # The load scenario has a shape to prove beyond its thresholds: two hundred sessions ran, and
    # the plateau still produced commands at a rate a queue would not. A knee shows up as latency
    # inside its ceiling while throughput sags, which no latency threshold can see.
    if [[ $scenario == load && $status -eq 0 ]]; then
        python3 "$root/tools/k6_gates.py" load "$out/load.json" | sed 's/^/k6: /' || exit_code=1
    fi
fi

sleep "$settle"

settled_kb=$(rss_kb)
peak_kb=$(cat "$peak_file" 2>/dev/null || echo 0)

echo "k6: server RSS baseline $((baseline_kb / 1024)) MiB, peak $((peak_kb / 1024)) MiB, settled $((settled_kb / 1024)) MiB"

if [[ -n $sampler_pid ]]; then
    kill "$sampler_pid" 2>/dev/null || true
    sampler_pid=""
fi

if kill -0 "$server_pid" 2>/dev/null; then
    kill -TERM "$server_pid"
fi

for _ in $(seq 1 120); do
    if ! kill -0 "$server_pid" 2>/dev/null; then
        break
    fi

    sleep 0.25
done

set +e
wait "$server_pid"
server_status=$?
set -e
server_pid=""

if [[ $server_status -ne 0 ]]; then
    echo "k6: the server did not stop cleanly (exit $server_status)" >&2
    tail -20 "$log" >&2
    exit_code=1
fi

if [[ $exit_code -eq 0 ]]; then
    if [[ $ephemeral -eq 1 ]]; then
        echo "k6: $scenario passed; nothing kept"
    else
        echo "k6: $scenario passed; summaries in $out"
    fi
elif [[ $ephemeral -eq 1 ]]; then
    echo "k6: $scenario failed (exit $exit_code); run without --ephemeral to keep the reports" >&2
else
    echo "k6: $scenario failed (exit $exit_code); summaries in $out" >&2
fi

exit $exit_code
