#!/usr/bin/env python3
"""Reads Stryker.NET JSON reports and fails when a project is below its mutation floor."""

from __future__ import annotations

import json
import sys
from pathlib import Path

DETECTED = {"Killed", "Timeout"}
UNDETECTED = {"Survived", "NoCoverage"}


def score_of(report: dict) -> tuple[float, int, int, int]:
    mutants = [
        mutant
        for file in report.get("files", {}).values()
        for mutant in file.get("mutants", [])
    ]
    killed = sum(1 for mutant in mutants if mutant.get("status") in DETECTED)
    survived = sum(1 for mutant in mutants if mutant.get("status") == "Survived")
    no_coverage = sum(1 for mutant in mutants if mutant.get("status") == "NoCoverage")
    total = killed + survived + no_coverage

    return (100.0 * killed / total if total else 0.0, killed, survived, no_coverage)


def main() -> int:
    args = sys.argv[1:]
    gate = True

    if args and args[0] == "--no-gate":
        gate = False
        args = args[1:]

    floors_path = Path(args[0]) if args else Path("tools/mutation-floors.json")
    runs = args[1:]

    if not runs:
        print(
            "usage: mutation_score.py <floors.json> <Project>=<report.json> [...]",
            file=sys.stderr,
        )
        return 2

    floors = json.loads(floors_path.read_text())["projects"]
    reports: dict[str, dict] = {}

    for run in runs:
        project, separator, path = run.partition("=")

        if not separator:
            print(f"mutation: expected <Project>=<report.json>, got {run}", file=sys.stderr)
            return 2

        reports[project] = json.loads(Path(path).read_text())

    failed = False
    print(f"{'project':18} {'score':>7} {'floor':>6} {'killed':>7} {'survived':>9} {'no cov':>7}")

    for project, floor in floors.items():
        report = reports.get(project)

        if report is None:
            print(f"{project:18} missing from this run")
            failed = True
            continue

        score, killed, survived, no_coverage = score_of(report)
        below = gate and score < floor

        print(
            f"{project:18} {score:6.2f}% {floor:5.0f}% {killed:7d} {survived:9d} {no_coverage:7d}"
            + ("  BELOW FLOOR" if below else "")
        )
        failed |= below

    return 1 if failed else 0


if __name__ == "__main__":
    raise SystemExit(main())
