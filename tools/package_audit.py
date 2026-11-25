#!/usr/bin/env python3
"""The vulnerable-package gate: reads the JSON `dotnet list package --vulnerable` writes.

    tools/package_audit.py <audit.json>

Prints one line per advisory and exits:

    0   no advisory, with an advisory source that answered
    1   at least one advisory, direct or transitive
    2   the audit could not answer: no advisory source, or output that is not JSON

Two is a failure and not a pass, because a security check that could not answer has checked
nothing. tools/security-check.sh calls this after the dotnet audit; the check itself is a test in
RotMud.Tests.Security, so the parsing has a case rather than a paragraph of shell.
"""
import json
import sys


def advisories(data):
    """Every advisory in an audit document, as one readable line each."""
    found = []

    for project in data.get('projects', []):
        name = project.get('path', '').rsplit('/', 1)[-1]

        for framework in project.get('frameworks', []):
            for group in ('topLevelPackages', 'transitivePackages'):
                for package in framework.get(group, []):
                    for advisory in package.get('vulnerabilities', []):
                        found.append(
                            f"{name}: {package.get('id')} {package.get('resolvedVersion')} "
                            f"{advisory.get('severity')} {advisory.get('advisoryurl')}"
                        )

    return found


def main(argv):
    if len(argv) != 2:
        print(__doc__, file=sys.stderr)
        return 2

    try:
        with open(argv[1], encoding='utf-8') as handle:
            data = json.load(handle)
    except (OSError, ValueError):
        print('the audit output is not readable JSON')
        return 2

    if not data.get('sources'):
        print('the audit had no advisory source, so nothing was checked')
        return 2

    found = advisories(data)

    for line in found:
        print(line)

    return 1 if found else 0


if __name__ == '__main__':
    sys.exit(main(sys.argv))
