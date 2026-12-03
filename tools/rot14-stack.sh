#!/usr/bin/env bash
# The original ROT 1.4 C engine in a container, so a ported behavior can be checked against the
# source that defines it. This is a comparison server, not a gate: no test script starts it, and
# every suite passes with nothing running.
#
#   tools/rot14-stack.sh up             build and start it, wait for the telnet port, print the endpoints
#   tools/rot14-stack.sh down           stop it, keeping the characters and logs
#   tools/rot14-stack.sh down --purge   stop it and delete the volumes
#   tools/rot14-stack.sh status         what is running, and whether both ports answer
#   tools/rot14-stack.sh logs           follow the engine's log
#   tools/rot14-stack.sh shell          open a shell in the running container
#   tools/rot14-stack.sh build          build the image without starting it
#   tools/rot14-stack.sh --check        verify docker, compose, and the compose file
#
# The engine listens on the classic ROT ports: telnet 4001 and the who-file trigger 4080. Both are
# published on loopback. MUD_ROT14_PORT and MUD_ROT14_WWW_PORT change the host side; DOCKER names
# the binary if it is not `docker`. MUD_ROT14_PROJECT runs the stack under a separate compose project
# and its own volumes, which is how a comparison run avoids the characters and logs of the normal
# stack.
set -euo pipefail

root=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd)
docker=${DOCKER:-docker}
compose_file=$root/tools/rot14-stack/compose.yaml
port=${MUD_ROT14_PORT:-4001}
www_port=${MUD_ROT14_WWW_PORT:-4080}
project=${MUD_ROT14_PROJECT:-}
parity_seed=${MUD_PARITY_SEED:-}

usage() {
    echo "usage: tools/rot14-stack.sh [--check] up|build|down [--purge]|status|logs|shell" >&2
}

compose() {
    if [[ -n $project ]]; then
        MUD_ROT14_PORT=$port MUD_ROT14_WWW_PORT=$www_port MUD_PARITY_SEED=$parity_seed \
            "$docker" compose -p "$project" -f "$compose_file" "$@"
    else
        MUD_ROT14_PORT=$port MUD_ROT14_WWW_PORT=$www_port MUD_PARITY_SEED=$parity_seed \
            "$docker" compose -f "$compose_file" "$@"
    fi
}

# Nothing else in the file should run when docker is missing: a stack that cannot start should say
# so once, in the place that decided it.
require_docker() {
    if ! command -v "$docker" >/dev/null 2>&1; then
        echo "rot14-stack: $docker is not on PATH. Install Docker Engine or Docker Desktop." >&2
        exit 1
    fi

    if ! "$docker" compose version >/dev/null 2>&1; then
        echo "rot14-stack: $docker compose is not available. Install the compose plugin." >&2
        exit 1
    fi
}

# The healthcheck waits for the telnet port inside the container. This second wait covers the host
# mapping, so a busy host port is a failure with the port named rather than a curl that hangs.
wait_for_telnet() {
    for ((attempt = 0; attempt < 60; attempt++)); do
        if bash -c "</dev/tcp/127.0.0.1/$port" 2>/dev/null; then
            return 0
        fi

        sleep 1
    done

    echo "rot14-stack: nothing answered on 127.0.0.1:$port after 60s; try tools/rot14-stack.sh logs" >&2
    return 1
}

print_endpoints() {
    cat <<EOF
rot14-stack: original ROT 1.4 listening on 127.0.0.1:$port
rot14-stack:   login with: telnet 127.0.0.1 $port
rot14-stack:   who-file trigger on 127.0.0.1:$www_port; connect and it rewrites area/rot.who
rot14-stack: characters and logs are kept in named volumes (down --purge deletes them)
EOF

    if [[ -n $project ]]; then
        echo "rot14-stack: compose project $project"
    fi
}

command=up
purge=0

while [[ $# -gt 0 ]]; do
    case $1 in
        --check | up | build | status | logs | shell | down | --help | -h)
            command=$1
            shift
            ;;
        --purge)
            purge=1
            shift
            ;;
        *)
            echo "rot14-stack: unknown argument $1" >&2
            usage
            exit 2
            ;;
    esac
done

case $command in
    -h | --help)
        sed -n '2,20p' "${BASH_SOURCE[0]}" | sed 's/^# \{0,1\}//'
        exit 0
        ;;
    --check)
        require_docker
        compose config --quiet
        echo "rot14-stack: $docker $($docker --version | awk '{ print $3 }' | tr -d ,)"
        echo "rot14-stack: compose file validates"
        echo "rot14-stack: host ports $port (telnet) and $www_port (who trigger)"

        if [[ -n $project ]]; then
            echo "rot14-stack: compose project $project"
        fi

        exit 0
        ;;
esac

require_docker

case $command in
    up)
        compose up -d --build --wait --wait-timeout 120
        wait_for_telnet
        print_endpoints
        ;;
    build)
        compose build
        ;;
    down)
        if [[ $purge -eq 1 ]]; then
            compose down --volumes --remove-orphans
            echo "rot14-stack: stopped, and the characters and logs are gone"
        else
            compose down --remove-orphans
            echo "rot14-stack: stopped; characters and logs are kept (down --purge deletes them)"
        fi
        ;;
    status)
        compose ps
        if bash -c "</dev/tcp/127.0.0.1/$port" 2>/dev/null; then
            echo "rot14-stack: telnet answering on 127.0.0.1:$port"
        else
            echo "rot14-stack: telnet not answering on 127.0.0.1:$port (run: tools/rot14-stack.sh up)"
        fi
        if bash -c "</dev/tcp/127.0.0.1/$www_port" 2>/dev/null; then
            echo "rot14-stack: who trigger answering on 127.0.0.1:$www_port"
        else
            echo "rot14-stack: who trigger not answering on 127.0.0.1:$www_port (run: tools/rot14-stack.sh up)"
        fi
        ;;
    logs)
        compose logs --follow
        ;;
    shell)
        compose exec rot14 bash
        ;;
esac
