#!/usr/bin/env bash
# The RotMud server in a container, for a host that has docker and no systemd.
#
#   tools/rotmud-stack.sh up             stage the release, build the image, start it, wait for /healthz
#   tools/rotmud-stack.sh build          stage and build the image without starting it
#   tools/rotmud-stack.sh down           stop it, keeping the database and logs
#   tools/rotmud-stack.sh down --purge   stop it and delete the volumes
#   tools/rotmud-stack.sh status         what is running, and whether /healthz answers
#   tools/rotmud-stack.sh logs           follow the server log
#   tools/rotmud-stack.sh shell          open a shell in the running container
#   tools/rotmud-stack.sh --check        verify docker, compose, and the compose file
#
# The image is built from the release tarball in artifacts/release, exactly what package.sh produced,
# so nothing is compiled here and the container runs the same binary the install scripts ship.
# MUD_ROTMUD_ARCHIVE names a different tarball. MUD_ROTMUD_PORT changes the host port, DOCKER names
# the binary, and MUD_ROTMUD_PROJECT runs the stack on its own volumes so a second instance can be
# started beside the first.
set -euo pipefail

root=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd)
docker=${DOCKER:-docker}
compose_file=$root/tools/rotmud-stack/compose.yaml
dockerfile=$root/tools/rotmud-stack/Dockerfile
stage=$root/artifacts/release/.stack-image
image=rotmud/rotmud:local
port=${MUD_ROTMUD_PORT:-5000}
project=${MUD_ROTMUD_PROJECT:-}
archive=${MUD_ROTMUD_ARCHIVE:-}

usage() {
    echo "usage: tools/rotmud-stack.sh [--check] up|build|down [--purge]|status|logs|shell" >&2
}

compose() {
    if [[ -n $project ]]; then
        MUD_ROTMUD_PORT=$port "$docker" compose -p "$project" -f "$compose_file" "$@"
    else
        MUD_ROTMUD_PORT=$port "$docker" compose -f "$compose_file" "$@"
    fi
}

require_docker() {
    if ! command -v "$docker" >/dev/null 2>&1; then
        echo "rotmud-stack: $docker is not on PATH. Install Docker Engine or Docker Desktop." >&2
        exit 1
    fi

    if ! "$docker" compose version >/dev/null 2>&1; then
        echo "rotmud-stack: $docker compose is not available. Install the compose plugin." >&2
        exit 1
    fi
}

latest_archive() {
    local newest

    newest=$(ls -1t "$root"/artifacts/release/rotmud-*-linux-*.tar.gz 2>/dev/null | head -1 || true)

    if [[ -z $newest ]]; then
        echo "rotmud-stack: no release archive in artifacts/release. Run tools/release/package.sh first." >&2
        return 1
    fi

    echo "$newest"
}

stage_release() {
    [[ -n $archive ]] || archive=$(latest_archive)
    [[ -f $archive ]] || {
        echo "rotmud-stack: $archive does not exist." >&2
        return 1
    }

    echo "rotmud-stack: staging $(basename "$archive")"
    rm -rf "$stage"
    mkdir -p "$stage"
    tar -xzf "$archive" -C "$stage" --strip-components=1
}

build_image() {
    stage_release
    echo "rotmud-stack: building $image"
    "$docker" build -t "$image" -f "$dockerfile" "$stage" >/dev/null
}

# The healthcheck inside the container cannot prove the host mapping is right, so the wrapper polls
# the published port and names the URL when it does not answer.
wait_for_health() {
    for ((attempt = 1; attempt <= 60; attempt++)); do
        if curl -fsS --max-time 2 "http://127.0.0.1:$port/healthz" >/dev/null 2>&1; then
            return 0
        fi

        sleep 1
    done

    echo "rotmud-stack: /healthz did not answer on 127.0.0.1:$port after 60s; try tools/rotmud-stack.sh logs" >&2
    return 1
}

print_endpoints() {
    local body

    body=$(curl -fsS --max-time 5 "http://127.0.0.1:$port/healthz" || true)

    cat <<EOF
rotmud-stack: server listening on http://127.0.0.1:$port
rotmud-stack:   health: http://127.0.0.1:$port/healthz
rotmud-stack:   client: http://127.0.0.1:$port/
rotmud-stack:   $body
rotmud-stack: the database and logs are kept in named volumes (down --purge deletes them)
EOF

    if [[ -n $project ]]; then
        echo "rotmud-stack: compose project $project"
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
            echo "rotmud-stack: unknown argument $1" >&2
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
        echo "rotmud-stack: $docker $($docker --version | awk '{ print $3 }' | tr -d ,)"
        echo "rotmud-stack: compose file validates"
        echo "rotmud-stack: host port $port maps to container 5000"

        if [[ -n $project ]]; then
            echo "rotmud-stack: compose project $project"
        fi

        exit 0
        ;;
esac

require_docker

case $command in
    up)
        build_image
        compose up -d --wait --wait-timeout 120
        wait_for_health
        print_endpoints
        ;;
    build)
        build_image
        ;;
    down)
        if [[ $purge -eq 1 ]]; then
            compose down --volumes --remove-orphans
            echo "rotmud-stack: stopped, and the database and logs are gone"
        else
            compose down --remove-orphans
            echo "rotmud-stack: stopped; the database and logs are kept (down --purge deletes them)"
        fi
        ;;
    status)
        compose ps
        if curl -fsS --max-time 2 "http://127.0.0.1:$port/healthz" >/dev/null 2>&1; then
            echo "rotmud-stack: /healthz answering on http://127.0.0.1:$port"
        else
            echo "rotmud-stack: /healthz not answering on http://127.0.0.1:$port (run: tools/rotmud-stack.sh up)"
        fi
        ;;
    logs)
        compose logs --follow
        ;;
    shell)
        compose exec rotmud sh
        ;;
esac
