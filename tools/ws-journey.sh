#!/usr/bin/env bash
# A terminal WebSocket journey: one session through the real endpoint with a client in another
# process, kept as a transcript a person can read.
#
#   tools/ws-journey.sh            run the journey and keep the transcript and the server log
#   tools/ws-journey.sh --check    print the websocat version and parse the step file, no server
#
# The other end-to-end probes are blind in different places: the xUnit transport tests share the
# process, the k6 scenarios measure rather than narrate, and the browser journeys assert on xterm's
# buffer rather than on frames. This one has a socket owned by a separate process and a log of what
# crossed it.
#
# The mechanism is one connection carrying both frame types. websocat's --binary-prefix makes a
# line that starts with the prefix go out as a binary frame with the prefix stripped, and writes
# every binary frame it receives back with the prefix, so the JSON control frames and the game text
# are distinguishable in one transcript. A FIFO on the client's stdin, with the write end held open,
# keeps the socket alive while this driver polls the transcript for the next expected pattern;
# closing the write end closes the WebSocket with 1000, which the server logs and which makes the
# client's exit code an assertion.
#
# Exits nonzero when websocat is missing, when a wait: pattern never appears before its deadline,
# when the client does not exit 0, or when the server does not stop cleanly.
#
# Environment: MUD_WS_WAIT (seconds a pattern gets, 15), MUD_WS_ARTIFACTS (where the logs land),
# DOTNET (dotnet to run), WEBSOCAT (client to run).
set -euo pipefail

root=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd)
dotnet=${DOTNET:-dotnet}
client=${WEBSOCAT:-websocat}
steps=$root/tests/ws/journey.steps
out=${MUD_WS_ARTIFACTS:-$root/artifacts/ws}
deadline=${MUD_WS_WAIT:-15}
prefix='@BIN@'
server=$root/src/RotMud.Server/bin/Release/net11.0/RotMud.Server.dll
check=0

usage() {
    echo "usage: tools/ws-journey.sh [--check]" >&2
}

while [[ $# -gt 0 ]]; do
    case $1 in
        --check)
            check=1
            shift
            ;;
        -h | --help)
            usage
            exit 0
            ;;
        *)
            echo "ws: unknown option $1" >&2
            usage
            exit 2
            ;;
    esac
done

if [[ ! -f $steps ]]; then
    echo "ws: no step file at $steps" >&2
    exit 1
fi

# The steps are the scenario, so they are parsed and counted before anything expensive happens. A
# line that is neither directive is a typo, and a wait: that is not a regular expression would
# otherwise fail only once the server was up.
read_steps() {
    local number=0 sends=0 waits=0
    local line payload

    while IFS= read -r line || [[ -n $line ]]; do
        number=$((number + 1))

        case $line in
            '' | '#'*)
                continue
                ;;
            'send:'*)
                sends=$((sends + 1))
                ;;
            'wait:'*)
                payload=${line#wait:}
                payload=${payload# }

                if [[ -z $payload ]]; then
                    echo "ws: $steps line $number waits for nothing" >&2
                    return 1
                fi

                # grep -E over an empty input still parses the expression: 1 means "no line
                # matched", which is the answer for a good pattern, and 2 means it would not parse.
                local status=0
                grep -qE -- "$payload" /dev/null 2>/dev/null || status=$?

                if [[ $status -gt 1 ]]; then
                    echo "ws: $steps line $number is not a regular expression: $payload" >&2
                    return 1
                fi

                waits=$((waits + 1))
                ;;
            *)
                echo "ws: $steps line $number is neither send: nor wait: $line" >&2
                return 1
                ;;
        esac
    done <"$steps"

    if [[ $sends -eq 0 || $waits -eq 0 ]]; then
        echo "ws: $steps has $sends sends and $waits waits; a journey needs both" >&2
        return 1
    fi

    echo "ws: $steps parses as $sends sends and $waits waits"
}

if ! command -v "$client" >/dev/null 2>&1; then
    echo "ws: '$client' is not on PATH. Install websocat from https://github.com/vi/websocat." >&2
    exit 1
fi

echo "ws: $("$client" --version | head -1)"

if ! read_steps; then
    exit 1
fi

if [[ $check -eq 1 ]]; then
    exit 0
fi

rm -rf "$out"
mkdir -p "$out"

work=$(mktemp -d)
transcript=$out/transcript.log
server_log=$out/server.log
client_pid=""
server_pid=""
client_status=0
exit_code=0
failures=()

# The EXIT trap invokes this indirectly.
# shellcheck disable=SC2329
cleanup() {
    if [[ -n $client_pid ]] && kill -0 "$client_pid" 2>/dev/null; then
        kill -KILL "$client_pid" 2>/dev/null || true
    fi

    if [[ -n $server_pid ]] && kill -0 "$server_pid" 2>/dev/null; then
        kill -KILL "$server_pid" 2>/dev/null || true
    fi

    rm -rf "$work"
}

trap cleanup EXIT

fail() {
    failures+=("$1")
    echo "ws: $1" >&2
}

