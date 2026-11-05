# Regeneration and the Tick

**Status:** Reference. The regen formulas, the four condition counters, the light
timer, the idle timer, and the void. Values come from `ROT1_4Src/src/update.c`
and `merc.h`, and were checked against the port on 2026-11-04.

Regeneration belongs to `char_update` on the tick phase (every 240 pulses, 60 s) and
applies only when `Position >= POS_STUNNED` (that is, not mortal, incap, or dead).
It is implemented in `Regeneration` for the formulas and `CharUpdate` for the
tick that drives them.

## Hit, mana, and movement gain

PC hit gain, before modifiers:

```
gain = max(3, con - 3 + level / 2) + class.hp_max - 10
```

Then:

| Modifier | Effect |
| --- | --- |
| Fast healing skill roll | adds `number * gain / 100` |
| Sleeping | no reduction |
| Resting | `gain / 2` |
| Fighting | `gain / 6` |
| Other positions | `gain / 4` |
| Hunger 0 | `gain / 2` |
| Thirst 0 | `gain / 2` |
| Room heal rate | `gain * heal_rate / 90` |
| Furniture | `gain * value[3] / 90` |
| Poison | `gain / 4` |
| Plague | `gain / 8` |
| Haste or slow | `gain / 2` |

The result is capped at `MaxHit - Hit`. Mana uses the same shape with
`(wis + int + level) / 3 * 2`, a meditation roll, and `mana_rate`. Movement uses
`max(15, level)` plus dexterity when sleeping or resting, then the same room,
furniture, condition, poison, plague, and haste modifiers.

NPC gains are simpler: `5 + level` for hit and mana, `level` for movement, with
multipliers for sleeping, resting, and fighting. `AFF_REGENERATION` doubles NPC
hit gain. Mobiles have no conditions, so hunger and thirst never apply to them.

Regeneration itself does not train anything: `char_update` in the source calls no improvement
hook, so a fast healing roll grants the extra hit points and nothing more. The two rolls that do
train are fast healing and meditation, through `SkillImprove` in
[progression](progression.md).

After regeneration, `char_update` calls `update_pos` for characters at
`POS_STUNNED`, so a character who regenerates above zero stands up.

## Conditions and the light timer

Four counters in `pcdata->condition` drift each tick, and a new character starts
at 48 for full, thirst, and hunger and 0 for drink:

| Condition | Change per tick | Announcement |
| --- | --- | --- |
| drunk | -1 | `You are sober.` on reaching 0 from a non-zero value |
| full | -2, or -4 above medium size | none |
| thirst | -1 | `You are thirsty.` on reaching 0 |
| hunger | -1, or -2 above medium size | `You are hungry.` on reaching 0 |

Counters clamp between 0 and 48, and a counter of -1 is frozen for that
character. The hunger and thirst lines repeat every tick while the counter sits
at zero, matching the source. Mobiles and immortals are skipped.

The same tick burns one hour off a lit `ITEM_LIGHT` in the light slot: the charge
in `value[2]` falls, `a torch flickers.` is sent while five or fewer remain, and
at zero the room's light count falls, the object is extracted, and the holder and
the room are told the light went out.

## The idle timer and the void

`char_data.timer` is one field with two jobs. A player below immortal advances it
once a tick, and an abandoned pet counts down to dust on it as well.

| Timer | What happens |
| --- | --- |
| 12 | The void opens. The room is remembered in `was_in_room`, any fight is released, the room hears `$n disappears into the void.`, the player is told `You disappear into the void.`, is saved if above level one, and is moved to limbo |
| 30 | The player is remembered, and after the loop `char_update` runs `do_quit(ch, "")` on them |
| 6 (`hastimer`) | A pet that lost its master decays into dust and is extracted with what it carries |

Every input line calls `stop_idling` before anything is parsed, page and password
prompts included: the counter returns to zero, `was_in_room` is cleared, and the
room hears `$n has returned from the void.` An immortal never reaches the counter,
so staff are never collected; the source carries a second `IS_IMMORTAL` test that
pins the counter to zero but sits inside the guard that already excludes them, so
it can never fire.

The tick also dismisses the entering player's own alternates: `nanny` sweeps
`pcdata->dupes` through `get_char_mortal` and runs `force_quit` on any that are
already playing, which costs 25 experience for a connected fighter and 50 for an
incapacitated one, twice that for a link-dead copy. Until a line arrives, a tell to
a player whose link has gone is held in their tell buffer rather than lost.

One branch of `char_update` is not ported. The wander-home test reads `ch->zone`,
and nothing in ROT 1.4 ever assigns that field anything but NULL: `char_to_room`
does not touch it, `alloc_perm` hands out zeroed memory, and the only three writers
clear it. The branch cannot fire and is recorded as dead code rather than given a
home-zone concept the source does not have.

## Related

- [Vitals and position](vitals-and-position.md): the pools this refills and the positions that
  scale the rate.
- [Movement](movement.md): the cost walking charges.
- [Engine mechanics](engine-mechanics.md): the affects and spells that divide the gain, still
  on that page.
