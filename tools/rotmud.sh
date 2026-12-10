#!/usr/bin/env bash
# Starts and stops a local RotMud server.
#
#   tools/rotmud.sh up            start the built or published binary and wait for /healthz
#   tools/rotmud.sh status        the pid, /healthz, and the log path
#   tools/rotmud.sh down          SIGTERM, wait for the drain, report the WAL
#   tools/rotmud.sh logs          follow the console log
#   tools/rotmud.sh restart       down, then up
#
# Production uses the systemd unit install.sh writes or the container stack (rotmud-stack.sh).
# This is the checkout and manual-deployment convenience: one pid file under content/data/, one
# console log under content/logs/, and nothing else to install.
#
# A stop is never a silent force kill. down sends SIGTERM, waits out the host's shutdown window,
# and prints what it is about to do before any escalation, because only the graceful path drains
# the save queue and folds the WAL.
#
# Exit codes: 0 success, 1 failure, 2 bad usage, 3 not running (status only).
set -euo pipefail

root=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd)
verb=
binary=
port=5000
db=
pid_file=$root/content/data/rotmud.pid
log=$root/content/logs/rotmud.out
timeout=60
stop_timeout=35
lines=40
follow=1

usage() {
    cat >&2 <<'EOF'
usage: tools/rotmud.sh up|status|down|logs|restart [options]

Starts, inspects, and stops one local server. The pid file and the console log are the only state.

  --binary PATH      server executable (default: the tree's, the publish, the Release build, the Debug build, then /opt/rotmud)
  --port N           port to listen on and probe (default 5000)
  --db PATH          database path, passed as RotMud__DatabasePath (default: the settings' content/data/rotmud.db)
  --pid FILE         pid file (default content/data/rotmud.pid)
  --log FILE         console log (default content/logs/rotmud.out)
  --timeout N        seconds to wait for /healthz on up (default 60)
  --stop-timeout N   seconds to wait for SIGTERM before warning and escalating (default 35)
  --lines N          log lines shown by logs (default 40)
  --no-follow        print the log tail and exit instead of following it
EOF
}

die() {
    echo "rotmud: $*" >&2
    exit 1
}

while (($#)); do
    case $1 in
        up | down | status | logs | restart)
            verb=$1
            shift
            ;;
        --binary)
            binary=${2:?--binary needs a value}
            shift 2
            ;;
        --port)
            port=${2:?--port needs a value}
            shift 2
            ;;
        --db)
            db=${2:?--db needs a value}
            shift 2
            ;;
        --pid)
            pid_file=${2:?--pid needs a value}
            shift 2
            ;;
        --log)
            log=${2:?--log needs a value}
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
        --lines)
            lines=${2:?--lines needs a value}
            shift 2
            ;;
        --no-follow)
            follow=0
            shift
            ;;
        --help | -h)
            usage
            exit 0
            ;;
        *)
            echo "rotmud: unknown argument '$1'" >&2
            usage
            exit 2
            ;;
    esac
done

[[ -n $verb ]] || {
    usage
    exit 2
}

[[ $follow -eq 1 || $verb == logs ]] || die "--no-follow belongs to logs."

if [[ $verb == up || $verb == status ]]; then
    command -v curl >/dev/null 2>&1 || die "curl is not on PATH; it is how the health check is read."
fi

