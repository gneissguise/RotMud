#!/usr/bin/env bash
# Fails when a published binary needs a newer glibc than the release promises.
#
#   tools/release/check-glibc-floor.sh --max 2.36 artifacts/release/rotmud-0.1.0-linux-x64/RotMud.Server [...]
#
# A Native AOT executable records every glibc symbol version it uses, so the highest one is the
# oldest libc that can load it. Comparing that number with the base image the release was built in
# is what keeps a rolling-host build from being shipped as a Debian 12 release.
set -euo pipefail

max=

usage() {
    cat >&2 <<'EOF'
usage: tools/release/check-glibc-floor.sh [--max VERSION] FILE [FILE...]

Prints the highest GLIBC_x.y each file requires. With --max, exits non-zero when a file needs more
than that. Without it, only reports.
EOF
}

while (($#)); do
    case $1 in
        --max)
            max=${2:?--max needs a value}
            shift 2
            ;;
        --help | -h)
            usage
            exit 0
            ;;
        -*)
            echo "check-glibc-floor: unknown argument '$1'" >&2
            usage
            exit 2
            ;;
        *)
            break
            ;;
    esac
done

(($#)) || {
    usage
    exit 2
}

# Prints every GLIBC_x.y a file references, one per line, highest last.
versions_of() {
    local file=$1

    if command -v readelf >/dev/null 2>&1; then
        readelf --version-info "$file" 2>/dev/null | grep -oE 'GLIBC_[0-9]+\.[0-9]+' || true
    else
        strings -a "$file" | grep -oE 'GLIBC_[0-9]+\.[0-9]+' || true
    fi
}

status=0

for file in "$@"; do
    [[ -f $file ]] || {
        echo "check-glibc-floor: $file does not exist." >&2
        exit 1
    }

    highest=$(versions_of "$file" | sort -Vu | tail -1)

    if [[ -z $highest ]]; then
        echo "check-glibc-floor: $file requires no glibc symbol version (static or not an ELF?)."
        continue
    fi

    required=${highest#GLIBC_}

    if [[ -z $max ]]; then
        echo "check-glibc-floor: $(basename "$file") needs $highest."
        continue
    fi

    if [[ $(printf '%s\n%s\n' "$required" "$max" | sort -V | tail -1) == "$required" && $required != "$max" ]]; then
        echo "check-glibc-floor: $(basename "$file") needs $highest, above the $max floor." >&2
        status=1
    else
        echo "check-glibc-floor: $(basename "$file") needs $highest, within the $max floor."
    fi
done

exit "$status"
