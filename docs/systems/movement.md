# Movement

**Status:** Reference. Sector costs, the flight and haste modifiers, gates walked
as exits, and the chain that drifts between rooms. Values come from
`ROT1_4Src/src/const.c`, `act_move.c`, and `db.c`, and were checked against the
port on 2026-11-04.

## Travel cost

Walking charges movement points from `movement_loss[]` in `const.c`, indexed by
sector type and clamped at `SECT_MAX - 1`:

| Sector | Cost | Sector | Cost |
| --- | --- | --- | --- |
| inside | 1 | water (swim) | 4 |
| city | 2 | water (no swim) | 6 |
| field | 2 | unused | 1 |
| forest | 3 | air | 6 |
| hills | 4 | desert | 10 |
| mountain | 6 | | |

The cost for one step is `(loss[from] + loss[to]) / 2`. Flying or haste halves
it, slow doubles it, and a character whose movement points are below the cost
sees `You are too exhausted.` and stays put. Only players pay; mobiles move for
free.

## Moveable exits and the chain

A gate is an object rather than an exit. It is an `ITEM_EXIT` whose keyword list is `exit
<direction>` and whose short description is the bare direction word, so `north` answers to it,
and whose `value[0]` is the room it leads to. Three readers make one work:

- `exits` and the `[Exits:]` line list the direction a gate stands for when the room has no exit
  there, which is how the chain gate appears at all.
- Walking a direction the room has no exit for runs `enter_exit` when an object answers to that
  word, so `down` in the chain room steps through the gate. This only happens when nobody is
  reading quietly, which is why a mobile never walks into one.
- `enter <gate>` is a different routine over a different object type: that is `do_enter`, the
  portal spell's `ITEM_PORTAL` gate, which carries a charge count and gate flags. A gate has
  neither, so `enter` will not take you through one.

`enter_exit` charges the same average sector cost `move_char` does but not the guild-room refusal,
and it charges one round of lag where a walk charges none, so a gate is a way past a locked door
rather than a free step. Its departure line names the gate (`$n leaves $p.`) instead of a
direction, and its follower chain recurses into itself rather than into `move_char`.

`randomize_entrances` is what builds them. It has two branches and three callers:

| Branch | Runs when | What it does |
| --- | --- | --- |
| clan halls | the boot pass, or `randclan` | rebuilds one reciprocal gate pair per hall |
| the chain | the boot pass, or the tick | drifts the chain to a random neighbour |

The clan branch asks for a hall with no exit in the drawn direction and a landing room that keeps
both its own door and its evil-aligned twin clear, and refuses a landing that is private, safe,
solitary, implementor only, gods only, heroes only, newbies only, lawful, nowhere, or locked. All
fifteen rows of the shipped `clan_table` point at the altar, so in practice `randclan` still moves
nothing; the branch exists for a builder who gives a clan a hall.

The chain branch runs only for room 7914 in `redferne.are`, gives up half the time, and moves the
chain one room. It reads the current room out of the `exit down` gate in 7914, draws a door from
0 to 3 that leads into the castle's own rooms (3100 to 3141 except 3106, 3110, 3114, 3137, and
3138, plus 3270 to 3273, 3144, and 3255), announces `The chain drifts off to the <direction>.` to
the room it leaves and `A chain drifts in from the <opposite>.` to the room it reaches, rebuilds
the gate in 7914, and drops the chain object in the new room. The `chain` room number also makes
`look` append the huge black iron chain sentence to whichever room it is hanging over, which is
the only trace a player who is not standing in it ever sees.

Two of the source's loops here are unbounded, because they keep drawing until the data satisfies
a filter that a sparse vnum space may never satisfy. The port bounds both and gives up instead.

## Related

- [Vitals and position](vitals-and-position.md): the move pool that pays for a step and the exit
  walk `exits`, `scan`, and `look` share.
- [Regeneration](regeneration.md): where the movement points come back.
- [Engine mechanics](engine-mechanics.md): the tick that drifts the chain.
