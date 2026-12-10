#!/usr/bin/env bash
# Publishes the shipped area corpus out of the read-only rot14-src reference tree and into
# content/area, which is the directory the server reads at runtime. Run it once to populate
# content/, or rerun it to put the shipped files back after editing them.
#
#   tools/export-content.sh            copy the listed corpus, replacing files that differ
#   tools/export-content.sh --check    report drift against the shipped corpus, write nothing
#   tools/export-content.sh --help     this text
#
# --content DIR names the tree to write or check instead of this checkout's content/, so the same
# check covers an unpacked release or an installed prefix:
#
#   tools/export-content.sh --check --content /tmp/bundle/content
#
# The export owns exactly what area.lst names, plus music.txt from beside it. It never deletes:
# an area added by hand under content/area is reported as extra and left in place, so a rerun
# restores the shipped files without discarding the operator's own. rot14-src/ is only read.
#
# This is a manual tool. No gate runs it and the build never calls it: content/area is a
# committed artifact, and the export is how it was first produced and how it is restored.
set -euo pipefail

root=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd)
source_dir=$root/rot14-src/area
content_dir=$root/content
list_file=$source_dir/area.lst
music_file=$source_dir/music.txt

usage() {
    echo "usage: tools/export-content.sh [--check] [--content DIR]" >&2
}

mode='export'

while [[ $# -gt 0 ]]; do
    case $1 in
        --check) mode=check ;;
        --content)
            content_dir=${2:?--content needs a value}
            shift
            ;;
        --help | -h)
            usage
            exit 0
            ;;
        *)
            echo "export-content: unknown argument '$1'" >&2
            usage
            exit 2
            ;;
    esac

    shift
done

target_dir=$content_dir/area

require_file() {
    if [[ ! -f $1 ]]; then
        echo "export-content: $1 is missing." >&2
        exit 1
    fi
}

# The licence help is a duty of the running instance rather than a file the export produces, so a
# tree that cannot serve it is refused here instead of at boot.
require_file "$list_file"
require_file "$music_file"
require_file "$content_dir/licensing.are"
require_file "$content_dir/game-help.are"

# Read the list the same way AreaCorpusLoader does: blanks and '*' lines are skipped and '$' ends
# it. A name with a path separator is refused so the copy can never leave the corpus directory.
names=()

while IFS= read -r line || [[ -n $line ]]; do
    line=${line%$'\r'}
    line=${line#"${line%%[![:space:]]*}"}
    line=${line%"${line##*[![:space:]]}"}

    if [[ -z $line || ${line:0:1} == '*' ]]; then
        continue
    fi

    if [[ ${line:0:1} == '$' ]]; then
        break
    fi

    if [[ $line == */* ]]; then
        echo "export-content: '$line' in $list_file is not a bare file name." >&2
        exit 1
    fi

    names+=("$line")
done <"$list_file"

names+=("music.txt" "area.lst")

declare -A expected=()

for name in "${names[@]}"; do
    if [[ ! -f $source_dir/$name ]]; then
        echo "export-content: $list_file names '$name', but $source_dir/$name does not exist." >&2
        exit 1
    fi

    expected[$name]=1
done

copied=0
unchanged=0
drift=0

if [[ ! -d $target_dir ]]; then
    if [[ $mode == check ]]; then
        echo "export-content: $target_dir does not exist; run tools/export-content.sh." >&2
        exit 1
    fi

    mkdir -p "$target_dir"
fi

for name in "${names[@]}"; do
    source_file=$source_dir/$name
    target_file=$target_dir/$name

    if [[ -f $target_file ]] && cmp -s -- "$source_file" "$target_file"; then
        unchanged=$((unchanged + 1))
        continue
    fi

    if [[ $mode == check ]]; then
        if [[ -f $target_file ]]; then
            echo "differs  $name"
        else
            echo "missing  $name"
        fi

        drift=1
        continue
    fi

    cp -- "$source_file" "$target_file"
    copied=$((copied + 1))
done

extras=()

for path in "$target_dir"/*; do
    if [[ ! -f $path ]]; then
        continue
    fi

    name=${path##*/}

    if [[ -z ${expected[$name]:-} ]]; then
        extras+=("$name")
    fi
done

for name in "${extras[@]}"; do
    echo "extra    $name (not shipped; left in place)"
done

if [[ $mode == check ]]; then
    if ((drift != 0)); then
        echo "export-content: content/area does not match the shipped corpus." >&2
        exit 1
    fi

    echo "export-content: content/area matches $list_file (${unchanged} files, ${#extras[@]} extra)."
    exit 0
fi

echo "export-content: ${copied} copied, ${unchanged} unchanged, ${#extras[@]} extra in $target_dir."
