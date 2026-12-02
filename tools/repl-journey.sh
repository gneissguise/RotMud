#!/usr/bin/env bash
# A terminal REPL journey: one operator, a real pty, and the listener in another process.
#
#   tools/repl-journey.sh            run the journey and keep the transcripts under artifacts/repl
#   tools/repl-journey.sh --check    print the client tools found and parse the step file, no server
#
# The in-process REPL cases drive the listener directly, which is right for the protocol and blind
# to the thing an operator actually does: type a name and a password into a terminal and paste C#
# into a prompt that spans lines. This journey has a pty and a separate process, so what it keeps is
# a readable session rather than an assertion.
#
# expect is not installed here, so the client is socat under script: `script -qec "socat - TCP:…"`
# gives the session a real pty and writes the typescript, which is the transcript. A FIFO on the
# client's stdin, with the write end held open by the driver, is what keeps the session alive between
# steps; closing the write end ends it.
#
# The run also boots the host once without the option and asserts the log holds no listening line,
# because the REPL is off by default and a journey that only ever sees it on cannot say so.
#
# Environment: MUD_REPL_WAIT (seconds a pattern gets, 20), MUD_REPL_PASSWORD (the development
# admin's password for the run), MUD_REPL_OUT (where the transcripts land), DOTNET, and the three
# client tools by name.
set -euo pipefail

root=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd)
dotnet=${DOTNET:-dotnet}
socat_bin=${SOCAT:-socat}
script_bin=${SCRIPT:-script}
steps=$root/tests/repl/journey.steps
out=${MUD_REPL_OUT:-$root/artifacts/repl}
deadline=${MUD_REPL_WAIT:-20}
server=$root/src/RotMud.Server/bin/Release/net11.0/RotMud.Server.dll

# Not a credential: it is generated for this run, handed to the host as ADMIN_PASS, and never
# reaches a row. The step file names it as @password@ so the two cannot drift apart.
password=${MUD_REPL_PASSWORD:-repl-journey-secret}
check=0

usage() {
    echo "usage: tools/repl-journey.sh [--check]" >&2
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
            echo "repl: unknown option $1" >&2
            usage
            exit 2
            ;;
    esac
done

missing=0

# Each tool reports its version its own way: socat only answers -V, and its first line is a credit
# rather than a number.
report_tool() {
    local tool=$1
    local version=""

    if ! command -v "$tool" >/dev/null 2>&1; then
        echo "repl: '$tool' is not on PATH" >&2
        missing=1
        return
    fi

    case $tool in
        "$socat_bin")
            version=$("$tool" -V 2>&1 | grep -m1 "socat version" || true)
            ;;
        *)
            version=$("$tool" --version 2>&1 | head -1 || true)
            ;;
    esac

    echo "repl: ${version:-$tool, no version line}"
}

report_tool "$socat_bin"
report_tool "$script_bin"
report_tool python3

if [[ $missing -ne 0 ]]; then
    echo "repl: install the missing tool rather than skipping the journey" >&2
    exit 1
fi

if [[ ! -f $steps ]]; then
    echo "repl: no step file at $steps" >&2
    exit 1
fi

# Every directive is checked before anything boots: a stray line or an unclosed bracket in a wait:
# would otherwise show up only once the host was up and the session was half driven.
read_steps() {
    local number=0 sessions=0 sends=0 waits=0 closes=0 payload status=0

    while IFS= read -r line || [[ -n $line ]]; do
        number=$((number + 1))

        case $line in
            '' | '#'*)
                continue
                ;;
            'session:'*)
                payload=${line#session:}
                payload=${payload# }

                if [[ -z $payload ]]; then
                    echo "repl: $steps line $number opens a session with no name" >&2
                    return 1
                fi

                sessions=$((sessions + 1))
                ;;
            'send:'*)
                sends=$((sends + 1))
                ;;
            'wait:'*)
                payload=${line#wait:}
                payload=${payload# }

                if [[ -z $payload ]]; then
                    echo "repl: $steps line $number waits for nothing" >&2
                    return 1
                fi

                status=0
                grep -qE -- "$payload" /dev/null 2>/dev/null || status=$?

                if [[ $status -gt 1 ]]; then
                    echo "repl: $steps line $number is not a regular expression: $payload" >&2
                    return 1
                fi

                waits=$((waits + 1))
                ;;
            'close:'*)
                closes=$((closes + 1))
                ;;
            *)
                echo "repl: $steps line $number is neither session:, send:, wait:, nor close: $line" >&2
                return 1
                ;;
        esac
    done <"$steps"

    if [[ $sessions -eq 0 || $sends -eq 0 || $waits -eq 0 || $closes -eq 0 ]]; then
        echo "repl: $steps has $sessions sessions, $sends sends, $waits waits, and $closes closes; a journey needs one of each" >&2
        return 1
    fi

    echo "repl: $steps parses as $sessions sessions, $sends sends, $waits waits, and $closes closes"
}

