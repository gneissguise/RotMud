#!/usr/bin/env bash
# The RotMud server in a container, for a host that has docker and no systemd.
#
#   tools/rotmud-stack.sh up               seed the content tree, build, start, wait for /healthz
#   tools/rotmud-stack.sh build            seed and build the image without starting it
#   tools/rotmud-stack.sh down             stop it, keeping the content tree
#   tools/rotmud-stack.sh down --purge     stop it and delete the stack's own content tree
#   tools/rotmud-stack.sh status           what is running, and whether /healthz answers
#   tools/rotmud-stack.sh logs             follow the server log
#   tools/rotmud-stack.sh shell            open a shell in the running container
#   tools/rotmud-stack.sh content          print the host paths for settings, database, and logs
#   tools/rotmud-stack.sh backup           write a backup now; --out FILE copies it out
#   tools/rotmud-stack.sh list             what backups exist
#   tools/rotmud-stack.sh prune            apply retention now
#   tools/rotmud-stack.sh restore --from FILE   stop, restore, start
#   tools/rotmud-stack.sh --check          verify docker, compose, the compose file, and the content tree
#
# The image is built from the release tarball in artifacts/release, exactly what package.sh produced, so
# nothing is compiled here. The whole content/ tree is mounted from the host, not a named volume: area
# files, the browser client, the database, the backups, and the logs are files an operator can read and
# edit. The stack runs as the account that started it, so those files stay that account's.
#
# MUD_ROTMUD_CONTENT points at a different content tree. MUD_ROTMUD_ENV_FILE names the settings file
# (tools/rotmud-stack/stack.env by default). MUD_ROTMUD_ARCHIVE names a different tarball.
# MUD_ROTMUD_PORT changes the host port, DOCKER names the binary, and MUD_ROTMUD_PROJECT runs the stack
# with a separate compose project.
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
content=${MUD_ROTMUD_CONTENT:-$root/artifacts/stack/content}
env_file=${MUD_ROTMUD_ENV_FILE:-$root/tools/rotmud-stack/stack.env}
default_content=$root/artifacts/stack/content
out=
from=
keep=
days=
retain=
reseed=0

usage() {
    echo "usage: tools/rotmud-stack.sh [--check] up|build|content|backup|list|prune|restore|down [--purge]|status|logs|shell" >&2
}

die() {
    echo "rotmud-stack: $*" >&2
    exit 1
}

# Root inside a container is a bad default. A root operator gets the image's own uid, and only the two
# runtime directories are handed over, never the corpus or the client.
if [[ $(id -u) -eq 0 ]]; then
    run_uid=10001
    run_gid=10001
else
    run_uid=$(id -u)
    run_gid=$(id -g)
fi

compose() {
    local -a args=(compose -f "$compose_file")

    if [[ -n $project ]]; then
        args+=(-p "$project")
    fi

    MUD_ROTMUD_PORT=$port \
        MUD_ROTMUD_CONTENT=$content \
        MUD_ROTMUD_ENV_FILE=$env_file \
        MUD_ROTMUD_UID=$run_uid \
        MUD_ROTMUD_GID=$run_gid \
        "$docker" "${args[@]}" "$@"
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

# The content tree is the host's, seeded once from the release. Re-seeding copies the shipped files
# over it and never touches data or logs, which is the same split install.sh and update.sh make.
seed_content() {
    mkdir -p "$content"
    [[ -f $env_file ]] || die "$env_file is missing; MUD_ROTMUD_ENV_FILE names the settings file."

    if [[ ! -f $content/area/area.lst || $reseed -eq 1 ]]; then
        stage_release
        echo "rotmud-stack: seeding $content from $(basename "$archive")"
        cp -a "$stage"/content/. "$content"/
    fi

    mkdir -p "$content/data" "$content/logs"

    if [[ $(id -u) -eq 0 ]]; then
        chown -R "$run_uid:$run_gid" "$content/data" "$content/logs"
    fi
}

build_image() {
    stage_release
    echo "rotmud-stack: building $image"
    "$docker" build -t "$image" -f "$dockerfile" "$stage" >/dev/null
}

server() {
    compose exec -T rotmud /opt/rotmud/RotMud.Server "$@"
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
rotmud-stack: content tree: $content
rotmud-stack:   database: $content/data/rotmud.db
rotmud-stack:   backups:  $content/data
rotmud-stack:   settings: $env_file
EOF

    if [[ -n $project ]]; then
        echo "rotmud-stack: compose project $project"
    fi
}

print_content() {
    cat <<EOF
rotmud-stack: content tree $content
rotmud-stack:   area files, client, and migrations are editable in place
rotmud-stack:   database $content/data/rotmud.db
rotmud-stack:   backups  $content/data/rotmud-YYYYMMDD.db
rotmud-stack:   logs     $content/logs
rotmud-stack:   settings $env_file
EOF

    if [[ ! -d $content ]]; then
        echo "rotmud-stack: the tree does not exist yet; run tools/rotmud-stack.sh up" >&2
    elif [[ ! -w $content/data ]]; then
        echo "rotmud-stack: $content/data is not writable by $(id -un); the stack runs as uid $run_uid" >&2
    fi
}

command=up
purge=0

while [[ $# -gt 0 ]]; do
    case $1 in
        --check | up | build | down | status | logs | shell | content | backup | list | prune | restore | --help | -h)
            command=$1
            shift
            ;;
        --purge)
            purge=1
            shift
            ;;
        --content)
            content=${2:?--content needs a directory}
            shift 2
            ;;
        --out)
            out=${2:?--out needs a file}
            shift 2
            ;;
        --from)
            from=${2:?--from needs a file}
            shift 2
            ;;
        --keep)
            keep=${2:?--keep needs a number}
            shift 2
            ;;
        --days)
            days=${2:?--days needs a number}
            shift 2
            ;;
        --retain)
            retain=${2:?--retain needs count, age, or both}
            shift 2
            ;;
        --reseed)
            reseed=1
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
        sed -n '2,26p' "${BASH_SOURCE[0]}" | sed 's/^# \{0,1\}//'
        exit 0
        ;;
    --check)
        require_docker
        compose config --quiet
        echo "rotmud-stack: $docker $($docker --version | awk '{ print $3 }' | tr -d ,)"
        echo "rotmud-stack: compose file validates"
        echo "rotmud-stack: host port $port maps to container 5000"
        print_content

        if [[ -n $project ]]; then
            echo "rotmud-stack: compose project $project"
        fi

        exit 0
        ;;
