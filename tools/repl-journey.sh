#!/usr/bin/env bash
# A sidecar REPL journey: one operator, a real pty, and the JIT process on the other side.
#
#   tools/repl-journey.sh            run the journey and keep the transcripts under artifacts/repl
#   tools/repl-journey.sh --check    print the client tools found and parse the step file, no process
#
# The main AOT app does not host the C# session. This journey drives
# `RotMud.Scripting.Sidecar --interactive`, which runs over its own corpus world. It keeps the
# terminal shape an operator actually uses: a `> ` prompt, a submission that spans lines, a
# compile error the session survives, the session commands, and a clean exit.
#
# socat's EXEC with a pty gives the sidecar a terminal, so Console.ReadLine does not block on a
# pipe buffer. A FIFO on the client's stdin, with the write end held open by the driver, keeps the
# session alive between steps; closing the write end ends it.
#
# Environment: MUD_REPL_WAIT (seconds a pattern gets, 20), MUD_REPL_OUT (where the transcripts
# land), DOTNET, and socat by name.
set -euo pipefail

root=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd)
dotnet=${DOTNET:-dotnet}
socat_bin=${SOCAT:-socat}
steps=$root/tests/repl/journey.steps
out=${MUD_REPL_OUT:-$root/artifacts/repl}
deadline=${MUD_REPL_WAIT:-20}
sidecar_project=$root/src/RotMud.Scripting.Sidecar/RotMud.Scripting.Sidecar.csproj
sidecar_dll=$root/src/RotMud.Scripting.Sidecar/bin/Release/net11.0/RotMud.Scripting.Sidecar.dll
corpus=$root/rot14-src/area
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

report_tool() {
    local tool=$1
    local version=""

    if ! command -v "$tool" >/dev/null 2>&1; then
        echo "repl: '$tool' is not on PATH" >&2
        return 1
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

missing=0
report_tool "$socat_bin" || missing=1
report_tool python3 || missing=1

if [[ $missing -ne 0 ]]; then
    echo "repl: install the missing tool rather than skipping the journey" >&2
    exit 1
fi

if [[ ! -f $steps ]]; then
    echo "repl: no step file at $steps" >&2
    exit 1
fi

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
client_pid=""
session_log=""
session_fifo=""
cursor=0
failures=()

cleanup() {
    if [[ -n $client_pid ]] && kill -0 "$client_pid" 2>/dev/null; then
        kill -KILL "$client_pid" 2>/dev/null || true
    fi

    rm -rf "$work"
}

trap cleanup EXIT

fail() {
    failures+=("$1")
    echo "repl: $1" >&2
}

"$dotnet" build "$sidecar_project" -c Release --nologo >"$work/build.log" 2>&1 || {
    echo "repl: the sidecar did not build:" >&2
    tail -20 "$work/build.log" >&2
    exit 1
}

wrapper=$work/sidecar.sh
cat >"$wrapper" <<WRAPPER
#!/usr/bin/env bash
exec "$dotnet" "$sidecar_dll" --interactive --corpus "$corpus"
WRAPPER
chmod +x "$wrapper"

echo "repl: starting the sidecar interactive REPL, transcripts in $out"

session_open() {
    local name=$1

    session_log=$out/$name.log
    session_fifo=$work/$name.fifo

    mkfifo "$session_fifo"

    "$socat_bin" - "EXEC:$wrapper,pty,stderr" <"$session_fifo" >"$session_log" 2>"$out/$name.client.log" &
    client_pid=$!

    exec 3>"$session_fifo"
    cursor=0
    echo "repl: session $name open"
}

wait_for() {
    local pattern=$1 label=$2
    local waited=0 match offset text length

    while :; do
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

            echo "repl: line $number send ${payload:0:40}"
            send_line "$payload"
            ;;
        'wait:'*)
            payload=${line#wait:}
            payload=${payload# }
            payload=${payload//@rooms@/$rooms}

            if ! wait_for "$payload" "line $number"; then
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

if [[ ${#failures[@]} -gt 0 ]]; then
    echo "repl: ${#failures[@]} failure(s); transcripts are in $out" >&2
    exit 1
fi

echo "repl: the sidecar REPL journey passed; transcripts are in $out"
