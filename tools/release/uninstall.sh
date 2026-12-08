#!/usr/bin/env bash
# Removes a RotMud installation.
#
#   sudo ./rotmud-0.1.0-linux-x64/uninstall.sh
#
# The service is stopped with SIGTERM (the graceful path that drains the save queue and folds the
# SQLite WAL) and waited out before anything is deleted. The unit, the environment file, and every
# shipped file under /opt/rotmud are then removed. Runtime state is kept unless --purge is given,
# and the service account is kept unless --remove-user is given.
#
# The flags below exist so a test can run without root:
#   --prefix, --user, --group, --systemd-dir, --config-dir, --no-systemd, --no-user, --purge,
#   --dry-run, --force.
set -euo pipefail

prefix=/opt/rotmud
service_user=rotmud
service_group=
systemd_dir=/etc/systemd/system
config_dir=/etc/rotmud
unit_name=rotmud
do_systemd=1
remove_user=0
purge=0
dry_run=0
force=0

die() {
    echo "uninstall: $*" >&2
    exit 1
}

log() {
    echo "uninstall: $*"
}

usage() {
    cat >&2 <<'EOF'
usage: uninstall.sh [options]

Stops the RotMud service and removes the files an install put on the machine.

  --prefix DIR          install root (default /opt/rotmud)
  --user NAME           service account (default rotmud)
  --group NAME          service group (default: the same as --user)
  --systemd-dir DIR     unit directory (default /etc/systemd/system)
  --config-dir DIR      environment directory (default /etc/rotmud)
  --no-systemd          do not call systemctl (test only); files are still removed
  --no-user             do not remove the service account (the default; kept for symmetry)
  --remove-user         delete the service account with userdel
  --purge               also delete content/data and content/logs, and the install directory
  --dry-run             print what would be removed without changing anything
  --force               remove even when RotMud.Server is already missing
  -h, --help            this text

Runtime state is kept by default. Run as root for a real uninstall.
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
        --no-systemd)
            do_systemd=0
            shift
            ;;
        --no-user)
            remove_user=0
            shift
            ;;
        --remove-user)
            remove_user=1
            shift
            ;;
        --purge)
            purge=1
            shift
            ;;
        --dry-run)
            dry_run=1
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
            echo "uninstall: unknown argument '$1'" >&2
            usage
            exit 2
            ;;
    esac
done

[[ -n $service_group ]] || service_group=$service_user

[[ -n $prefix && $prefix != / ]] || die "refusing to uninstall from '$prefix'."
[[ $prefix == /* ]] || die "--prefix must be an absolute path."

unit=$systemd_dir/$unit_name.service
env_file=$config_dir/rotmud.env

found=0
[[ -e $prefix/RotMud.Server ]] && found=1
[[ -e $unit ]] && found=1
[[ -e $env_file ]] && found=1
[[ -e $prefix/content/data ]] && found=1
[[ -e $prefix/content/logs ]] && found=1

if ((found == 0)); then
    log "nothing to remove for $prefix."
    exit 0
fi

if [[ ! -e $prefix/RotMud.Server && ! -e $unit && ! -e $env_file ]]; then
    if ((purge == 0 && force == 0)); then
        log "nothing to remove for $prefix."

        if [[ -e $prefix/content/data || -e $prefix/content/logs ]]; then
            log "runtime state remains at $prefix/content; pass --purge to remove it."
        fi

        exit 0
    fi
fi

if ((do_systemd)) && [[ $(id -u) -ne 0 ]]; then
    die "run as root to stop the service, or pass --no-systemd in a test."
fi

if ((remove_user)) && [[ $(id -u) -ne 0 ]]; then
    die "--remove-user needs root."
fi

run() {
    if ((dry_run)); then
        echo "would run: $*"
        return 0
    fi

    "$@"
}

remove_path() {
    local path=$1

    [[ -e $path ]] || return 0

    if ((dry_run)); then
        echo "would remove $path"
    else
        rm -rf -- "$path"
        log "removed $path"
    fi
}

if ((do_systemd)) && { [[ -e $unit ]] || systemctl cat "$unit_name" >/dev/null 2>&1; }; then
    log "stopping $unit_name with SIGTERM"
    run systemctl stop "$unit_name" || true

    if ((!dry_run)); then
        stopped=0
        for _ in $(seq 1 80); do
            if ! systemctl is-active --quiet "$unit_name"; then
                stopped=1
                break
            fi

            sleep 0.25
        done

        if ((stopped == 0)); then
            systemctl --no-pager --full status "$unit_name" || true
            die "$unit_name is still active; nothing was removed."
        fi
    fi

    run systemctl disable "$unit_name" || true
fi

remove_path "$unit"
remove_path "$env_file"

if [[ -d $config_dir ]]; then
    if ((dry_run)); then
        echo "would remove $config_dir when empty"
    else
        rmdir "$config_dir" 2>/dev/null || true
    fi
fi

if [[ -e $prefix/RotMud.Server ]] || ((purge)); then
    for entry in "$prefix"/*; do
        [[ -e $entry ]] || continue

        case $(basename -- "$entry") in
            content) ;;
            *) remove_path "$entry" ;;
        esac
    done

    if [[ -d $prefix/content ]]; then
        for entry in "$prefix/content"/*; do
            [[ -e $entry ]] || continue

            case $(basename -- "$entry") in
                data | logs) ;;
                *) remove_path "$entry" ;;
            esac
        done
    fi
elif ((force == 0)); then
    log "no binary at $prefix/RotMud.Server; left the tree alone."
fi

if ((purge)); then
    remove_path "$prefix/content/data"
    remove_path "$prefix/content/logs"

    if [[ -d $prefix/content ]]; then
        if ((dry_run)); then
            echo "would remove $prefix/content when empty"
        else
            rmdir "$prefix/content" 2>/dev/null || true
        fi
    fi

    if [[ -d $prefix ]]; then
        if ((dry_run)); then
            echo "would remove $prefix when empty"
        else
            rmdir "$prefix" 2>/dev/null || true
        fi
    fi
elif [[ -d $prefix/content/data || -d $prefix/content/logs ]]; then
    log "kept runtime state: $prefix/content/data $prefix/content/logs"
    log "pass --purge to remove it as well."
fi

if ((do_systemd)); then
    run systemctl daemon-reload || true
    run systemctl reset-failed "$unit_name" 2>/dev/null || true
fi

if ((remove_user)); then
    if getent passwd "$service_user" >/dev/null; then
        run userdel "$service_user"

        if ((!dry_run)); then
            log "removed user $service_user"
        fi
    else
        log "user $service_user does not exist."
    fi
else
    log "kept the service account $service_user; pass --remove-user to delete it."
fi

if ((dry_run)); then
    log "dry run; nothing was changed."
else
    log "uninstalled."
fi