esac

require_docker

case $command in
    up)
        seed_content
        build_image
        compose up -d --wait --wait-timeout 120
        wait_for_health
        print_endpoints
        ;;
    build)
        seed_content
        build_image
        ;;
    content)
        print_content
        ;;
    backup)
        seed_content
        args=(--backup)

        if [[ -n $out ]]; then
            # The content tree is a bind mount, so writing the copy into it puts the file on the host
            # directly. A dot-prefixed name keeps retention from counting a file that is only passing
            # through, and docker cp is avoided because it cannot read a tmpfs path.
            transient=$content/data/.rotmud-export-$$.db
            server --backup --out "/opt/rotmud/content/data/.rotmud-export-$$.db"
            mv -- "$transient" "$out"
            echo "rotmud-stack: copied the backup to $out"
        else
            server "${args[@]}"
            echo "rotmud-stack: backups are in $content/data"
        fi
        ;;
    list)
        server --backups
        ;;
    prune)
        args=(--prune-backups)

        if [[ -n $keep ]]; then
            args+=(--keep "$keep")
        fi

        if [[ -n $days ]]; then
            args+=(--days "$days")
        fi

        if [[ -n $retain ]]; then
            args+=(--retain "$retain")
        fi

        server "${args[@]}"
        ;;
    restore)
        [[ -n $from ]] || die "restore needs --from FILE."
        [[ -f $from ]] || die "$from does not exist."
        seed_content

        # The file has to be inside the mounted tree for the container to see it. A backup already in
        # content/data is used where it is; anything else is copied in beside the database.
        from=$(cd -- "$(dirname -- "$from")" && pwd)/$(basename -- "$from")

        case $from in
            "$content"/*)
                inside=/opt/rotmud/content/${from#"$content"/}
                ;;
            *)
                cp "$from" "$content/data/$(basename -- "$from")"
                inside=/opt/rotmud/content/data/$(basename -- "$from")
                echo "rotmud-stack: copied $from to $content/data"
                ;;
        esac

        echo "rotmud-stack: stopping the stack for the restore"
        compose stop

        status=0
        compose run --rm --no-deps rotmud /opt/rotmud/RotMud.Server --restore "$inside" || status=$?

        echo "rotmud-stack: starting the stack"
        compose up -d --wait --wait-timeout 120 || true

        if ((status == 0)); then
            wait_for_health
        fi

        exit "$status"
        ;;
    down)
        if [[ $purge -eq 1 ]]; then
            compose down --remove-orphans

            if [[ $content == "$default_content" ]]; then
                rm -rf "$content"
                echo "rotmud-stack: stopped, and $content is gone"
            else
                echo "rotmud-stack: stopped; $content is not the stack's own tree, so it was left alone"
            fi
        else
            compose down --remove-orphans
            echo "rotmud-stack: stopped; the content tree at $content is kept"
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
