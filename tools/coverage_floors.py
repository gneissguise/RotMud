#!/usr/bin/env python3
"""Fails when a production assembly's merged coverage is below its documented floor."""

from __future__ import annotations

import json
import sys
import xml.etree.ElementTree as ElementTree
from pathlib import Path


def main() -> int:
    if len(sys.argv) != 3:
        print("usage: coverage_floors.py <Cobertura.xml> <floors.json>", file=sys.stderr)
        return 2

    report_path = Path(sys.argv[1])
    floors_path = Path(sys.argv[2])
    floors = json.loads(floors_path.read_text())["assemblies"]
    packages = {
        package.get("name"): package
        for package in ElementTree.parse(report_path).getroot().findall(".//package")
    }

    failed = False
    print(f"{'assembly':18} {'line':>7} {'floor':>6} {'branch':>7} {'floor':>6}")

    for assembly, floor in floors.items():
        package = packages.get(assembly)

        if package is None:
            print(f"{assembly:18} missing from the merged report")
            failed = True
            continue

        line = float(package.get("line-rate", "0")) * 100
        branch = float(package.get("branch-rate", "0")) * 100
        below = line < floor["line"] or branch < floor["branch"]

        print(
            f"{assembly:18} {line:6.2f}% {floor['line']:5.0f}% "
            f"{branch:6.2f}% {floor['branch']:5.0f}%"
            + ("  BELOW FLOOR" if below else "")
        )
        failed |= below

    return 1 if failed else 0


if __name__ == "__main__":
    raise SystemExit(main())