if ! read_steps; then
    exit 1
fi

# The live world's room count, from the table the repository keeps in step with the corpus. The
# journey asks the running server for World.Rooms.Count and compares, so the check is the world
# against its own documentation rather than a number written down twice.
rooms=$(python3 - "$root/docs/items/areas.csv" <<'PY'
import csv
import sys

with open(sys.argv[1], encoding='utf-8', newline='') as handle:
    print(sum(int(row['rooms']) for row in csv.DictReader(handle)))
PY
)

if ! [[ $rooms =~ ^[0-9]+$ && $rooms -gt 0 ]]; then
    echo "repl: could not read the room total from docs/items/areas.csv" >&2
    exit 1
fi

echo "repl: the corpus table says $rooms rooms"

if [[ $check -eq 1 ]]; then
    exit 0
fi

rm -rf "$out"
mkdir -p "$out"

work=$(mktemp -d)
server_log=$out/server.log
holdout_log=$out/off-by-default.log
server_pid=""
client_pid=""
session_log=""
session_fifo=""
cursor=0
failures=()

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
    echo "repl: $1" >&2
}

"$dotnet" build "$root/src/RotMud.Server/RotMud.Server.csproj" -c Release --nologo \
    >"$work/build.log" 2>&1 || {
    echo "repl: the server did not build:" >&2
    tail -20 "$work/build.log" >&2
    exit 1
}

free_port() {
    python3 -c 'import socket; s = socket.socket(); s.bind(("127.0.0.1", 0)); print(s.getsockname()[1]); s.close()'
}

# Extra host arguments go after the first parameter, which is the log. `--contentRoot` is how the
# default boot is made hermetic: a `.env` beside the content root is allowed to turn the session on,
# so a developer's own file would hide the default this boot exists to check. The corpus still
# resolves, because the repository-root search falls back to the working directory.
start_host() {
    local log=$1
    shift

    local port
    port=$(free_port)

    env ASPNETCORE_ENVIRONMENT=Development \
        RotMud__AllowAnyLogin=true \
        RotMud__DatabasePath="$work/rotmud.db" \
        Logging__File__Enabled=false \
        "${host_env[@]}" \
        "$dotnet" "$server" --urls "http://127.0.0.1:$port" "$@" >"$log" 2>&1 &

    server_pid=$!
    host="http://127.0.0.1:$port"

    for _ in $(seq 1 240); do
        if curl -fsS --max-time 2 "$host/healthz" >/dev/null 2>&1; then
            return 0
        fi

        if ! kill -0 "$server_pid" 2>/dev/null; then
            echo "repl: the server exited before /healthz answered:" >&2
            tail -20 "$log" >&2
            return 1
        fi

        sleep 0.5
    done

    echo "repl: the server did not answer /healthz within 120 seconds:" >&2
    tail -20 "$log" >&2
    return 1
}

stop_host() {
    if [[ -z $server_pid ]]; then
        return 0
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

    local status=0

    if kill -0 "$server_pid" 2>/dev/null; then
        fail "the server did not stop within 30s of SIGTERM; see $server_log"
    else
        set +e
        wait "$server_pid"
        status=$?
        set -e

        if [[ $status -ne 0 ]]; then
            fail "the server did not stop cleanly (exit $status); see $server_log"
        fi
    fi

    server_pid=""
}

# The first boot is the default one: no Repl setting at all, so the listener must not appear. It runs
# from a content root with no .env beside it, because a `.env` is allowed to turn the session on and
# a developer's own file would hide the default this boot exists to check. The environment for a boot
# goes in host_env; anything after the log argument is a host argument.
host_env=()

echo "repl: booting the host with the REPL left off"

mkdir -p "$work/holdout"

if ! start_host "$holdout_log" --contentRoot "$work/holdout"; then
    exit 1
fi

stop_host

if grep -q "REPL listening" "$holdout_log"; then
    fail "the REPL listened without RotMud:Repl:Enabled; see $holdout_log"
else
    echo "repl: the default boot logged no listening line"
fi

rm -f "$work/rotmud.db" "$work/rotmud.db-wal" "$work/rotmud.db-shm"

echo "repl: booting the host with RotMud:Repl:Enabled and port zero"

host_env=(ADMIN_PASS="$password" RotMud__Repl__Enabled=true RotMud__Repl__Port=0)

