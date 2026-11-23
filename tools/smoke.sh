#!/usr/bin/env bash
# The smoke gate: one session against the real endpoint, booted on an ephemeral port with a
# temporary database, and nothing kept afterwards. It is the check to run after a build, before a
# deploy, or when something feels wrong, because it either passes in seconds or names the check
# that failed.
#
#   tools/smoke.sh            one pass through the smoke scenario
#   tools/smoke.sh --check    only verify k6 is installed and every script inspects
#
# Everything else is passed to tools/k6.sh, which owns the server boot, the health wait, the SIGTERM
# and the teardown. This script exists so the smoke has one stable entry point: the release variant,
# which applies the shipped migrations to a database copy first, arrives with 12.43.
set -euo pipefail

root=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd)

exec "$root/tools/k6.sh" --ephemeral smoke "$@"