"$dotnet" build "$root/src/RotMud.Server/RotMud.Server.csproj" -c Release --nologo \
    >"$work/build.log" 2>&1 || {
    echo "ws: the server did not build:" >&2
    tail -20 "$work/build.log" >&2
    exit 1
}

port=$(python3 -c 'import socket; s = socket.socket(); s.bind(("127.0.0.1", 0)); print(s.getsockname()[1]); s.close()')
host=http://127.0.0.1:$port

ASPNETCORE_ENVIRONMENT=Development \
    RotMud__AllowAnyLogin=true \
    RotMud__ReuseDevelopmentCharacters=true \
    RotMud__DatabasePath="$work/rotmud.db" \
    Logging__File__Enabled=false \
    "$dotnet" "$server" --urls "$host" >"$server_log" 2>&1 &

server_pid=$!

ready=""

for _ in $(seq 1 240); do
    if curl -fsS --max-time 2 "$host/healthz" >/dev/null 2>&1; then
        ready=1
        break
    fi

    if ! kill -0 "$server_pid" 2>/dev/null; then
        echo "ws: the server exited before /healthz answered:" >&2
        tail -20 "$server_log" >&2
        exit 1
    fi

    sleep 0.5
done

if [[ -z $ready ]]; then
    echo "ws: the server did not answer /healthz within 120 seconds:" >&2
    tail -20 "$server_log" >&2
    exit 1
fi

echo "ws: server $host, transcript $transcript"

fifo=$work/stdin
mkfifo "$fifo"

"$client" --text --binary-prefix="$prefix" -q "ws://127.0.0.1:$port/ws" <"$fifo" >"$transcript" 2>"$out/client.log" &
client_pid=$!

# Holding the write end open is what keeps the client's stdin from reaching EOF between steps.
exec 3>"$fifo"

cursor=0

wait_for() {
    local pattern=$1 label=$2
    local waited=0 match offset text length

    while :; do
        # The cursor advances to the end of what matched rather than to the end of the file, so two
        # patterns on one line are two waits: the licence banner and the name prompt arrive in the
        # same frame, and a transcript-wide cursor would swallow the second.
        match=$(tail -c +"$((cursor + 1))" "$transcript" 2>/dev/null | grep -boE -m1 -- "$pattern" || true)

        if [[ -n $match ]]; then
            offset=${match%%:*}
            text=${match#*:}
            length=$(printf '%s' "$text" | wc -c)
            cursor=$((cursor + offset + length))
            echo "ws: saw $label"
            return 0
        fi

        if ! kill -0 "$client_pid" 2>/dev/null; then
            fail "the client exited before $label; see $out/client.log"
            return 1
        fi

        if ((waited >= deadline * 10)); then
            fail "waited ${deadline}s for $label (pattern: $pattern)"
            return 1
        fi

        sleep 0.1
        waited=$((waited + 1))
    done
}

send_line() {
    printf '%s\n' "$1" >&3
}

number=0

while IFS= read -r line || [[ -n $line ]]; do
    number=$((number + 1))

    case $line in
        '' | '#'*)
            continue
            ;;
        'send:'*)
            payload=${line#send:}
            payload=${payload# }
            echo "ws: line $number send ${payload:0:60}"
            send_line "$payload"
            ;;
        'wait:'*)
            payload=${line#wait:}
            payload=${payload# }
            # A failed wait ends the journey: the rest of the steps would only fail the same way.
            if ! wait_for "$payload" "line $number"; then
                break
            fi
            ;;
    esac
done <"$steps"

# Closing the write end is the graceful close the server acknowledges with 1000.
exec 3>&-

for _ in $(seq 1 120); do
    if ! kill -0 "$client_pid" 2>/dev/null; then
        break
    fi

    sleep 0.25
done

set +e
wait "$client_pid"
client_status=$?
set -e
client_pid=""

if [[ $client_status -ne 0 ]]; then
    fail "the client exited $client_status; see $out/client.log"
fi

# The journey is over, so the host is asked to stop the way an operator stops one. Its exit status is
# part of the check rather than tidiness: a shutdown that faults has already been logged, and this is
# where a run turns that into a failure.
if kill -0 "$server_pid" 2>/dev/null; then
    kill -TERM "$server_pid"
fi

for _ in $(seq 1 120); do
    if ! kill -0 "$server_pid" 2>/dev/null; then
        break
    fi

    sleep 0.25
done

if kill -0 "$server_pid" 2>/dev/null; then
    fail "the server did not stop within 30s of SIGTERM; see $server_log"
else
    set +e
    wait "$server_pid"
    server_status=$?
    set -e
    server_pid=""

    if [[ $server_status -ne 0 ]]; then
        fail "the server did not stop cleanly (exit $server_status); see $server_log"
    fi
fi

if ! grep -q "closed with 1000" "$server_log"; then
    fail "the server did not log a 1000 close; see $server_log"
fi

if [[ ${#failures[@]} -gt 0 ]]; then
    exit_code=1
fi

if [[ $exit_code -eq 0 ]]; then
    echo "ws: journey passed; $(wc -l <"$transcript") transcript lines in $out"
else
    echo "ws: journey failed (${#failures[@]} check(s)); transcript and log are in $out" >&2
fi

exit $exit_code
