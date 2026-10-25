---
description: "Use when editing RotMud.Core domain types: 64-bit flags, 3-tier currency, vitals, dice, cyclic entity graphs, and shield vectors. Covers ROT 1.4 invariants."
name: "RotMud.Core Domain Rules"
applyTo: "src/RotMud.Core/**"
---

# RotMud.Core Domain Rules

Apply the full contract in `.github/copilot-instructions.md`. Key points for this project:

- Flags are 64-bit: `[Flags] enum : ulong`. Decode `A`..`Z` as `1UL << (c - 'A')` and `a`..`z` as `1UL << (26 + c - 'a')`.
- Vitals are Hit, Mana, Move plus an `int Stun` counter. There is no `max_stun` and no stun prompt token. Max values are computed from class/level/Con, not constants. The vital fields are signed `short` (C `sh_int`), so hit points may go negative.
- Currency is 3-tier: Platinum, Gold, Silver, in the `RotMud.Core.Money` namespace. There is no Copper. Carry weight adds `(silver/10) + (gold*2/5) + (platinum/100)`.
- Runtime state belongs on `Character`, `Room`, `Exit`, `GameObject`, and `Area`. The Phase 1 records (`MobileData`, `ObjectData`, `RoomData`) stay immutable prototypes with no back-pointers.
- `MudWorld` is the only mutation authority: `EnqueueAction` is thread safe, everything else runs on the pulse thread.
- `ShieldFlags.Sanctuary` is `1 << 7` (`SHD_SANCTUARY`). Legacy `AFF_SANCTUARY` also maps to `1 << 7`.
- Entity graphs are cyclic by design (`Fighting`, `InRoom`, `People`, `Leader`/`Followers`). Do not break cycles to satisfy a design preference.
- Dice parsing is zero-allocation and accepts `Count d Sides + Bonus`. Use `Random.Shared` only for gameplay rolls.
- Never use `System.Random` for security material.
- Keep domain types free of I/O and `async` methods.
