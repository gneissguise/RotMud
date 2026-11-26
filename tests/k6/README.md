# k6 scenarios

Grafana k6 scripts that drive the real WebSocket endpoint of a throwaway server.
`tools/k6.sh` owns the boot, the health wait, the memory sample, and the
teardown; these files own only the scenario. The rules and the reasoning are in
[testing](../../docs/development/testing.md#10-k6-performance-load-stress-and-smoke);
this page is the index.

| Scenario | File | Shape | Ceiling |
| --- | --- | --- | --- |
| `performance` | `performance.js` | Two sessions at a time for 30 s, one pass of every command | p95 400 ms, p99 600 ms per command |
| `load` | `load.js` | Ramped to 200 concurrent sessions, ten commands each | p95 500 ms, p99 900 ms, command and connection errors under 1 %, at least 200 sessions and 250 commands a second on the plateau |
| `stress` | `stress.js` | One arrival-rate step, walked by `tools/k6.sh stress` | Every ceiling above, per step; the highest rate that held is reported, and the repeat of it is the memory gate |
| `smoke` | `smoke.js` | One session, one pass, behind `tools/smoke.sh` | Every check passes, and the run finishes inside `MUD_SMOKE_BUDGET` (60 s) |

`lib/protocol.js` is the client: the binary `client.hello`, the text-frame
reader, the login exchange, the prompt matcher, the heartbeat reply, and the
close handshake. `lib/metrics.js` owns the trends, the error rates, the
world floors, the ceilings, and the summary, so a ceiling changes in one place
and every report reads the same.

Environment variables, all prefixed `MUD_`:

| Variable | Read by | Meaning |
| --- | --- | --- |
| `MUD_BASE_URL` | every scenario | The WebSocket URL `tools/k6.sh` passes in |
| `MUD_SCENARIO` | every scenario | The scenario name a summary is labelled with |
| `MUD_SUMMARY_PATH` | every scenario | Where `handleSummary` writes the raw JSON |
| `MUD_RATE` | `stress` | Sessions a second for this step |
| `MUD_DURATION` | `stress` | How long a step runs, 20 s by default |
| `MUD_STRESS_STEPS` | `tools/k6.sh` | The staircase, `2 5 10 20 40 80 160 320` by default |
| `MUD_MAX_VUS` | `stress` | Virtual-user ceiling for one step, 500 by default; a step that drops more than a tenth of its sessions through this ceiling is reported as the harness running out of room rather than as a rate that held |
| `MUD_RSS_GROWTH_MB` | `tools/k6.sh` | Settled-heap ceiling between two identical runs, 32 MiB by default |
| `MUD_SETTLE_SECONDS` | `tools/k6.sh` | Pause before the settled sample, 3 s by default |
| `MUD_SMOKE_BUDGET` | `tools/smoke.sh` | The smoke run's wall-clock budget, 60 s by default |

The floors and ceilings themselves are in `lib/metrics.js`
(`world.minAreas`, `world.minCharacters`, `world.loadSessions`,
`world.loadCommandRate`, `ceilings`), and `tools/k6_gates.py` reads them from
there rather than keeping a second copy.

```bash
tools/k6.sh --check          # k6 present, and every script declares its ceilings
tools/k6.sh performance      # one scenario against a throwaway server
tools/smoke.sh               # the smoke pass, keeping nothing
```

A run can also be pushed to a store and read back from a dashboard, which is what
`tools/k6-stack.sh` is for and what the numbers in these summaries look like over time:

```bash
tools/k6-stack.sh up                     # Prometheus and Grafana on 127.0.0.1, URLs printed
tools/k6-stack.sh run load               # start them if needed, then push this run
tools/k6-stack.sh down --purge           # stop, and delete the samples
```

`tools/k6.sh --prometheus <url>` is the flag underneath `run`, and `tools/k6.sh --web-dashboard` is
k6's own live UI for a run somebody wants to watch, which needs no container. Each pushed run is
tagged `suite` and `step`: `suite` is the scenario name, spelled that way because k6 reserves
`scenario` for its executor. Nothing here changes a summary, a gate, or an exit code, and the stack
does not have to be running for any scenario to pass.

A run leaves its summary and the server log under `artifacts/k6` unless
`--ephemeral` is given, which is what `tools/smoke.sh` uses.
