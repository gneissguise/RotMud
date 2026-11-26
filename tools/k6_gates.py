#!/usr/bin/env python3
"""The three checks tools/k6.sh makes about a run rather than about its numbers.

    tools/k6_gates.py thresholds <scenario>   # reads `k6 inspect` output on stdin
    tools/k6_gates.py world <healthz-json>    # prints the area and character counts
    tools/k6_gates.py load <summary-json>     # prints sessions and command rate
    tools/k6_gates.py stress <summary> <rate> # was the step's rate actually launched?

Each subcommand prints what it found and exits nonzero when the run is not the run the scenario was
written for. The floors live in tests/k6/lib/metrics.js, so a ceiling is changed in one place.
"""
import json
import os
import re
import sys

METRICS = os.path.join(
    os.path.dirname(os.path.dirname(os.path.abspath(__file__))),
    'tests',
    'k6',
    'lib',
    'metrics.js',
)


def read_floor(name, fallback):
    try:
        with open(METRICS, encoding='utf-8') as handle:
            match = re.search(rf'{name}: (\d+)', handle.read())
    except OSError:
        return fallback

    return int(match.group(1)) if match else fallback


def thresholds(scenario):
    """Assert that a scenario declares the ceilings it is judged by.

    A scenario nobody gated reports numbers nothing fails on. The smoke run is the one exemption
    from the latency ceilings, because a cold start can be slow without being wrong, so it has to
    declare its checks and error rates and nothing more.
    """
    options = json.load(sys.stdin)
    declared = options.get('thresholds') or {}
    expressions = ' '.join(term for terms in declared.values() for term in terms)

    problems = []

    if 'checks' not in declared:
        problems.append('no checks threshold')
    if 'connection_errors' not in declared:
        problems.append('no connection_errors threshold')
    if scenario != 'smoke' and 'command_errors' not in declared:
        problems.append('no command_errors threshold')
    if scenario != 'smoke' and 'p(95)' not in expressions:
        problems.append('no p(95) ceiling')
    if scenario != 'smoke' and 'p(99)' not in expressions:
        problems.append('no p(99) ceiling')

    if problems:
        print(f'{scenario}: ' + ', '.join(problems), file=sys.stderr)
        return 1

    print(f'{scenario}: {len(declared)} thresholds declared')
    return 0


def world(snapshot):
    """Assert that the server booted the shipped world before a scenario measures it.

    Prints the two counts so a run says what it measured. The floors are a playable world rather
    than exact numbers, because a corpus edit that adds an area should not fail a load run.
    """
    payload = json.loads(snapshot)
    areas = int(payload.get('areas', 0))
    characters = int(payload.get('characters', 0))
    min_areas = read_floor('minAreas', 55)
    min_characters = read_floor('minCharacters', 1000)

    print(f'world {areas} areas, {characters} live characters')

    if areas < min_areas:
        print(
            f'the server booted {areas} areas, under the {min_areas} the scenarios are written for',
            file=sys.stderr,
        )
        return 1

    if characters < min_characters:
        print(
            f'the server instanced {characters} characters, under the {min_characters} a playable world has',
            file=sys.stderr,
        )
        return 1

    return 0


def load(summary):
    """Assert that the load plateau was the shape the scenario asks for.

    Two hundred sessions have to have run, and the plateau has to have still produced commands at a
    rate a queue would not: a knee shows up as latency inside its ceiling while throughput sags,
    which no latency threshold can see.
    """
    with open(summary, encoding='utf-8') as handle:
        metrics = json.load(handle).get('metrics', {})

    def value(name, stat):
        return metrics.get(name, {}).get('values', {}).get(stat, 0)

    sessions = int(value('iterations', 'count'))
    rate = float(value('commands_sent', 'rate'))
    floor_sessions = read_floor('loadSessions', 200)
    floor_rate = read_floor('loadCommandRate', 250)

    print(f'load served {sessions} sessions at {rate:.1f} commands/s')

    if sessions < floor_sessions:
        print(
            f'the load run completed {sessions} sessions, under the {floor_sessions} the plateau asks for',
            file=sys.stderr,
        )
        return 1

    if rate < floor_rate:
        print(
            f'the plateau produced {rate:.1f} commands/s, under the {floor_rate}/s floor: '
            'latency inside its ceiling at that throughput is a knee',
            file=sys.stderr,
        )
        return 1

    return 0


def stress(summary, rate):
    """Assert that a staircase step launched the rate it named.

    A constant-arrival-rate scenario cannot launch more sessions than its virtual users allow, so a
    step whose executor dropped a large share of its iterations did not measure the rate it printed
    on the label. That matters for the knee: a run that reports "320/s held" while launching 400
    sessions a second has measured the harness, not the server, and the ceiling it claims belongs to
    MUD_MAX_VUS. A tenth of the offered sessions is the line, because a step inside the pool's reach
    drops a few while it scales up and a step outside it drops most of what it was asked for.
    """
    with open(summary, encoding='utf-8') as handle:
        metrics = json.load(handle).get('metrics', {})

    def value(name, stat):
        return metrics.get(name, {}).get('values', {}).get(stat, 0)

    served = int(value('iterations', 'count'))
    dropped = int(value('dropped_iterations', 'count'))
    offered = served + dropped
    share = dropped / offered if offered else 0.0

    print(f'stress {rate}/s offered {offered} sessions and served {served}, dropping {dropped} ({share:.0%})')

    if share > 0.1:
        print(
            f'the executor dropped {share:.0%} of the sessions it was asked to launch, so this step '
            'measured the virtual-user pool rather than the rate: raise MUD_MAX_VUS, or read the '
            'knee as being at or below this rate',
            file=sys.stderr,
        )
        return 1

    return 0


def main(argv):
    if len(argv) < 3:
        print(__doc__, file=sys.stderr)
        return 2

    if argv[1] == 'stress':
        if len(argv) != 4:
            print(__doc__, file=sys.stderr)
            return 2

        return stress(argv[2], argv[3])

    command, argument = argv[1], argv[2]

    if command == 'thresholds':
        return thresholds(argument)

    if command == 'world':
        return world(argument)

    if command == 'load':
        return load(argument)

    print(f'unknown command {command}', file=sys.stderr)
    return 2


if __name__ == '__main__':
    sys.exit(main(sys.argv))
