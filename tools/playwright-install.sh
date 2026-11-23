#!/usr/bin/env bash
# Installs the Chromium build the Playwright browser suite drives. The NuGet package ships the
# driver only, so a fresh checkout has the tests but no browser, and BrowserFact skips them until
# this script has run.
#
#   tools/playwright-install.sh              install chromium and its headless shell
#   tools/playwright-install.sh --with-deps  also install the system libraries (needs root)
#   tools/playwright-install.sh --check      report whether a browser is already installed
#
# The driver is run through its own Node binary when the output folder has one, so pwsh is not
# required.
set -euo pipefail

root=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd)
project=$root/tests/RotMud.Tests.E2E/RotMud.Tests.E2E.csproj
dotnet=${DOTNET:-dotnet}
with_deps=()

case ${1:-} in
    --with-deps) with_deps=(--with-deps) ;;
    --check) ;;
    '') ;;
    *)
        echo "usage: tools/playwright-install.sh [--with-deps|--check]" >&2
        exit 2
        ;;
esac

cache=${PLAYWRIGHT_BROWSERS_PATH:-${XDG_CACHE_HOME:-$HOME/.cache}/ms-playwright}

installed() {
    compgen -G "$cache/chromium*" >/dev/null 2>&1
}

if [[ ${1:-} == --check ]]; then
    if installed; then
        echo "playwright: chromium is installed under $cache"
        exit 0
    fi

    echo "playwright: no chromium under $cache; run tools/playwright-install.sh" >&2
    exit 1
fi

"$dotnet" build "$project" --nologo >/dev/null

out=$root/tests/RotMud.Tests.E2E/bin/Debug/net10.0
driver=$out/.playwright/package/cli.js

if [[ ! -f $driver ]]; then
    echo "playwright: the driver is missing from $out; build the E2E project first" >&2
    exit 1
fi

node=""

for candidate in "$out"/.playwright/node/*/node; do
    if [[ -x $candidate ]]; then
        node=$candidate
        break
    fi
done

if [[ -z $node ]]; then
    node=$(command -v node || true)
fi

if [[ -z $node ]]; then
    echo "playwright: no node binary beside the driver and none on PATH" >&2
    exit 1
fi

echo "playwright: installing chromium with $node"

"$node" "$driver" install "${with_deps[@]}" chromium

echo "playwright: installed under $cache"