# The pid file holds the pid alone. Anything else in it is stripped, and an empty result is what a
# half-written or hand-edited file leaves behind.
read_pid() {
    [[ -f $pid_file ]] || return 1

    local value
    value=$(head -n 1 "$pid_file" 2>/dev/null || true)
    value=${value//[^0-9]/}

    [[ -n $value ]] || return 1
    printf '%s\n' "$value"
}

# A pid that is alive is not enough: a recycled pid would make this helper signal an innocent
# process. The command line has to name the server, which also rejects the zombie a file left
# behind by an earlier run.
is_server() {
    local candidate=$1 command

    [[ -n $candidate ]] || return 1
    kill -0 "$candidate" 2>/dev/null || return 1

    if [[ -r /proc/$candidate/cmdline ]]; then
        grep -qa 'RotMud' "/proc/$candidate/cmdline" 2>/dev/null
        return
    fi

    command=$(ps -o command= -p "$candidate" 2>/dev/null || true)
    [[ $command == *RotMud* ]]
}

find_binary() {
    if [[ -n $binary ]]; then
        [[ -x $binary ]] || die "$binary is not executable."
        printf '%s/%s\n' "$(cd -- "$(dirname -- "$binary")" && pwd)" "$(basename -- "$binary")"
        return 0
    fi

    local candidate
    for candidate in \
        "$root/RotMud.Server" \
        "$root/publish/RotMud.Server" \
        "$root/src/RotMud.Server/bin/Release/net11.0/RotMud.Server" \
        "$root/src/RotMud.Server/bin/Release/net11.0/"*/RotMud.Server \
        "$root/src/RotMud.Server/bin/Debug/net11.0/RotMud.Server" \
        "$root/src/RotMud.Server/bin/Debug/net11.0/"*/RotMud.Server \
        /opt/rotmud/RotMud.Server; do
        if [[ -x $candidate ]]; then
            echo "$candidate"
            return 0
        fi
    done

    die "no server binary found; run 'dotnet build RotMud.slnx' or pass --binary."
}

# SIGTERM is the only stop that drains the save queue and folds the WAL, so it gets the whole
# window. The escalation is printed first, never silent.
graceful_stop() {
    local target=$1 waited=0

    kill -TERM "$target" 2>/dev/null || return 0

    while is_server "$target" && [[ $waited -lt $stop_timeout ]]; do
        sleep 1
        waited=$((waited + 1))
    done

    if is_server "$target"; then
        echo "rotmud: pid $target is still running ${stop_timeout}s after SIGTERM" >&2
        echo "rotmud: sending SIGKILL; the save queue was not drained and the WAL may need recovery" >&2
        kill -KILL "$target" 2>/dev/null || true
        sleep 1
        return 1
    fi

    return 0
}

# The database's partners belong to the database that was actually written. --db names it when the
# settings were overridden; otherwise it is the shipped relative default.
database_path() {
    local path=${db:-content/data/rotmud.db}

    [[ $path == /* ]] || path=$root/$path
    printf '%s\n' "$path"
}

# The helper exports RotMud__DatabasePath when --db is given, and the environment also carries a
# value set by hand. Reading it before the stop makes the WAL report name the file that was
# actually open, even when the operator did not repeat --db on the way down.
detect_database() {
    local target=$1 value

    [[ -n $db ]] && return 0
    [[ -r /proc/$target/environ ]] || return 0

    value=$(tr '\0' '\n' <"/proc/$target/environ" | grep -m1 '^RotMud__DatabasePath=' || true)
    [[ -n $value ]] && db=${value#RotMud__DatabasePath=}

    return 0
}

report_wal() {
    local database status=0

    database=$(database_path)

    for partner in -wal -shm; do
        if [[ -e $database$partner ]]; then
            echo "rotmud: warning: $database$partner survived the stop; the WAL was not folded" >&2
            status=1
        fi
    done

    return $status
}

start() {
    local existing executable started body attempt

    if existing=$(read_pid); then
        if is_server "$existing"; then
            die "already running as pid $existing; stop it with 'tools/rotmud.sh down'."
        fi

        if kill -0 "$existing" 2>/dev/null; then
            die "$pid_file names pid $existing, which is not this server; remove the file if that is right."
        fi

        echo "rotmud: removing the stale pid file (pid $existing is gone)"
        rm -f "$pid_file"
    fi

    executable=$(find_binary)
    mkdir -p "$(dirname -- "$pid_file")" "$(dirname -- "$log")"
    printf '=== %s port %s\n' "$(date -u '+%Y-%m-%dT%H:%M:%SZ')" "$port" >>"$log"

    local -a command=(env "ASPNETCORE_URLS=http://127.0.0.1:$port")

    if [[ -n $db ]]; then
        command+=("RotMud__DatabasePath=$db")
    fi

    command+=("$executable")

    # The server starts in its own directory, because that is what a bundle needs: the host looks
    # for RotMud.slnx from the content root and then from the working directory, and a checkout's
    # working directory would make an unpacked release read the checkout's content instead of its
    # own. A build under src/ still finds the repository above it either way. The pid is taken in a
    # subshell so this cd does not leak into the other verbs, nohup carries the server past the
    # terminal that ran this script, and the redirects keep the console in the log.
    started=$(
        cd "$(dirname -- "$executable")" || exit 1
        nohup "${command[@]}" </dev/null >>"$log" 2>&1 &
        echo $!
    )

    printf '%s\n' "$started" >"$pid_file"

    echo "rotmud: started $(basename -- "$executable") as pid $started on http://127.0.0.1:$port"

    body=
    for ((attempt = 1; attempt <= timeout; attempt++)); do
        if body=$(curl -fsS --max-time 2 "http://127.0.0.1:$port/healthz" 2>/dev/null); then
            break
        fi

        if ! is_server "$started"; then
            rm -f "$pid_file"
            echo "rotmud: the server exited during startup; last lines of $log:" >&2
            tail -20 "$log" >&2
            return 1
        fi

        sleep 1
    done

    if [[ -z $body ]]; then
        echo "rotmud: /healthz did not answer within ${timeout}s; stopping pid $started" >&2
        graceful_stop "$started" || true
        rm -f "$pid_file"
        return 1
    fi

    echo "rotmud: /healthz $body"
    echo "rotmud: log $log, pid file $pid_file"
}

stop() {
    local pid status=0

    if ! pid=$(read_pid); then
        echo "rotmud: not running ($pid_file is absent)"
        return 0
    fi

    if ! is_server "$pid"; then
        if kill -0 "$pid" 2>/dev/null; then
            die "$pid_file names pid $pid, which is not this server; refusing to signal it."
        fi

        echo "rotmud: removing the stale pid file (pid $pid is gone)"
        rm -f "$pid_file"
        return 0
    fi

    echo "rotmud: sending SIGTERM to pid $pid"
    detect_database "$pid"
    graceful_stop "$pid" || status=1
    rm -f "$pid_file"

    if [[ $status -eq 0 ]]; then
        echo "rotmud: stopped"
    fi

    report_wal || status=1

    return $status
}

show_status() {
    local pid body

    if ! pid=$(read_pid); then
        echo "rotmud: not running"
        return 3
    fi

    if ! is_server "$pid"; then
        if kill -0 "$pid" 2>/dev/null; then
            echo "rotmud: not running; $pid_file names pid $pid, which is not this server"
        else
            echo "rotmud: not running; $pid_file is stale (pid $pid is gone)"
        fi

        return 3
    fi

    echo "rotmud: running as pid $pid"
    echo "rotmud: log $log"

    if body=$(curl -fsS --max-time 2 "http://127.0.0.1:$port/healthz" 2>/dev/null); then
        echo "rotmud: /healthz $body"
    else
        echo "rotmud: /healthz did not answer on 127.0.0.1:$port" >&2
        return 1
    fi

    return 0
}

show_logs() {
    [[ -f $log ]] || die "no log at $log; start the server with 'tools/rotmud.sh up'."

    if [[ $follow -eq 1 ]]; then
        tail -n "$lines" -f "$log"
    else
        tail -n "$lines" "$log"
    fi
}

case $verb in
    up)
        start
        ;;
    down)
        stop
        ;;
    status)
        show_status
        ;;
    logs)
        show_logs
        ;;
    restart)
        stop || echo "rotmud: the previous process did not stop cleanly" >&2
        start
        ;;
esac
