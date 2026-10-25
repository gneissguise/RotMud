# Engine Mechanics

**Status:** reference manual for `src/RotMud.Core/Domain/` and the combat and
update paths. The Phase 2 value types and entity graph are in place; the combat,
regeneration, and reset routines described here arrive in later phases. Values
come from `ROT1_4Src/src/merc.h`, `fight.c`, `update.c`, and `db.c`.

This document covers the rules the engine executes. The file formats that feed
those rules are in [the area specification](../formats/area-file-spec.md).

## 1. Vitals

| Field | Type | Range |
| --- | --- | --- |
| `Hit` / `MaxHit` | 16-bit signed (`sh_int`) | 0 to 32,767 |
| `Mana` / `MaxMana` | 16-bit signed | 0 to 32,767 |
| `Move` / `MaxMove` | 16-bit signed | 0 to 32,767 |
| `Stun` | 32-bit signed | 0 or more, no maximum |

There is no fourth vital and no maximum stun. Maxima are derived from class,
level, and constitution, but the saved value is authoritative on load.

Characters are either player characters (PCs) or non-player characters (NPCs).
This document uses the abbreviations after this point.

`Stun` is a combat round counter, not a health state. It is easy to confuse with
`POS_STUNNED`, which means the character has negative hit points.

## 2. Position and hit points

`update_pos` maps hit points to a position:

| Condition | Position |
| --- | --- |
| `Hit > 0` and position at or below `POS_STUNNED` | `POS_STANDING` |
| `Hit > 0` and already standing or above | unchanged |
| NPC and `Hit < 1` | `POS_DEAD` |
| PC and `Hit <= -11` | `POS_DEAD` |
| PC and `-10 <= Hit <= -6` | `POS_MORTAL` |
| PC and `-5 <= Hit <= -3` | `POS_INCAP` |
| PC and `-2 <= Hit <= -1` | `POS_STUNNED` |

Position values: dead 0, mortal 1, incap 2, stunned 3, sleeping 4, resting 5,
sitting 6, fighting 7, standing 8.

## 3. The stun counter

Lifecycle:

1. `set_fighting` sets `Stun = 0`. Starting a fight clears stun.
2. A successful bash may also stun. If the first `gsn_stun / 5` percent roll
   succeeds, a second roll of the same chance decides: success sets `Stun = 2`,
   failure sets `Stun = 1`. If the first roll fails, stun stays at 0.
3. `multi_hit` runs once per violence pulse (3 s). If `Stun > 0`, it
   decrements by one and returns before any attack.
4. When the decrement reaches 0, the character sees `You regain your
   equilibrium.` and the room sees `$n regains $m equilibrium.` No attack
   happens on that round.
5. The next violence pulse can attack normally.

While `Stun > 0`, the character still has a normal position. The command gate
compares `Position`, so stun does not block commands; it only suppresses combat
rounds.

## 4. Combat round

`violence_update` iterates the character list once per violence pulse:

1. Skip characters with no target or no room.
2. If the character is awake and in the target's room, call `multi_hit`.
   Otherwise call `stop_fighting`.
3. If still fighting, run `check_assist`.
4. For NPCs, fire `TRIG_FIGHT` and `TRIG_HPCNT` MobProgs.

`multi_hit`:

1. For NPCs, decrement `wait` and `daze` by `PULSE_VIOLENCE`.
2. Return if `position < POS_RESTING`.
3. Apply the stun rule above.
4. NPCs use `mob_hit` (the offense flags decide kick, trip, disarm, and so on).
5. PCs make one primary attack, then a dual-wield attack when a secondary
   weapon is equipped. The dual-wield chance is
   `(dual_wield_skill / 3) * 2 + 33` percent.

`one_hit` resolves hit chance, damage dice, damage type, and defenses, then
calls `damage`.

For a non-immortal attacker and a damage type at or above `TYPE_HIT`, `damage`
clamps incoming damage above 1,200. It then applies two compression steps:

```
if (dam > 35) dam = (dam - 35) / 2 + 35;
if (dam > 80) dam = (dam - 80) / 2 + 80;
```

Then it applies immunities, resistances, vulnerabilities, shields, and
position changes. A victim with positive hit points becomes `POS_FIGHTING` and
enters combat with the attacker. A victim with zero or fewer hit points goes
through `update_pos` and can die.

Assist rules, in `check_assist`, are ordered: NPC assist-player flags, player
`PLR_AUTOASSIST` and charmed followers, then NPC assist-all, group, race,
alignment, and same-vnum flags. The last group has a 50 percent chance to
engage and picks a random member of the victim's group.

## 5. Regeneration

`char_update` runs on the tick phase (every 240 pulses, 60 s). Regeneration is
applied only when `Position >= POS_STUNNED` (that is, not mortal, incap, or
dead).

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
hit gain.

After regeneration, `char_update` calls `update_pos` for characters at
`POS_STUNNED`, so a character who regenerates above zero stands up.

## 6. Currency

Three tiers, no copper:

```
1 platinum = 100 gold = 10,000 silver
1 gold     = 100 silver
```

`Normalize` carries silver into gold and gold into platinum so each field stays
below its base. Carried weight includes coin:

```
carry_weight = object_weight
             + silver / 10
             + gold * 2 / 5
             + platinum / 100
```

MobProgs see money as `gold + silver * 100`. Shop and trainer costs are
deducted through the currency helpers, never by editing fields directly.

## 7. Entity graph

The world is a cyclic object graph, not a tree:

- `Character.Fighting` and `Victim.Fighting` point at each other.
- `Character.InRoom` and `Room.People` point at each other.
- `Character.Leader` and `Follower.Leader` form a two-way chain.
- `Object.CarriedBy` or `Object.InRoom` and the owner's content list point at
  each other.
- `Affect` lists hang off characters and objects.

C# collects these cycles. The port does not need manual reference clearing, but
it must never expose the graph to two threads at once. Every mutation happens
on the pulse loop; readers outside the loop receive immutable snapshots.

## 8. Time and area resets

`area_update` runs on the area phase (480 pulses, 120 s). Each area has an
`age` counter:

1. Increment `age`. Skip while `age < 3`.
2. Reset when `!empty && (playerCount == 0 || age >= 15)`, or when
   `age >= 31`.
3. After a reset, set `age` to a random value 0 to 3. The school area is set to
   13 and the clan area to 11, so they repop sooner.
4. An area with no players is marked `empty` after a reset.

At 120 s per area pulse, `age >= 15` is 30 minutes and `age >= 31` is 62
minutes.

## 9. Invariants

- Do not widen vitals beyond the 16-bit cap. Clamp at 32,767.
- Do not add a stun maximum or a stun prompt token.
- Do not reset `Stun` anywhere except `set_fighting` and the decrement in the
  violence round.
- Do not treat `POS_STUNNED` and `Stun > 0` as the same state.
- Do not introduce copper or a 4-tier currency.
- Do not run combat or regeneration off the pulse loop.
- Keep the damage compression steps in the source order. Reversing them changes
  high-end damage.

## Related

- [Classes, races, and progression](progression.md)
- [Area file specification](../formats/area-file-spec.md)
- [Command dispatch](../reference/commands.md)
