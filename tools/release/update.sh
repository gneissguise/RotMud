#!/usr/bin/env bash
# Updates an existing RotMud installation from an unpacked release tarball.
#
#   tar -xzf rotmud-0.2.0-linux-x64.tar.gz
#   sudo ./rotmud-0.2.0-linux-x64/update.sh
#
# The shipped tree is replaced, content/data and content/logs are left alone, and stale files in
# content/area, content/migrations, and content/wwwroot are removed so the install matches the
# release. The previous binary and settings are kept as <name>.previous until the new service
# starts, and restored automatically when it does not.
#
# The flags below exist so a test can run without root:
#   --prefix, --user, --group, --systemd-dir, --config-dir, --root-owner, --service-owner,
#   --no-systemd, --no-start.
set -euo pipefail

prefix=/opt/rotmud
service_user=rotmud
service_group=
systemd_dir=/etc/systemd/system
config_dir=/etc/rotmud
root_owner=root:root
service_owner=
unit_name=rotmud
do_systemd=1
do_start=1

die() {
    echo "update: $*" >&2
    exit 1
}

log() {
    echo "update: $*"
}

usage() {
    cat >&2 <<'EOF'
usage: update.sh [options]

Replaces an existing RotMud installation with the release this script ships with. It refuses,
before stopping the service, when this host cannot load the new binary: glibc older than 2.38, or
libicu missing.

  --prefix DIR          install root (default /opt/rotmud)
  --user NAME           service account (default rotmud)
  --group NAME          service group (default: the same as --user)
  --systemd-dir DIR     unit directory (default /etc/systemd/system)
  --config-dir DIR      environment directory (default /etc/rotmud)
  --root-owner OWNER    owner of the shipped tree (default root:root)
  --service-owner OWNER owner of content/data and content/logs (default the service account)
  --no-systemd          do not touch the unit or environment file (test only)
  --no-start            write the unit but do not run systemctl (test or container only)
  -h, --help            this text

Run as root for a real update.
EOF
}

while (($#)); do
    case $1 in
        --prefix)
            prefix=${2:?--prefix needs a value}
            shift 2
            ;;
        --user)
            service_user=${2:?--user needs a value}
            shift 2
            ;;
        --group)
            service_group=${2:?--group needs a value}
            shift 2
            ;;
        --systemd-dir)
            systemd_dir=${2:?--systemd-dir needs a value}
            shift 2
            ;;
        --config-dir)
            config_dir=${2:?--config-dir needs a value}
            shift 2
            ;;
        --root-owner)
            root_owner=${2:?--root-owner needs a value}
            shift 2
            ;;
        --service-owner)
            service_owner=${2:?--service-owner needs a value}
            shift 2
            ;;
        --no-systemd)
            do_systemd=0
            shift
            ;;
        --no-start)
            do_start=0
            shift
            ;;
        --help | -h)
            usage
            exit 0
            ;;
        *)
            echo "update: unknown argument '$1'" >&2
            usage
            exit 2
            ;;
    esac
done

[[ -n $service_group ]] || service_group=$service_user
[[ -n $service_owner ]] || service_owner=$service_user:$service_group

payload=$(cd -- "$(dirname -- "$(readlink -f -- "$0")")" && pwd)

for required in RotMud.Server libe_sqlite3.so appsettings.json content/area/area.lst content/migrations content/wwwroot/index.html; do
    [[ -e $payload/$required ]] || die "the release is incomplete: $payload/$required is missing."
done

