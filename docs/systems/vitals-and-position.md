# Vitals and Position

**Status:** Reference. Vitals, the position ladder, the verbs that move a
character between positions, and the stun counter. Values come from
`rot14-src/src/merc.h`, `fight.c`, and `update.c`, and were checked against the
port on 2026-11-04.

This page covers the body and what a character can do with it outside combat.
The fight itself is in [combat](combat.md), and the tick that regenerates these
pools is still in [engine mechanics](engine-mechanics.md) until it splits out.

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
This page uses the abbreviations after this point.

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

### The position verbs

`stand`, `rest`, `sit`, `sleep`, and `wake` are the only ways a character's position moves
outside combat and `update_pos`. Each takes an optional piece of furniture, and the piece must
be an `ITEM_FURNITURE` carrying a bit for that verb and preposition, so a bed that accepts
`sleep in` need not accept `sit on`:

| Verb | Bits that accept the piece | Capacity field |
| --- | --- | --- |
| `stand` | `STAND_AT`, `STAND_ON`, `STAND_IN` | `value[0]` |
| `rest` | `REST_AT`, `REST_ON`, `REST_IN` | `value[0]` |
| `sit` | `SIT_AT`, `SIT_ON`, `SIT_IN` | `value[0]` |
| `sleep` | `SLEEP_AT`, `SLEEP_ON`, `SLEEP_IN` | `value[0]` |

The occupied piece is remembered in `Character.On`, which is what `hit_gain` and `mana_gain`
read to divide their gain by the furniture's rate in `value[3]` and `value[4]`. `CountUsers`
counts the characters in the room whose `On` is that object, so a bench with a capacity of one
takes one body and refuses the second unless that body is already on it.

`stand` from sleeping clears `On` and re-describes the room, because a sleeper has not seen it
yet. `sleep` is the only one of the five that never looks. `wake` with no argument is `stand`,
and `wake <someone>` stands them up through the same routine, which is why the two share a body.
A character held by the `sleep` spell answers `You can't wake up!` and stays where they are.

Two source quirks survive the port: one `stand` branch tells the room the character stands
`on` what the character was told they stand `in`, and one `sit` branch tells the room `at`
where the actor reads `on`.

### Doors

`open`, `close`, `lock`, and `unlock` take either a direction or a door keyword, plus an object
name. The object half covers a portal (`ITEM_PORTAL`, `EX_*` bits in `value[1]`, key in
`value[4]`) and a container or pit (`CONT_*` bits in `value[1]`, key in `value[2]`). The exit
half reads `Exit.Flags` and `Exit.Key`, where a negative key is how ROT spells "this door has no
lock", so `lock` on such a door answers `It can't be locked.` rather than asking for a key nought.

A door has two sides. Opening or closing one also moves the matching exit in the destination
room, but only when that exit points back, and the far room is told `The $d opens.` or
`The $d closes.` Locking and unlocking move the far side too and say nothing there, which is the
source's own asymmetry.

`find_door` resolves the argument: a direction word names its slot outright, with an
evil-aligned character preferring the underground slot six places later when one exists, and
anything else is a keyword search over the six standard slots. A slot that exists but is not a
door answers `You can't do that.`, and an argument that matches neither an object nor a door
answers `I see no <word> here.`

### Containers, food, and drink

`put` is the only way into a container. It runs the four pouch rules first (cubic zirconium only
in the silk pouch, every other gem only in the leather pouch, and each pouch refusing anything
else), then the quest flag, then a container that carries a weight discount, then two fit checks:
the object's total weight plus the container's true weight against `value[0] * 10`, and the
object alone against `value[3] * 10`. A pit that cannot be picked up stamps what it holds with a
timer of 100 to 200 pulses so a donation pit cleans itself out.

`eat` and `drink` are the only verbs outside the tick that move the condition counters, which is
what makes hunger and thirst playable rather than merely modelled:

| Verb | `COND_FULL` | `COND_HUNGER` | `COND_THIRST` | `COND_DRUNK` |
| --- | --- | --- | --- | --- |
| `eat` | `+ value[0]` | `+ value[1]` | unchanged | unchanged |
| `drink` | `+ amount * full / 4` | `+ amount * food / 2` | `+ amount * thirst / 10` | `+ amount * proof / 36` |

A drink's `amount` is the liquid's swallow size, capped by what the container holds, and tripled
for a fountain. A fountain is never emptied by drinking; a fountain of blood is, because the
drink destroys it. Drinking above ten points of drunkenness fails outright, eating above forty
points of fullness is refused, and either can poison the character through `value[3]`.

`fill` tops a carried container up in one step, and `pour` moves only as much as the destination
can still take. Both read the same liquid table, so a container of ale poured into a flask of
water is refused rather than mixed.

`pick` is the one door verb with a skill behind it, and it is the only place in the port where a
refusal still costs the wait, because the source sets the lag before it looks at anything:

1. Charge `skill_table[gsn_pick_lock].beats`, which is twelve pulses.
2. Refuse while an awake mobile stands in the room whose level is more than five above the
   picker's.
3. Roll the learned percentage; a roll above it answers `You failed.` and trains the skill down
   a step.
4. Run the portal, container, or exit half.

An immortal skips the closed, no-lock, and pickproof gates on a door, so a builder can open what
a player cannot pick. A portal has no "already unlocked" check at all, which means picking an
unlocked gate still reports success.

### Reading the room

`exits`, `scan`, `look`, and the auto-exit flag all share one walk of the six exit slots, and all
of them apply the evil-aligned preference for the underground slot six places later:

| Verb | What it reports |
| --- | --- |
| `exits` | Each open door with its destination, and the room number for an immortal |
| `exits auto` | The single `[Exits: north east]` line `look` appends for the flag |
| `scan` | Every character up to three rooms away, by depth and direction |
| `look <direction>` | The exit's own description |

A closed door is not an exit for `exits`, but it is for `look`. A portal object named for a
direction counts as an exit when the room has none, which is how a builder fakes a door.

`scan` has three depths, and each has its own sentence: `right here.`, `nearby to the north.`,
`not far north.`, and `far to the north.` Above the first depth the scanner normally sees
`Something is moving`, and only the farsight affect names the character.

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

## Invariants

- Do not widen vitals beyond the 16-bit cap. Clamp at 32,767.
- Do not add a stun maximum or a stun prompt token.
- Do not reset `Stun` anywhere except `set_fighting` and the decrement in the
  violence round.
- Do not treat `POS_STUNNED` and `Stun > 0` as the same state.

## Related

- [Combat](combat.md): the round, the damage ladder, and the skills.
- [Engine mechanics](engine-mechanics.md): affects, regeneration, equipment, and the rest that
  has not split out yet.
