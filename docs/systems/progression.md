# Classes, Races, and Progression

**Status:** reference manual for the Phase 2 domain model and the Phase 4
character commands. Values come from `ROT1_4Src/src/merc.h`, `const.c`,
`class.c`, `skills.c`, and `update.c`.

## 1. Constants

| Constant | Value |
| --- | --- |
| `MAX_CLASS` | 14 |
| `MAX_PC_RACE` | 50 |
| `MAX_LEVEL` | 110 |
| `LEVEL_HERO` | 101 |
| `LEVEL_IMMORTAL` | 102 |
| `MAX_SKILL` | 170 |
| `MAX_STATS` | 5 |
| `MAX_IN_GROUP` | 20 |

Experience gain stops at `LEVEL_HERO`. `gain_exp` returns immediately for
non-player characters and for characters already at or above `LEVEL_HERO`, so
levels 101 and above are administrative, not earned.

## 2. Class table

`class_table` has one entry per class with these fields:

| Field | Meaning |
| --- | --- |
| `name`, `who_name` | Full name and three-letter who-list name |
| `attr_prime` | Prime attribute (`STAT_STR` to `STAT_CON`) |
| `weapon` | Starting weapon vnum |
| `guild[3]` | Guild room vnums |
| `skill_adept` | Maximum learned percentage for class skills |
| `thac0_00`, `thac0_32` | Attack roll interpolation endpoints |
| `hp_min`, `hp_max` | Hit-point gain range per level |
| `fMana` | Whether the class gains full mana per level |
| `base_group`, `default_group` | Starting and default skill groups |

Thac0 interpolates between level 0 and level 32. `skill_adept` is 75 for the
base classes.

## 3. Race tables

Two tables describe a race:

- `race_table`: name, whether it is a player race, and the default `act`,
  `aff`, `off`, `imm`, `res`, `vuln`, `shd`, `form`, and `parts` bits.
- `pc_race_table`: who-name, creation point cost, per-class experience
  multiplier (`class_mult[MAX_CLASS]`, stored as percent times 100), up to five
  bonus skills, starting and maximum stats, and size.

Modern mobiles OR the race bits into their own vectors. `#MOBOLD` records copy
`off`, `imm`, `res`, `vuln`, `form`, and `parts` but not `act`, `aff`, or
`shd`. See [the area specification](../formats/area-file-spec.md).

## 4. Experience per level

`exp_per_level` returns the cost of one level:

```
if NPC: return 1000

expl = 1000
inc  = 500
if points < 40:
    return 1000 * class_mult / 100

points -= 40
while points > 9:
    expl += inc
    points -= 10
    if points > 9:
        expl += inc
        inc *= 2
        points -= 10
expl += points * inc / 10
return expl * class_mult / 100
```

`points` is the character's creation point total (`pcdata->points`).
`class_mult` is the race's multiplier for the character's class, divided by 100.

The threshold to reach `level + 1` is:

```
exp_per_level * (level + 1)
```

A character gains levels in a loop until the threshold exceeds current
experience or the level reaches `LEVEL_HERO`. Each level grants gains once.

## 5. Level gain

`advance_level` performs, in order:

1. Record `last_level` from played time.
2. Set the title from `title_table[class][level][sex]`.
3. Hit points: `con_app[con].hitp + random(hp_min, hp_max)`, then `* 9/10`,
   then `* 7/4`, minimum 4.
4. Mana: `random(4, (4 * int + wis) / 2)`, divided by 3 for non-mana classes,
   then `* 9/10`, then `* 7/4`, minimum 4.
5. Movement: `random(1, (con + dex) / 5)`, then `* 9/10`, then `* 2`,
   minimum 12.
6. Practices: `wis_app[wis].practice`.
7. Trains: `+1`.
8. Update permanent maxima (`perm_hit`, `perm_mana`, `perm_move`).
9. Recompute clan equipment AC for the new level.

The gains are added to both current and permanent maxima. Experience loss is
clamped at one level's cost and does not lower the character's level.

## 6. Skills and practices

- Skills live in `skill_table` with name, per-class level and rating,
  spell function, target, minimum position, and slot.
- `pcdata->learned[skill]` is a percentage. `skill_adept` caps improvement.
- Practices are spent to improve skills; trains are spent on stats and other
  trainers.
- The port keys skills by stable names, not C indexes, because indexes move
  when the table changes.

## 7. Invariants

- Do not let experience gain cross `LEVEL_HERO`.
- Do not add a level above `MAX_LEVEL` (110).
- Do not compute the next-level threshold with floating point. Use integer
  arithmetic and the same operation order as `exp_per_level`.
- Apply the race class multiplier after the base cost, not before.
- Keep max hit, mana, and move at or below 32,767.
- Level changes happen on the pulse loop; saves triggered by level gain are
  queued to the writer.

## 8. Tests

- `exp_per_level` at points 0, 39, 40, 50, 100, and a high value.
- Race multiplier applied once, not twice.
- `gain_exp` at the hero boundary and one point below it.
- `advance_level` minimum gains for low stats and low hit-point classes.
- Permanent maxima increase by exactly the same amount as current maxima.
- Skill lookup by name survives table reordering.

## Related

- [Engine mechanics](engine-mechanics.md)
- [Area file specification](../formats/area-file-spec.md)
