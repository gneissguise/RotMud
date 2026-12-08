#!/usr/bin/env bash
# Builds the release tarball for one runtime identifier.
#
#   tools/release/package.sh                 build artifacts/release/rotmud-<version>-linux-x64.tar.gz
#   tools/release/package.sh --base trixie   build against Debian 13 instead of Debian 12
#   tools/release/package.sh --native        build on this host (the glibc floor becomes its own)
#   tools/release/package.sh --out DIR       write the archive somewhere else
#   tools/release/package.sh --help
#
# The archive holds everything a server needs: the native executable, the SQLite library, the
# settings file, the whole content/ tree, the licence texts, and the install, update, uninstall, and
# database scripts. Debug symbols, the Development settings, and the unused static web assets
# manifest are removed. content/data and content/logs are never in the archive: the install creates
# them.
#
# By default the publish runs inside the Debian image in build.Dockerfile, so the executable links a
# fixed, older glibc instead of whichever one this host happens to have. The floor is asserted after
# publish. --native is the escape hatch for a machine without docker; the archive it writes is only
# safe for hosts at or above this host's glibc.
set -euo pipefail

root=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/../.." && pwd)
rid=${RID:-linux-x64}
out=${OUT:-$root/artifacts/release}
mode=container
base=bookworm
base_image=
native_floor=
docker=${DOCKER:-docker}

# The pinned images keep a release reproducible. A digest lives here until someone deliberately
# raises the floor with --base, which is a change with a changelog line of its own.
bookworm_image=debian@sha256:e67eeead736ff7bbe258ef088bff683635c561b1fcfefad0806c1df4ab49ce0e
trixie_image=debian@sha256:8aa5a7bf5a1955bddbe7d74fcdd0b91ab30e74362a8b73af672b0481b35b44a0

usage() {
    cat >&2 <<'EOF'
usage: tools/release/package.sh [--rid RID] [--out DIR] [--base NAME] [--native] [--rebuild-image]

Builds a self-contained Native AOT publish and packs it with content/, the licence texts, and the
install/update/uninstall scripts.

  --rid RID          runtime identifier (default linux-x64)
  --out DIR          output directory (default artifacts/release)
  --base NAME        container base: bookworm (default, glibc 2.36) or trixie (glibc 2.41)
  --native           build on this host instead of in the container
  --rebuild-image    rebuild the build image even when it is already present
  --inner            internal: the call the container makes, never used by hand
EOF
}

rebuild_image=0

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
        --base)
            base=${2:?--base needs a value}
            shift 2
            ;;
        --native)
            mode=native
            shift
            ;;
        --inner)
            mode=native
            shift
            ;;
        --rebuild-image)
            rebuild_image=1
            shift
            ;;
        --max-glibc)
            native_floor=${2:?--max-glibc needs a value}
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

mkdir -p "$out"
out=$(cd -- "$out" && pwd)

# The floor is the base image's glibc when the build runs in the container. A native build links this
# host's glibc instead, so its floor is whatever the binary ends up asking for: the check reports it
# rather than refusing the build, and --max-glibc turns that report into an assertion.
floor=

if [[ $mode == container ]]; then
    case $base in
        bookworm)
            base_image=$bookworm_image
            floor=2.36
            icu=libicu72
            ;;
        trixie)
            base_image=$trixie_image
            floor=2.41
            icu=libicu76
            ;;
        *)
            base_image=$base
            floor=${native_floor:?--base $base needs --max-glibc so the floor can be asserted}
            # libicu-dev resolves to whichever version the distribution carries.
            icu=libicu-dev
            ;;
    esac
else
    floor=$native_floor
fi

# The container path: one image, one mount of the tree, one mount of the output. The inner call is
# this same script with --inner, so there is a single implementation of the packaging steps.
if [[ $mode == container ]]; then
    command -v "$docker" >/dev/null 2>&1 || {
        echo "package: $docker is not on PATH. Install Docker to build a release, or pass --native." >&2
        exit 1
    }

    # The tag carries a hash of the Dockerfile, so an edit to the toolchain or to a pinned digest
    # rebuilds the image instead of reusing a stale one.
    image=rotmud/build:$base-$(sha256sum "$root/tools/release/build.Dockerfile" | cut -c1-12)

    if ((rebuild_image)) || ! "$docker" image inspect "$image" >/dev/null 2>&1; then
        echo "package: building $image from $base_image"
        "$docker" build \
            -t "$image" \
            --build-arg "BASE_IMAGE=$base_image" \
            --build-arg "ICU_PACKAGE=$icu" \
            -f "$root/tools/release/build.Dockerfile" \
            "$root/tools/release" >/dev/null
    fi

    echo "package: publishing $rid inside $image (glibc floor $floor)"
    "$docker" run --rm \
        --user "$(id -u):$(id -g)" \
        -e HOME=/tmp \
        -e NUGET_PACKAGES=/out/.nuget \
        -e ROTMUD_GLIBC_FLOOR="$floor" \
        -e ROTMUD_ARTIFACTS_PATH=/out/.artifacts \
        -v "$root:/src" \
        -v "$out:/out" \
        -w /src \
        "$image" \
        /src/tools/release/package.sh --inner --rid "$rid" --out /out

    exit 0
fi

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

publish_args=(
    "$root/src/RotMud.Server/RotMud.Server.csproj"
    -c Release
    -r "$rid"
    --self-contained true
    -o "$publish"
    --nologo
)

# bin and obj live in the tree. A native build leaves native objects there, and an incremental publish
# will happily reuse them, which silently keeps the host's glibc in a container build. The container
# run therefore redirects every intermediate into its own directory.
if [[ -n ${ROTMUD_ARTIFACTS_PATH:-} ]]; then
    publish_args+=(--artifacts-path "$ROTMUD_ARTIFACTS_PATH")
fi

dotnet publish "${publish_args[@]}"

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
    "$root/tools/rotmud-db.sh" \
    "$payload/"

# The floor is a property of the toolchain that produced the binary, so it is asserted here, before
# an archive that cannot run on the target is written.
if [[ -n ${ROTMUD_GLIBC_FLOOR:-} ]]; then
    "$root/tools/release/check-glibc-floor.sh" \
        --max "$ROTMUD_GLIBC_FLOOR" \
        "$payload/RotMud.Server" \
        "$payload/libe_sqlite3.so"
elif [[ -n $floor ]]; then
    "$root/tools/release/check-glibc-floor.sh" \
        --max "$floor" \
        "$payload/RotMud.Server" \
        "$payload/libe_sqlite3.so"
else
    "$root/tools/release/check-glibc-floor.sh" \
        "$payload/RotMud.Server" \
        "$payload/libe_sqlite3.so"

    cat >&2 <<'WARN'
package: this archive was built on this host, so it runs only on hosts at or above this host's glibc.
package: use the container build for a release that has to run on an older distribution.
WARN
fi

tar -C "$out" \
    --sort=name \
    --owner=0 \
    --group=0 \
    --numeric-owner \
    -czf "$archive" \
    "$name"

# The checksum records the file name alone, so `sha256sum -c` works wherever the archive is copied.
(
    cd "$out"
    sha256sum "$name.tar.gz" >"$name.tar.gz.sha256"
)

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
    rotmud-db.sh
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