libicu_present() {
    local dir

    if command -v ldconfig >/dev/null 2>&1 && ldconfig -p 2>/dev/null | grep -q 'libicuuc'; then
        return 0
    fi

    for dir in /usr/lib/* /usr/lib64 /lib/* /lib64; do
        if compgen -G "$dir/libicuuc.so*" >/dev/null; then
            return 0
        fi
    done

    return 1
}

# The release is a native binary linked against the build host's glibc and loads ICU at startup.
# Both are host packages, so check them before touching anything on the machine.
preflight() {
    local output

    if command -v ldd >/dev/null 2>&1; then
        output=$(ldd "$payload/RotMud.Server" 2>&1 || true)

        if grep -q 'not found' <<<"$output"; then
            printf '%s\n' "$output" >&2
            die "this host cannot load the binary: it needs glibc 2.38 or newer and every library the loader lists. Build on an older glibc for an older target."
        fi
    fi

    if ! libicu_present; then
        die "libicu is missing; the server fails at startup without it. Install libicu (Debian or Ubuntu: libicu<version>, Fedora or RHEL: libicu, Arch: icu) and rerun."
    fi
}

preflight

[[ -e $prefix/RotMud.Server ]] || die "no installation found at $prefix. Run install.sh first."

if ((do_systemd && do_start)) && [[ $(id -u) -ne 0 ]]; then
    die "systemctl needs root; pass --no-start or --no-systemd in a test."
fi

if [[ $(id -u) -ne 0 && $root_owner != "$(id -un):$(id -gn)" ]]; then
    die "run as root, or pass --root-owner with your own account in a test."
fi

if ((do_systemd && do_start)); then
    systemctl stop "$unit_name" >/dev/null 2>&1 || true
    log "stopped $unit_name"
fi

# Keep the two files an operator is most likely to have touched. They are restored when the new
# build does not start.
[[ -f $prefix/RotMud.Server ]] && cp -a "$prefix/RotMud.Server" "$prefix/RotMud.Server.previous"
[[ -f $prefix/appsettings.json ]] && cp -a "$prefix/appsettings.json" "$prefix/appsettings.json.previous"

# Replace the shipped tree, leaving runtime state untouched.
tar -C "$payload" -cf - \
    --exclude=./install.sh \
    --exclude=./update.sh \
    --exclude=./uninstall.sh \
    --exclude=./content/data \
    --exclude=./content/logs . |
    tar -C "$prefix" -xf - --no-same-owner

owner_of() {
    stat -c '%U:%G' "$1"
}

ensure_runtime_dir() {
    local path=$1 owner=$2

    if [[ ! -d $path ]]; then
        install -d -m 0750 "$path"
    fi

    if [[ $(owner_of "$path") != "$owner" ]]; then
        chown -R "$owner" "$path"
    fi
}

# Remove files the new release no longer ships, without touching runtime state.
prune_stale() {
    local list
    list=$(mktemp)

    comm -23 \
        <(cd "$prefix" && find content/area content/migrations content/wwwroot -type f -print 2>/dev/null | sort) \
        <(cd "$payload" && find content/area content/migrations content/wwwroot -type f -print 2>/dev/null | sort) \
        >"$list"

    while IFS= read -r stale; do
        [[ -n $stale ]] || continue
        rm -f "$prefix/$stale"
        log "removed stale $stale"
    done <"$list"

    comm -23 \
        <(cd "$prefix" && find content -maxdepth 1 -type f -name '*.are' -print 2>/dev/null | sort) \
        <(cd "$payload" && find content -maxdepth 1 -type f -name '*.are' -print 2>/dev/null | sort) \
        >"$list"

    while IFS= read -r stale; do
        [[ -n $stale ]] || continue
        rm -f "$prefix/$stale"
        log "removed stale $stale"
    done <"$list"

    rm -f "$list"

    find "$prefix/content/area" "$prefix/content/migrations" "$prefix/content/wwwroot" \
        -depth -type d -empty -delete 2>/dev/null || true
}

prune_stale

if [[ $(owner_of "$prefix") != "$root_owner" ]]; then
    chown -R "$root_owner" "$prefix"
fi

ensure_runtime_dir "$prefix/content/data" "$service_owner"
ensure_runtime_dir "$prefix/content/logs" "$service_owner"

write_unit() {
    local unit=$systemd_dir/$unit_name.service

    install -d -m 0755 "$systemd_dir"
    cat >"$unit" <<EOF
[Unit]
Description=RotMud MUD server
After=network-online.target
Wants=network-online.target

[Service]
Type=simple
User=$service_user
Group=$service_group
WorkingDirectory=$prefix
EnvironmentFile=-$config_dir/rotmud.env
ExecStart=$prefix/RotMud.Server
KillSignal=SIGTERM
TimeoutStopSec=35
Restart=on-failure
RestartSec=5
NoNewPrivileges=true
PrivateTmp=true
ProtectSystem=strict
ProtectHome=true
ReadWritePaths=$prefix/content/data $prefix/content/logs

[Install]
WantedBy=multi-user.target
EOF
    chmod 0644 "$unit"
    log "wrote $unit"
}

restore_previous() {
    if [[ -f $prefix/RotMud.Server.previous ]]; then
        cp -a "$prefix/RotMud.Server.previous" "$prefix/RotMud.Server"
    fi

    if [[ -f $prefix/appsettings.json.previous ]]; then
        cp -a "$prefix/appsettings.json.previous" "$prefix/appsettings.json"
    fi
}

if ((do_systemd)); then
    write_unit

    if ((do_start)); then
        systemctl daemon-reload
        systemctl enable "$unit_name" >/dev/null
        systemctl restart "$unit_name"

        for _ in $(seq 1 20); do
            systemctl is-active --quiet "$unit_name" && break
            sleep 0.5
        done

        if ! systemctl is-active --quiet "$unit_name"; then
            systemctl --no-pager --full status "$unit_name" || true
            restore_previous
            systemctl restart "$unit_name" || true
            die "the new build did not start; restored the previous binary and settings. See: journalctl -u $unit_name"
        fi

        log "service $unit_name is active"
    else
        log "unit written; start it with: systemctl restart $unit_name"
    fi
fi

log "updated $prefix"
