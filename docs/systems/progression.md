# Classes, Races, and Progression

**Status:** Reference. Values come from `rot14-src/src/merc.h`, `const.c`,
`class.c`, `skills.c`, and `update.c`, and were checked against the port on
2026-11-04.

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

`RaceTable` ports the nineteen playable entries in source order, so the index is
the value `char_data.race` stores. Each carries its who-name, point cost, size,
`StartingStats`, `MaxStats`, the five flag vectors, its per-class experience
multiplier, and its bonus skill groups.

Modern mobiles OR the race bits into their own vectors. `#MOBOLD` records copy
`off`, `imm`, `res`, `vuln`, `form`, and `parts` but not `act`, `aff`, or
`shd`. See [the area specification](../formats/area-file-spec.md).

## 4. Experience per level

`Experience.Cost` ports this function, and `Experience.NextLevelThreshold` is
`Cost * (level + 1)`. `Experience.Grant` is `gain_exp`: it refuses a mobile or a
character at `LEVEL_HERO`, floors experience at one level's cost, then loops
levels while the threshold is met, calling `LevelUp.Apply` for each. The race's
`ClassExperienceMultiplier` column supplies `class_mult`, and
`Character.CreationPoints` supplies `points`.

The C pseudocode follows.

`exp_per_level` returns the cost of one level:

