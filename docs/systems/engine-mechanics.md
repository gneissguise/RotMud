# Engine Mechanics

**Status:** Reference. This page is the hub for the engine manuals. It lists the
pages the old single file was split into, and holds only the rules that apply
across all of them. Checked against the port on 2026-11-04.

The rules used to live in one 1,938 line file, ordered by when each section was
written rather than by subsystem. Each page below owns one subsystem.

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

- Do not introduce copper or a 4-tier currency.
- Do not add a second copy of a rule that lives on a split page. Vitals and position rules belong
  in [vitals and position](vitals-and-position.md), combat rules in [combat](combat.md), and so on.

## Related

- [Vitals and position](vitals-and-position.md)
- [Combat](combat.md)
- [Play and display](play-and-display.md)
- [Staff tools](../operations/staff-tools.md)
- [Classes, races, and progression](progression.md)
- [Area file specification](../formats/area-file-spec.md)
- [Command dispatch](../reference/commands.md)