if ! start_host "$server_log"; then
    exit 1
fi

repl_port=""

for _ in $(seq 1 120); do
    repl_port=$(grep -o "REPL listening on 127\.0\.0\.1:[0-9]*" "$server_log" | grep -o "[0-9]*$" || true)

    if [[ -n $repl_port ]]; then
        break
    fi

    sleep 0.25
done

if [[ -z $repl_port ]]; then
    echo "repl: the host never logged a listening line; see $server_log" >&2
    exit 1
fi

echo "repl: listening on 127.0.0.1:$repl_port, transcripts in $out"

# One session: a pty through script, socat inside it, and a FIFO whose write end the driver holds.
session_open() {
    local name=$1

    session_log=$out/$name.log
    session_fifo=$work/$name.fifo

    mkfifo "$session_fifo"

    "$script_bin" -q -f -e -c "$socat_bin - TCP:127.0.0.1:$repl_port" "$session_log" \
        <"$session_fifo" >/dev/null 2>"$out/$name.client.log" &
    client_pid=$!

    exec 3>"$session_fifo"
    cursor=0
    echo "repl: session $name open"
}

wait_for() {
    local pattern=$1 label=$2
    local waited=0 match offset text length

    while :; do
        # The cursor advances to the end of what matched, so two patterns in one line are two
        # waits: Name: and Password: arrive on one line because neither ends with a terminator.
        match=$(tail -c +"$((cursor + 1))" "$session_log" 2>/dev/null | grep -boE -m1 -- "$pattern" || true)

        if [[ -n $match ]]; then
            offset=${match%%:*}
            text=${match#*:}
            length=$(printf '%s' "$text" | wc -c)
            cursor=$((cursor + offset + length))
            echo "repl: saw $label"
            return 0
        fi

        if ! kill -0 "$client_pid" 2>/dev/null; then
            fail "the client exited before $label; see $session_log"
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

session_close() {
    exec 3>&-

    for _ in $(seq 1 120); do
        if ! kill -0 "$client_pid" 2>/dev/null; then
            break
        fi

        sleep 0.25
    done

    local status=0
    set +e
    wait "$client_pid"
    status=$?
    set -e
    client_pid=""

    if [[ $status -ne 0 ]]; then
        fail "the client for $session_log exited $status; see $out/$(basename "$session_log" .log).client.log"
    else
        echo "repl: session $(basename "$session_log" .log) closed with 0"
    fi
}

send_line() {
    printf '%s\n' "$1" >&3
}

number=0
open_session=""

while IFS= read -r line || [[ -n $line ]]; do
    number=$((number + 1))

    case $line in
        '' | '#'*)
            continue
            ;;
        'session:'*)
            payload=${line#session:}
            payload=${payload# }

            if [[ -n $open_session ]]; then
                fail "line $number opens a session while $open_session is still open"
                break
            fi

            session_open "$payload"
            open_session=$payload
            ;;
        'send:'*)
            payload=${line#send:}
            payload=${payload# }
            payload=${payload//@password@/$password}

            echo "repl: line $number send ${payload:0:40}"
            send_line "$payload"
            ;;
        'wait:'*)
            payload=${line#wait:}
            payload=${payload# }
            payload=${payload//@rooms@/$rooms}
            payload=${payload//@password@/$password}

            if ! wait_for "$payload" "line $number"; then
                # The rest of the session would fail the same way, so it ends here.
                break
            fi
            ;;
        'close:'*)
            if [[ -z $open_session ]]; then
                fail "line $number closes a session that was never opened"
                break
            fi

            session_close
            open_session=""
            ;;
    esac
done <"$steps"

if [[ -n $open_session ]]; then
    fail "the step file ended with $open_session still open"
    session_close
fi

stop_host

# The port has to be gone once the host is: a listener that outlives its host is how a stale
# session answers a caller who thinks it is talking to the current one.
set +e
python3 - "$repl_port" <<'PY' >/dev/null 2>&1
import socket
import sys

connection = socket.socket()
connection.settimeout(2)
connection.connect(('127.0.0.1', int(sys.argv[1])))
PY
still_open=$?
set -e

if [[ $still_open -eq 0 ]]; then
    fail "something still accepts on 127.0.0.1:$repl_port after the host stopped"
else
    echo "repl: 127.0.0.1:$repl_port refused a connection after the host stopped"
fi

if [[ ${#failures[@]} -gt 0 ]]; then
    echo "repl: journey failed (${#failures[@]} check(s)); the transcripts are in $out" >&2
    exit 1
fi

echo "repl: journey passed; transcripts and the server log are in $out"
