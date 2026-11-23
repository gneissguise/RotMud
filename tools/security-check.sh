#!/usr/bin/env bash
# The local security and hygiene gate. Four checks, each of which has failed somewhere before:
#
#   packages  a dependency with an advisory, direct or transitive
#   formatting  drift from the formatter the build already enforces
#   secrets   a credential committed to the tree, when gitleaks is installed
#   tests     a hung test, which the runner's blame-hang deadline turns into a failure
#
# Every check runs, and the summary names the one that failed, so a run reports all of them at once.
#
#   tools/security-check.sh                 every check
#   tools/security-check.sh --fast          skip the suite run
#   tools/security-check.sh --no-secrets    skip gitleaks, which scans the whole tree
#   tools/security-check.sh -- -p:X=Y       extra arguments for dotnet test, after --
#
# A missing advisory source fails the package check rather than passing it: a security check that
# could not answer is not a pass. gitleaks is optional because it is not vendored; the summary says
# when it was skipped.
set -euo pipefail

root=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd)
dotnet=${DOTNET:-dotnet}
solution=$root/RotMud.slnx
out=$root/artifacts/security
run_packages=1
run_format=1
run_secrets=1
run_tests=1
test_args=()

while [[ $# -gt 0 ]]; do
    case $1 in
        --fast | --no-tests)
            run_tests=0
            shift
            ;;
        --no-packages)
            run_packages=0
            shift
            ;;
        --no-format)
            run_format=0
            shift
            ;;
        --no-secrets)
            run_secrets=0
            shift
            ;;
        -h | --help)
            sed -n '2,20p' "$0" | sed 's/^# \{0,1\}//'
            exit 0
            ;;
        --)
            shift
            test_args=("$@")
            break
            ;;
        *)
            echo "usage: tools/security-check.sh [--fast] [--no-packages] [--no-format] [--no-secrets] [-- <dotnet test args>]" >&2
            exit 2
            ;;
    esac
done

mkdir -p "$out"

summary=()
failures=0

pass() {
    summary+=("$(printf '%-20s ok' "$1")")
}

skip() {
    summary+=("$(printf '%-20s skipped: %s' "$1" "$2")")
}

fail() {
    summary+=("$(printf '%-20s failed: %s' "$1" "$2")")
    failures=$((failures + 1))
}

# One advisory is enough to fail, and an audit that never ran is not a clean audit. The exit codes
# are 0 for clean, 1 for findings, and 2 for an audit that could not answer.
check_packages() {
    if ! "$dotnet" restore "$solution" --nologo >"$out/restore.log" 2>&1; then
        # A production project treats warnings as errors, so NuGet's audit turns an advisory into a
        # restore error there. Name that case rather than reporting a bare restore failure.
        if grep -qE "NU190[1-4]" "$out/restore.log"; then
            fail "vulnerable packages" "restore reported an advisory, see $out/restore.log"
            grep -E "NU190[1-4]" "$out/restore.log" | head -5 >&2 || true
            return
        fi

        fail "vulnerable packages" "restore failed, see $out/restore.log"
        return
    fi

    local status=0

    "$dotnet" list "$solution" package --vulnerable --include-transitive --format json \
        >"$out/vulnerable-packages.json" 2>"$out/vulnerable-packages.err" || status=$?

    if [[ $status -ne 0 ]]; then
        fail "vulnerable packages" "the audit did not run (exit $status), see $out/vulnerable-packages.err"
        return
    fi

    if grep -q "NU1900" "$out/vulnerable-packages.err"; then
        fail "vulnerable packages" "the advisory source could not be read, see $out/vulnerable-packages.err"
        return
    fi

    local audit=0

    python3 - "$out/vulnerable-packages.json" <<'PY' >"$out/vulnerable-packages.txt" || audit=$?
import json
import sys

try:
    data = json.load(open(sys.argv[1]))
except (OSError, ValueError):
    print("the audit output is not readable JSON")
    sys.exit(2)

sources = data.get("sources") or []

if not sources:
    print("the audit had no advisory source, so nothing was checked")
    sys.exit(2)

found = []

for project in data.get("projects", []):
    name = project.get("path", "").rsplit("/", 1)[-1]

    for framework in project.get("frameworks", []):
        for group in ("topLevelPackages", "transitivePackages"):
            for package in framework.get(group, []):
                for advisory in package.get("vulnerabilities", []):
                    found.append(
                        f"{name}: {package.get('id')} {package.get('resolvedVersion')} "
                        f"{advisory.get('severity')} {advisory.get('advisoryurl')}"
                    )

for line in found:
    print(line)

sys.exit(1 if found else 0)
PY

    case $audit in
        0)
            pass "vulnerable packages"
            ;;
        1)
            fail "vulnerable packages" "$(wc -l <"$out/vulnerable-packages.txt" | tr -d ' ') advisories, see $out/vulnerable-packages.txt"
            ;;
        *)
            fail "vulnerable packages" "$(head -1 "$out/vulnerable-packages.txt")"
            ;;
    esac
}

check_format() {
    local status=0

    "$dotnet" format "$solution" --verify-no-changes --no-restore >"$out/format.log" 2>&1 || status=$?

    if [[ $status -eq 0 ]]; then
        pass "formatting"
        return
    fi

    fail "formatting" "$(grep -cE 'error [A-Z]+:' "$out/format.log" | tr -d ' ') findings, see $out/format.log"
    grep -E 'error [A-Z]+:' "$out/format.log" | head -10 >&2 || true
}

check_secrets() {
    if ! command -v gitleaks >/dev/null 2>&1; then
        skip "secrets" "gitleaks is not installed"
        return
    fi

    local status=0

    gitleaks detect --no-banner --redact --exit-code 1 --source "$root" >"$out/gitleaks.log" 2>&1 || status=$?

    if [[ $status -eq 0 ]]; then
        pass "secrets"
        return
    fi

    fail "secrets" "gitleaks reported findings, see $out/gitleaks.log"
}

check_tests() {
    local status=0

    "$dotnet" test "$solution" --nologo "${test_args[@]}" >"$out/tests.log" 2>&1 || status=$?

    if [[ $status -eq 0 ]]; then
        pass "tests"
        return
    fi

    # The blame-hang collector writes this line when the deadline fires; matching it rather than the
    # word "hang" keeps a filtered run that merely names a test from being called a hang.
    if grep -q "Collecting hang dumps" "$out/tests.log"; then
        fail "tests" "a test hung and the deadline ended it, see $out/tests.log"
        return
    fi

    fail "tests" "exit $status, see $out/tests.log"
}

echo "security-check: $solution"

if [[ $run_packages -eq 1 ]]; then check_packages; fi
if [[ $run_format -eq 1 ]]; then check_format; fi
if [[ $run_secrets -eq 1 ]]; then check_secrets; fi
if [[ $run_tests -eq 1 ]]; then check_tests; fi

echo

for line in "${summary[@]}"; do
    echo "security-check: $line"
done

if [[ $failures -gt 0 ]]; then
    echo "security-check: $failures check(s) failed; reports are in $out" >&2
    exit 1
fi

echo "security-check: passed"
