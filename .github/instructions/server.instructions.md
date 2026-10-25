---
description: "Use when editing RotMud.Server: Kestrel WebSocket transport, deterministic pulse loop, mailbox I/O, SQLite persistence, and Argon2id security."
name: "RotMud Server Rules"
applyTo: "src/RotMud.Server/**"
---

# RotMud Server Rules

Apply the full contract in `.github/copilot-instructions.md`. Key points:

- Single-threaded world authority. Only the pulse step mutates `MudWorld`.
- `PeriodicTimer` at 4 pulses per second (250 ms). `PULSE_VIOLENCE = 12`, `PULSE_MOBILE = 16`, `PULSE_MUSIC = 24`, `PULSE_TICK = 240`, `PULSE_AREA = 480` (from `merc.h`).
- Network readers and WebSocket handlers enqueue into `Channel<string>` and never mutate entities.
- Cross-thread work goes through `MudWorld.EnqueueAction(Action)`.
- Never block the pulse loop on disk I/O. Persistence runs asynchronously.
- SQLite uses WAL mode. Loading a character is `SELECT data FROM characters WHERE name_normalized = @name LIMIT 1`.
- Password hashing is Argon2id. Salt >= 16 bytes from `RandomNumberGenerator`; memory >= 64 MB, iterations >= 3, parallelism >= 2.
- Compare tokens and hashes with `CryptographicOperations.FixedTimeEquals`.
- Prompts have no trailing CRLF and must flush immediately.
