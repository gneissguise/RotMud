#!/usr/bin/env python3
"""Compares BenchmarkDotNet JSON reports with a committed baseline.

Usage:
    bench_compare.py <baseline.json> <report.json> [...]
    bench_compare.py --save <baseline.json> <report.json> [...]

The baseline stores, for each benchmark, `mean_ns` and `allocated` from a BenchmarkDotNet short
job. A fresh run fails when a mean is more than the tolerance slower, when an allocation-budget
path starts allocating, when a baseline benchmark is missing from the run, or when the run holds a
benchmark the baseline has never seen: a hot path without a baseline is measured by nobody. The tolerance and job live in the
baseline file so a refresh is a deliberate, reviewable edit.
"""

from __future__ import annotations

import json
import sys
from datetime import date
from pathlib import Path

DEFAULT_TOLERANCE = {"mean": 0.30, "allocated": 0.20}


def main() -> int:
    args = sys.argv[1:]

    if not args:
        print(__doc__, file=sys.stderr)
        return 2

    save = args[0] == "--save"
    if save:
        args = args[1:]

    if len(args) < 2:
        print(__doc__, file=sys.stderr)
        return 2

    baseline_path = Path(args[0])
    reports = [read_report(Path(path)) for path in args[1:]]
    benchmarks = {benchmark["FullName"]: benchmark for report in reports for benchmark in report}

    if save:
        baseline = {
            "measured": date.today().isoformat(),
            "job": "short",
            "tolerance": DEFAULT_TOLERANCE,
            "benchmarks": {
                name: {
                    "mean_ns": benchmark["Statistics"]["Mean"],
                    "allocated": benchmark["Memory"]["BytesAllocatedPerOperation"],
                }
                for name, benchmark in sorted(benchmarks.items())
            },
        }
        baseline_path.parent.mkdir(parents=True, exist_ok=True)
        baseline_path.write_text(json.dumps(baseline, indent=2) + "\n")
        print(f"bench_compare: wrote {len(baseline['benchmarks'])} baselines to {baseline_path}")
        return 0

    baseline = json.loads(baseline_path.read_text())
    tolerance = baseline.get("tolerance", DEFAULT_TOLERANCE)
    failed = False

    print(
        f"{'benchmark':60} {'mean':>12} {'baseline':>12} {'alloc':>8} "
        f"{'base alloc':>10}"
    )

    for name, expected in baseline["benchmarks"].items():
        fresh = benchmarks.get(name)

        if fresh is None:
            print(f"{short(name):60} missing from the fresh run")
            failed = True
            continue

        mean = fresh["Statistics"]["Mean"]
        allocated = fresh["Memory"]["BytesAllocatedPerOperation"]
        mean_ceiling = expected["mean_ns"] * (1.0 + tolerance["mean"])
        alloc_ceiling = expected["allocated"] * (1.0 + tolerance["allocated"])
        slow = mean > mean_ceiling
        allocating = allocated > alloc_ceiling
        failed |= slow or allocating

        print(
            f"{short(name):60} {mean:10.1f}ns {expected['mean_ns']:10.1f}ns "
            f"{allocated:7d}B {expected['allocated']:9d}B"
            + ("  SLOWER" if slow else "")
            + ("  ALLOCATED" if allocating else "")
        )

    # The other direction: a benchmark the baseline has never seen. Adding a hot path without
    # recording it leaves a number that no run fails on, which is the same as not measuring it.
    unrecorded = sorted(name for name in benchmarks if name not in baseline["benchmarks"])

    for name in unrecorded:
        print(f"{short(name):60} has no baseline; record it with --save")

    if unrecorded:
        failed = True

    return 1 if failed else 0


def read_report(path: Path) -> list[dict]:
    data = json.loads(path.read_text())
    return data.get("Benchmarks", [])


def short(name: str) -> str:
    return name.removeprefix("RotMud.Benchmarks.")


if __name__ == "__main__":
    raise SystemExit(main())
