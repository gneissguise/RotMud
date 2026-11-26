#!/usr/bin/env bash
# The load-test store and dashboard: Prometheus holds what a k6 run pushes, Grafana draws it. Both
# come from tools/k6-stack/compose.yaml, listen on 127.0.0.1 only, and are started by this script
# rather than by hand so the URLs, the wait, and the teardown are the same for everyone.
#
#   tools/k6-stack.sh up                 start the stack and wait for both services to answer
#   tools/k6-stack.sh run performance    start it if needed, then push a scenario's metrics to it
#   tools/k6-stack.sh run load --ephemeral   anything else is passed to tools/k6.sh
#   tools/k6-stack.sh status             what is running, and whether both services answer
#   tools/k6-stack.sh logs               follow both services
#   tools/k6-stack.sh down               stop it, keeping the samples
#   tools/k6-stack.sh down --purge       stop it and delete the samples
#   tools/k6-stack.sh --check            only verify docker, compose, and the compose file
#
# The stack is an addition, never a dependency: tools/k6.sh runs every scenario without it and
# prints its summaries as before. What changes with `run` is that the same run also pushes, so the
# dashboard shows history rather than one run's numbers.
#
# Samples are kept for seven days (the retention in compose.yaml) and two named volumes hold them.
# Nothing leaves the machine: Grafana's update check, usage reporting, and news feed are off, and
# anonymous access is read-only, so a viewer cannot change the provisioned dashboard.
#
# Environment: MUD_K6_PROMETHEUS_PORT (9090), MUD_K6_GRAFANA_PORT (3000),
# MUD_K6_GRAFANA_PASSWORD (rotmud-k6), DOCKER (docker).
set -euo pipefail

root=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd)
docker=${DOCKER:-docker}
compose_file=$root/tools/k6-stack/compose.yaml
prometheus_port=${MUD_K6_PROMETHEUS_PORT:-9090}
grafana_port=${MUD_K6_GRAFANA_PORT:-3000}
prometheus_url=http://127.0.0.1:$prometheus_port
grafana_url=http://127.0.0.1:$grafana_port

usage() {
    echo "usage: tools/k6-stack.sh [--check] up|down [--purge]|status|logs|run <scenario> [args...]" >&2
}

compose() {
    "$docker" compose -f "$compose_file" "$@"
}

# Nothing else in the file should run when docker is missing: a stack that cannot start should say
# so once, in the place that decided it.
require_docker() {
    if ! command -v "$docker" >/dev/null 2>&1; then
        echo "k6-stack: $docker is not on PATH. Install Docker Engine or Docker Desktop." >&2
        exit 1
    fi

    if ! "$docker" compose version >/dev/null 2>&1; then
        echo "k6-stack: $docker compose is not available. Install the compose plugin." >&2
        exit 1
    fi
}

# Grafana answers /api/health with a JSON body and 200 once it is serving, which is later than the
# container being up: the provisioning has run by then and the dashboard is there to load.
wait_for_grafana() {
    for _ in $(seq 1 120); do
        if curl -fsS --max-time 2 "$grafana_url/api/health" >/dev/null 2>&1; then
            return 0
        fi

        sleep 1
    done

    echo "k6-stack: Grafana did not answer at $grafana_url after 120s; try tools/k6-stack.sh logs" >&2
    return 1
}

wait_for_prometheus() {
    for _ in $(seq 1 60); do
        if curl -fsS --max-time 2 "$prometheus_url/-/ready" >/dev/null 2>&1; then
            return 0
        fi

        sleep 1
    done

    echo "k6-stack: Prometheus did not answer at $prometheus_url after 60s; try tools/k6-stack.sh logs" >&2
    return 1
}

print_urls() {
    cat <<EOF
k6-stack: Prometheus $prometheus_url (remote write: $prometheus_url/api/v1/write)
k6-stack: Grafana    $grafana_url/d/rotmud-k6/rotmud-k6?orgId=1
k6-stack:            anonymous view only; the admin password is MUD_K6_GRAFANA_PASSWORD
k6-stack: push a run with: tools/k6-stack.sh run <performance|load|stress|smoke>
EOF
}

up() {
    # --wait blocks until both healthchecks pass, which is what makes the URLs safe to print.
    compose up -d --wait
    wait_for_prometheus
    wait_for_grafana
    print_urls
}

command=up
purge=0

while [[ $# -gt 0 ]]; do
    case $1 in
        --check)
            command=--check
            shift
            ;;
        --purge)
            purge=1
            shift
            ;;
        up | down | status | logs | --help | -h)
            command=$1
            shift
            ;;
        run)
            command=run
            shift
            break
            ;;
        *)
            echo "k6-stack: unknown argument $1" >&2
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
        echo "k6-stack: $docker $($docker --version | awk '{ print $3 }' | tr -d ,)"
        echo "k6-stack: compose file validates"
        exit 0
        ;;
esac

require_docker

case $command in
    up)
        up
        ;;
    down)
        if [[ $purge -eq 1 ]]; then
            compose down --volumes
            echo "k6-stack: stopped, and the samples and dashboards state are gone"
        else
            compose down
            echo "k6-stack: stopped; the samples are kept (down --purge deletes them)"
        fi
        ;;
    status)
        compose ps
        curl -fsS --max-time 5 "$prometheus_url/api/v1/status/runtimeinfo" >/dev/null 2>&1 \
            && echo "k6-stack: Prometheus answering at $prometheus_url" \
            || echo "k6-stack: Prometheus not answering (run: tools/k6-stack.sh up)"
        curl -fsS --max-time 5 "$grafana_url/api/health" >/dev/null 2>&1 \
            && echo "k6-stack: Grafana answering at $grafana_url" \
            || echo "k6-stack: Grafana not answering (run: tools/k6-stack.sh up)"
        ;;
    logs)
        compose logs --follow
        ;;
    run)
        if [[ $# -eq 0 ]]; then
            echo "k6-stack: run needs a scenario" >&2
            usage
            exit 2
        fi

        up
        exec "$root/tools/k6.sh" --prometheus "$prometheus_url/api/v1/write" "$@"
        ;;
esac
