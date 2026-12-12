#!/usr/bin/env bash
# Installs RotMud from an unpacked release tarball onto a server.
#
# Run it as root from the directory the archive extracted, for example:
#
#   tar -xzf rotmud-1.0.0-linux-x64.tar.gz
#   sudo ./rotmud-1.0.0-linux-x64/install.sh
#
# It creates or verifies the service account, installs the release under /opt/rotmud, makes the
# shipped tree root-owned and the runtime directories service-owned, and writes a systemd unit.
# An existing installation is refused; use update.sh for that.
#
# The flags below exist so a test can run without root. They are not needed on a server:
#   --prefix, --user, --group, --port, --systemd-dir, --config-dir, --root-owner, --service-owner,
#   --no-user, --no-systemd, --no-start, --force.
set -euo pipefail

prefix=/opt/rotmud
service_user=rotmud
service_group=
port=5000
systemd_dir=/etc/systemd/system
config_dir=/etc/rotmud
root_owner=root:root
service_owner=
unit_name=rotmud
do_user=1
do_systemd=1
do_start=1
force=0

die() {
    echo "install: $*" >&2
    exit 1
}

log() {
    echo "install: $*"
}

usage() {
    cat >&2 <<'EOF'
usage: install.sh [options]

Installs an unpacked RotMud release to /opt/rotmud and registers a systemd service. It refuses,
before changing anything, when this host cannot load the binary: glibc older than 2.38, or libicu
missing.

  --prefix DIR          install root (default /opt/rotmud)
  --user NAME           service account (default rotmud)
  --group NAME          service group (default: the same as --user)
  --port PORT           TCP port written to the service environment (default 5000)
  --systemd-dir DIR     unit directory (default /etc/systemd/system)
  --config-dir DIR      environment directory (default /etc/rotmud)
  --root-owner OWNER    owner of the shipped tree (default root:root)
  --service-owner OWNER owner of content/data and content/logs (default the service account)
  --no-user             do not create or verify the service account (test only)
  --no-systemd          do not write the unit or environment file (test only)
  --no-start            write the unit but do not run systemctl (test or container only)
  --force               replace an existing installation in place
  -h, --help            this text

Run as root for a real installation.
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
        --port)
            port=${2:?--port needs a value}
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
        --no-user)
            do_user=0
            shift
            ;;
        --no-systemd)
            do_systemd=0
            shift
            ;;
        --no-start)
            do_start=0
            shift
            ;;
        --force)
            force=1
            shift
            ;;
        --help | -h)
            usage
            exit 0
            ;;
        *)
            echo "install: unknown argument '$1'" >&2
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

if ((do_user)) && [[ $(id -u) -ne 0 ]]; then
    die "run as root to create the service account, or pass --no-user in a test."
fi

if ((do_systemd && do_start)) && [[ $(id -u) -ne 0 ]]; then
    die "systemctl needs root; pass --no-start or --no-systemd in a test."
fi

if [[ -e $prefix/RotMud.Server && $force -eq 0 ]]; then
    die "$prefix already holds an installation. Run update.sh, or pass --force to reinstall."
fi

if ((do_user)); then
    if getent passwd "$service_user" >/dev/null; then
        shell=$(getent passwd "$service_user" | cut -d: -f7)
        log "user $service_user already exists (shell $shell)"
        case $shell in
            */nologin | */false) ;;
            *) echo "install: warning: $service_user's shell is $shell, not a nologin shell." >&2 ;;
        esac
    else
        nologin=/usr/sbin/nologin
        [[ -x $nologin ]] || nologin=/sbin/nologin
        [[ -x $nologin ]] || nologin=/bin/false
        useradd --system --user-group --home-dir "$prefix" --shell "$nologin" --comment "RotMud service" "$service_user"
        log "created system user $service_user with $nologin"
    fi
fi

if ((do_systemd && do_start)) && [[ -e $prefix/RotMud.Server ]]; then
    systemctl stop "$unit_name" >/dev/null 2>&1 || true
fi

install -d -m 0755 "$prefix"

# The scripts live at the root of the tarball, not in the installed tree.
tar -C "$payload" -cf - --exclude=./install.sh --exclude=./update.sh --exclude=./uninstall.sh . |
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

write_environment() {
    local env_file=$config_dir/rotmud.env

    install -d -m 0750 "$config_dir"
    if [[ $(id -u) -eq 0 ]]; then
        chown root:"$service_group" "$config_dir"
    fi

    if [[ -f $env_file ]]; then
        log "keeping the existing $env_file"
        return
    fi

    cat >"$env_file" <<EOF
ASPNETCORE_URLS=http://0.0.0.0:$port
ASPNETCORE_ENVIRONMENT=Production
EOF
    if [[ $(id -u) -eq 0 ]]; then
        chown root:"$service_group" "$env_file"
    fi
    chmod 0640 "$env_file"
    log "wrote $env_file"
}

if ((do_systemd)); then
    write_environment
    write_unit

    if ((do_start)); then
        systemctl daemon-reload
        systemctl enable "$unit_name" >/dev/null
        systemctl restart "$unit_name"

        for _ in $(seq 1 20); do
            systemctl is-active --quiet "$unit_name" && break
            sleep 0.5
        done

        if systemctl is-active --quiet "$unit_name"; then
            log "service $unit_name is active"
        else
            systemctl --no-pager --full status "$unit_name" || true
            die "service $unit_name did not become active; see: journalctl -u $unit_name"
        fi
    else
        log "unit written; start it with: systemctl enable --now $unit_name"
    fi
fi

log "installed to $prefix"
log "runtime state: $prefix/content/data ($service_owner)"
log "logs: $prefix/content/logs ($service_owner)"
