#!/usr/bin/env bash
# Backs up and restores the SQLite database through the server's own backup verbs.
#
#   tools/rotmud-db.sh backup                     write content/data/rotmud-YYYYMMDD.db, then prune
#   tools/rotmud-db.sh backup --out /tmp/now.db   write a specific file
#   tools/rotmud-db.sh list                       what backups exist
#   tools/rotmud-db.sh prune --keep 7             delete all but the newest seven
#   tools/rotmud-db.sh restore --from FILE        replace the database with a backup
#
# The verbs are the same code the nightly worker runs, reached through the executable, so no sqlite3
# binary is needed on the host and the copy is taken with the online backup API even while the world
# runs. Nothing here writes the database except restore, and restore refuses while the server holds it.
#
# The script ships in the release beside install.sh and update.sh, and the install puts a copy in the
# prefix, so it runs from three places without an argument: tools/ in a checkout, the root of an
# unpacked tarball, and /opt/rotmud after an install. The tree it belongs to is the one holding
# content/, which is how the database path and the binary are found. ROTMUD_BIN names the executable
# and ROTMUD_DB_PATH the database when the layout is something else.
set -euo pipefail

script_dir=$(cd -- "$(dirname -- "$(readlink -f -- "${BASH_SOURCE[0]}")")" && pwd)
root=$script_dir

for candidate in "$script_dir" "$script_dir/.."; do
    candidate=$(cd -- "$candidate" && pwd)

    if [[ -f $candidate/RotMud.Server || -d $candidate/content/data ]]; then
        root=$candidate
        break
    fi
done

db=${ROTMUD_DB_PATH:-$root/content/data/rotmud.db}
binary=${ROTMUD_BIN:-}
unit=rotmud
use_systemd=1
verb=
out=
from=
force=0
keep=
days=
retain=

usage() {
    cat >&2 <<'EOF'
usage: rotmud-db.sh backup [--out FILE] [--keep N | --days N | --retain count|age|both]
       rotmud-db.sh list
       rotmud-db.sh prune [--keep N | --days N | --retain count|age|both]
       rotmud-db.sh restore --from FILE [--no-systemd]

  --db PATH       database to back up (default content/data/rotmud.db)
  --binary PATH   server executable to run the verb (default: installed, published, or built copy)
  --out FILE      destination for backup; the default name is rotmud-YYYYMMDD.db beside the database
  --from FILE     backup to restore; required
  --keep N        keep the newest N backups
  --days N        keep backups newer than N days
  --retain MODE   count, age, or both
  --no-systemd    do not stop or start rotmud.service around a restore
  --force         restore even though the WAL files say the database is open
EOF
}

die() {
    echo "rotmud-db: $*" >&2
    exit 1
}

# A build of this tree first, then an installed server, then dotnet. A release tarball under
# artifacts/release is deliberately not in the list: it can predate the verbs, and an executable that
# does not know --backups would start a second server instead of listing files. Pass --binary for one.
find_binary() {
    if [[ -n $binary ]]; then
        [[ -x $binary ]] || die "$binary is not executable."
        echo "$binary"
        return
    fi

    # A release or an installed tree has the executable beside this script.
    if [[ -x $root/RotMud.Server ]]; then
        echo "$root/RotMud.Server"
        return
    fi

    local built
    for built in \
        "$root/src/RotMud.Server/bin/Release/net11.0/RotMud.Server" \
        "$root/src/RotMud.Server/bin/Debug/net11.0/RotMud.Server"; do
        if [[ -x $built ]]; then
            echo "$built"
            return
        fi
    done

    if [[ -x /opt/rotmud/RotMud.Server ]]; then
        echo /opt/rotmud/RotMud.Server
        return
    fi

    echo "dotnet"
}

# An executable that does not know the verb boots a server and waits, which is the worst possible
# answer to "list my backups". Probe with the read-only verb and refuse a binary that does not finish.
assert_verbs() {
    local executable=$1

    [[ $executable == dotnet ]] && return

    timeout 10 "$executable" --backups >/dev/null 2>&1

    case $? in
        0) return ;;
        124)
            die "$executable does not understand the backup verbs; upgrade it or pass --binary."
            ;;
        *)
            die "$executable failed a --backups probe; run it by hand to see why."
            ;;
    esac
}

while (($#)); do
    case $1 in
        backup | restore | list | prune)
            verb=$1
            shift
            ;;
        --db)
            db=${2:?--db needs a value}
            shift 2
            ;;
        --binary)
            binary=${2:?--binary needs a value}
            shift 2
            ;;
        --out)
            out=${2:?--out needs a value}
            shift 2
            ;;
        --from)
            from=${2:?--from needs a value}
            shift 2
            ;;
        --keep)
            keep=${2:?--keep needs a value}
            shift 2
            ;;
        --days)
            days=${2:?--days needs a value}
            shift 2
            ;;
        --retain)
            retain=${2:?--retain needs a value}
            shift 2
            ;;
        --no-systemd)
            use_systemd=0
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
            echo "rotmud-db: unknown argument '$1'" >&2
            usage
            exit 2
            ;;
    esac
done

[[ -n $verb ]] || {
    usage
    exit 2
}

[[ $verb == restore && -z $from ]] && die "restore needs --from FILE."
[[ -n $out && $verb != backup ]] && die "--out belongs to backup."
[[ $force -eq 1 && $verb != restore ]] && die "--force belongs to restore."
[[ -n $from && $verb != restore ]] && die "--from belongs to restore."

if [[ $db != /* ]]; then
    db=$root/$db
fi

run() {
    local binary_kind
    binary_kind=$(find_binary)

    assert_verbs "$binary_kind"

    if [[ $binary_kind == dotnet ]]; then
        command -v dotnet >/dev/null 2>&1 || die "no server binary found and dotnet is not on PATH."
        RotMud__DatabasePath="$db" dotnet run --project "$root/src/RotMud.Server/RotMud.Server.csproj" -- "$@"
        return
    fi

    RotMud__DatabasePath="$db" "$binary_kind" "$@"
}

retention_args=()

build_retention() {
    if [[ -n $keep ]]; then
        retention_args+=(--keep "$keep")
    fi

    if [[ -n $days ]]; then
        retention_args+=(--days "$days")
    fi

    if [[ -n $retain ]]; then
        retention_args+=(--retain "$retain")
    fi
}

case $verb in
    backup)
        build_retention
        args=(--backup)

        if [[ -n $out ]]; then
            args+=(--out "$out")
        fi

        run "${args[@]}" "${retention_args[@]}"
        ;;
    list)
        run --backups
        ;;
    prune)
        build_retention
        run --prune-backups "${retention_args[@]}"
        ;;
    restore)
        [[ -f $from ]] || die "$from does not exist."
        from=$(cd -- "$(dirname -- "$from")" && pwd)/$(basename -- "$from")

        stopped=0

        if ((use_systemd)) && [[ $(id -u) -eq 0 ]] && command -v systemctl >/dev/null 2>&1; then
            if systemctl cat "$unit" >/dev/null 2>&1 && systemctl is-active --quiet "$unit"; then
                echo "rotmud-db: stopping $unit for the restore"
                systemctl stop "$unit"
                stopped=1
            fi
        fi

        status=0
        restore_args=(--restore "$from")

        if ((force)); then
            restore_args+=(--force)
        fi

        run "${restore_args[@]}" || status=$?

        if ((stopped)); then
            echo "rotmud-db: starting $unit"
            systemctl start "$unit" || true
        fi

        exit "$status"
        ;;
esac
