#!/usr/bin/env bash
# Builds the release tarball for one runtime identifier.
#
#   tools/release/package.sh                 build artifacts/release/rotmud-<version>-linux-x64.tar.gz
#   tools/release/package.sh --rid linux-arm64
#   tools/release/package.sh --out DIR       write the archive somewhere else
#   tools/release/package.sh --help
#
# The archive holds everything a server needs: the native executable, the SQLite library, the
# settings file, the whole content/ tree, the licence texts, and the install and update scripts.
# Debug symbols, the Development settings, and the unused static web assets manifest are removed.
# content/data and content/logs are never in the archive: the install creates them.
set -euo pipefail

root=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/../.." && pwd)
rid=${RID:-linux-x64}
out=$root/artifacts/release

usage() {
    cat >&2 <<'EOF'
usage: tools/release/package.sh [--rid RID] [--out DIR]

Builds a self-contained Native AOT publish and packs it with content/, the licence texts, and the
install/update scripts. Default RID is linux-x64; default output is artifacts/release.
EOF
}

while (($#)); do
    case $1 in
        --rid)
            rid=${2:?--rid needs a value}
            shift 2
            ;;
        --out)
            out=${2:?--out needs a value}
            shift 2
            ;;
        --help | -h)
            usage
            exit 0
            ;;
        *)
            echo "package: unknown argument '$1'" >&2
            usage
            exit 2
            ;;
    esac
done

command -v dotnet >/dev/null 2>&1 || {
    echo "package: dotnet is not on PATH." >&2
    exit 1
}

version=$(dotnet msbuild "$root/src/RotMud.Server/RotMud.Server.csproj" -getProperty:Version -nologo | tail -1)

[[ -n $version ]] || {
    echo "package: could not read the project version." >&2
    exit 1
}

name=rotmud-$version-$rid
publish=$out/.publish-$rid
payload=$out/$name
archive=$out/$name.tar.gz

echo "package: publishing $name"
rm -rf "$publish" "$payload"
mkdir -p "$out"

dotnet publish "$root/src/RotMud.Server/RotMud.Server.csproj" \
    -c Release \
    -r "$rid" \
    --self-contained true \
    -o "$publish" \
    --nologo

mkdir -p "$payload"
cp -a "$publish"/. "$payload"/
rm -rf "$publish"

# Not part of a release: debug information, Development settings, and a build-time manifest the
# runtime never reads.
rm -f "$payload/RotMud.Server.dbg" \
    "$payload"/*.pdb \
    "$payload/appsettings.Development.json" \
    "$payload/RotMud.Server.staticwebassets.endpoints.json"

cp "$root/LICENSE" "$root/THIRD-PARTY-NOTICES.md" "$payload/"
install -m 0755 \
    "$root/tools/release/install.sh" \
    "$root/tools/release/update.sh" \
    "$root/tools/release/uninstall.sh" \
    "$payload/"

tar -C "$out" \
    --sort=name \
    --owner=0 \
    --group=0 \
    --numeric-owner \
    -czf "$archive" \
    "$name"

sha256sum "$archive" >"$archive.sha256"

required=(
    RotMud.Server
    libe_sqlite3.so
    appsettings.json
    content/area/area.lst
    content/migrations/0001_initial_schema/up.sql
    content/wwwroot/index.html
    install.sh
    update.sh
    uninstall.sh
)

listing=$(tar -tzf "$archive")

for file in "${required[@]}"; do
    if ! grep -qxF "$name/$file" <<<"$listing"; then
        echo "package: the archive is missing $file." >&2
        exit 1
    fi
done

for forbidden in content/data content/logs RotMud.Server.dbg appsettings.Development.json; do
    if grep -qF "$name/$forbidden" <<<"$listing"; then
        echo "package: the archive must not contain $forbidden." >&2
        exit 1
    fi
done

echo "package: $archive ($(du -h "$archive" | cut -f1))"
echo "package: $(cat "$archive.sha256")"