```text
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

```text
exp_per_level * (level + 1)
```

A character gains levels in a loop until the threshold exceeds current
experience or the level reaches `LEVEL_HERO`. Each level grants gains once.

## 5. Level gain

`RotMud.Core.Progression.LevelUp` ports steps 3 to 7 as `Compute` and `Apply`.
`Compute` returns the numbers, `Apply` adds them to the three maxima and leaves
the current values alone, which is what the C code does, then grants the level's
`wis_app` practices and its single training session. Both take an injected
`Random`, so tests seed it. Step 1 is `PlayerClock`, step 2 is the caller's job,
step 8 has no counterpart because the port keeps one maximum per vital, and step
9 rebuilds clan armour through the same wear path. Every caller sets the title
through `CharacterCreation.TitleFor`.

The gain message lives in `LevelUps`, the message half of `gain_exp`. Every caller of
`Experience.Grant` passes the result to `LevelUps.Announce`, which writes
`You raise a level!!` followed by two spaces and no newline, then
`Your gain is: H/M hp, H/M m, H/M mv P/P prac.` and then queues one save through the sink.
`AdvanceCommand` uses the same `LevelUps.GainLine`, because ROT prints that line from
`advance_level` for both paths.

A batch of two or more levels is replayed one line at a time. `Announce` winds the character's
maxima and practice count back by the whole batch and then adds each level's gain before
printing it, so the totals on the right of each slash are that level's, not the last one's.
The source can only produce this through one enormous `gain_exp` award, since it saves on each
level and the loop is bounded by the threshold arithmetic.

`last_level` is stamped from played time, the wiznet line reaches the immortals
through `LevelUps.Announce`, and clan armour is rebuilt on every level gain. The
port keeps one maximum per vital, so there is no separate permanent pool.

Attributes come from `Character.GetCurrentStat`, the `get_curr_stat` port:
`perm_stat + mod_stat`, floored at 3 and capped at the race maximum plus four,
plus two for the class prime, plus one for humans, never above 25. Mobiles and
immortals cap at 25. Creation copies `pc_race_table.stats` into `perm_stat`, and
`CharacterSaveData` stores both vectors.

The original section follows, with the C ordering intact.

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

The gains are added to the three maxima. Current vitals are left alone, as in
the C code, so a level-up raises the ceiling and not the pool. Experience loss
is clamped at one level's cost and does not lower the character's level.

## 6. Skills and practices

- Skills live in `skill_table` with name, per-class level and rating,
  spell function, target, minimum position, and slot. The port generates all 156
  rows from `const.c` into `SkillTable.Generated.cs` with
  `tools/generate_tables.py`, and looks them up by name.
- `pcdata->learned[skill]` is a percentage. `skill_adept` caps improvement; every
  class in ROT 1.4 has 75, so `SkillGrants.SkillAdept` is a single constant.
- Practices are spent to improve skills, at
  `int_app[INT].learn / rating[class]` per session, with the source's unfloored
  integer division, so a low-intelligence character practising a hard skill can
  spend a session for nothing; trains are spent on the five attributes, capped by
  `get_max_train`, and on the three vital maxima, which each gain ten.
- A new character knows the `rom basics` group, its class base group, and recall
  at fifty percent, which is what `nanny` grants before it offers the
  customization branch. `SkillGrants` is the `group_add` and `gn_add` port, and
  it recurses through nested groups.
- The port keys skills by table index at runtime, because the generated table is
  fixed, and the save document stores the learned array densely. A document
  written by a different table is normalised on load by length.

### Learning by doing

`check_improve` (`skills.c:916`) is the other way a percentage moves, and the only way past
the practice ceiling of 75. Every use of a skill calls it with a multiplier that says how much
that use is worth learning from: one for the combat skills, two for dirt and berserk, five for
a weapon hit and a second attack, six for the later attacks, the defences, and enhanced
damage, and four for a haggled price.

Three guards return before any roll, which keeps a combat round's roll sequence unchanged for
a character who cannot learn from the use: a mobile, a skill the character has not learned at
all, a skill above their class level, and a class rating of zero. A skill already at 100 also
returns.

The gate is `10 * int_app[INT].learn / (multiplier * rating * 4) + level` against one roll in
a thousand, so high intelligence and a low multiplier both help. A success that passes the
gate then has a `100 - learned` chance, floored at 5 and capped at 95, to add one point and
send `You have become better at <skill>!`. A failure has a `learned / 2` chance, floored at 5
and capped at 30, to add one to three points and send `You learn from your mistakes, and your
<skill> skill improves.`. Either way the character earns twice the skill rating in experience.

Practising a skill to 75 and then using it is therefore the intended road to 100, and a
character who never uses a skill never passes 75.

## Training and the group table

Three currencies buy knowledge, and they are not interchangeable without a trainer:

- A practice buys a percentage of a skill the character already knows, through `practice`.
- A training session buys a vital, through `train`.
- A training session also buys a whole group or a single skill, through `gain`.

`gain` needs a mobile carrying `ACT_GAIN` in the room. Its four fixed words move value between the
currencies: `convert` spends six practices for a session, `study` spends a session for six
practices, and `points` spends two sessions to buy one creation point back and then recomputes
the experience total from the cheaper level cost. Everything else is a group name first and a
skill name second, in that order, because a name can be both.

The price of a group is its `rating` column for the character's class, and zero or negative means
the class cannot buy it at all. That column is fourteen entries wide, one per class, and it lives
in the generated table beside the member list. A skill is priced the same way from the skill
table's own `rating` column, and a spell cannot be bought singly at all: `gain` answers that the
whole group is needed, which is why the listing skips every spell row.

Holding a group is tracked separately from knowing its skills. `group_known` is its own ledger on
the character, because a group can be held while one of its member skills is still at one
percent, and buying the same group twice is refused on the ledger rather than on the skills.
Creation and training both write that ledger, so the two paths cannot disagree.

`groups` and `class` are three views of the same table over the same ledger: what the character
holds, the whole table, and one group's members. `class` prices each member by the level the
character's class learns it, so a member the class never learns is simply absent.

## 7. Invariants

- Do not let experience gain cross `LEVEL_HERO`.
- Do not add a level above `MAX_LEVEL` (110).
- Do not compute the next-level threshold with floating point. Use integer
  arithmetic and the same operation order as `exp_per_level`.
- Apply the race class multiplier after the base cost, not before.
- Keep max hit, mana, and move at or below 32,767.
- Level changes happen on the pulse loop; saves triggered by level gain are
  queued to the writer.
- Every caller of `Experience.Grant` hands the result to `LevelUps.Announce`. The grant cannot
  print and the source always announces, so a caller that drops the result levels a character
  in silence.

## 8. Tests

- `exp_per_level` at points 0, 39, 40, 50, 65, and a high value.
- Race multiplier applied once, not twice.
- `gain_exp` at the hero boundary and one point below it.
- `ExperienceTests` covers the cost steps, the multiplier, the level loop, the
  floor, the hero cap, and the mobile refusal.
- `advance_level` minimum gains for low stats and low hit-point classes.
- `TitleTable` carries all 111 levels for each of the fourteen classes, flattened
  to `level * 2 + sex`. `CharacterCreation.Finish` applies the new-character
  bonuses from `nanny` (three points on the class prime, one level of experience,
  full vitals, 25 practices, 23 training sessions, and the level-one title), and
  `Experience.Grant` refreshes the title on each level. Creation also grants the
  starting skill groups, so `practice` and `train` have something to spend.
- `get_curr_stat` clamping: race ceiling, prime bonus, human bonus, the floor of
  3, and the mobile and immortal ceiling.
- `TitleTableTests` covers a title for every class and level, the source typos,
  and the `set_title` spacing; `ScoreCommandTests` covers every sheet line.
- The port has `CharacterStatsTests` and `LevelUpTests`; the two experience
  cases still need `exp_per_level`.
- Permanent maxima increase by exactly the same amount as current maxima.
- Skill lookup by name survives table reordering.
- `SkillImproveTests` covers the four guards, a failed gate, a success's one point, a
  failure's one to three, the two chance ceilings, the experience award, the message going to
  the character who improved rather than to the caller's context, and a `bash` that lands in a
  real round raising the skill.
- `LevelUpsTests` covers the raise and gain line pair on one line, the two-level replay with
  its running totals, the single queued save, the format itself, and a skill improvement that
  crosses a threshold and prints the line.
- `SkillCommandTests` covers the table lookups, the creation grants, the practice
  list, the trainer refusals, the adept ceiling, the training menu, the attribute
  ceiling, and the vital increases. `AdvanceCommandTests` covers every refusal,
  the raise path, and the demotion path.

## Related

- [Engine mechanics](engine-mechanics.md)
- [Area file specification](../formats/area-file-spec.md)
