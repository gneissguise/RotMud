# Engine Mechanics

**Status:** Reference. This page is the hub for the engine manuals. It lists the
pages the old single file was split into, and holds only the rules that apply
across all of them. Checked against the port on 2026-11-04.

Each page below owns one subsystem. A rule lives on exactly one page.

| Topic | Page |
| --- | --- |
| Vitals, `update_pos`, position and door verbs, containers, food, drink, stun | [Vitals and position](vitals-and-position.md) |
| The violence round, damage, skills, attack rules, death, corpses, money, stealth, theft, off-hand weapons, `mock`, voodoo | [Combat](combat.md) |
| Hit, mana, and movement regen, conditions, the light timer, the idle timer, the void | [Regeneration](regeneration.md) |
| Sector costs, gates, the drifting chain, tracking, recall | [Movement](movement.md) |
| Wearing a piece, the two affect lists, two-handed rules, item decay | [Equipment](equipment.md) |
| The affect engine, casting, every spell family, procs, shields, pets, `identify` | [Affects and spells](affects-and-spells.md) |
| Channels, tells, follow and group links, clans | [Communication](communication.md) |
| The three tiers, carry weight, shop pricing, service counters | [Economy](economy.md) |
| The entity graph, clock and weather, player clock, tick order, resets, mobiles, specials, music | [World, time, and resets](world-and-time.md) |
| Command-line rewriting, colour, emotes, the boards, the display layer | [Play and display](play-and-display.md) |
| Class and race tables, experience, level gain, skills, training and the group table | [Progression](progression.md) |
| Staff dumps, travel, connections, wiznet, logging, switching, pager, password | [Staff tools](../operations/staff-tools.md) |

The file formats that feed these rules are in
[the area specification](../formats/area-file-spec.md).

## Invariants

- Currency is three tiers: platinum, gold, silver. There is no copper, and no fourth tier.
- A rule lives on one page only. Vitals and position belong in [vitals and position](vitals-and-position.md),
  combat in [combat](combat.md), affects in [affects and spells](affects-and-spells.md). A second copy
  drifts, and the code wins when it does.
- The area file formats that feed these rules are in [the area specification](../formats/area-file-spec.md),
  and the command that reaches each rule is in [command dispatch](../reference/commands.md).
