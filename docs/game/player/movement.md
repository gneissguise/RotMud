# Movement and Position

**Status:** Reference. The `help` topics the server prints for a player moving
through the world. Reproduced from the loaded help data by
`tools/generate_help_docs.py` and checked against it on 2026-11-05.

Walking, the position verbs, and the two ways out of trouble: `flee` is on the
combat page, and `recall` is here.

`help exits` explains the bracket line at the bottom of a room, which is the
only statement of where you can go.

## Topics

| Topic | Trust | Source |
| --- | --- | --- |
| `NORTH` | 0 | `help.are:415` |
| `EXITS` | 0 | `help.are:447` |
| `ORDER` | 0 | `help.are:547` |
| `REST` | 0 | `help.are:561` |
| `FOLLOW` | 0 | `help.are:955` |
| `VISIBLE` | 0 | `help.are:978` |
| `RECALL` | 0 | `help.are:1006` |
| `GATE` | -1 | `rot.are:584` |

## Topics in full

### `NORTH`

Trust: 0. Every character sees this. Source: `help.are:415`.

Also answers to: `SOUTH`, `EAST`, `WEST`, `UP`, `DOWN`.

Syntax: north
Syntax: south
Syntax: east
Syntax: west
Syntax: up
Syntax: down

Use these commands to walk in a particular direction.

### `EXITS`

Trust: 0. Every character sees this. Source: `help.are:447`.

Syntax: exits

Tells you the visible exits of the room you are in.  Not all exits are visible.
You can use the 'bump' technique to find hidden exits.  (Try to walk in a
certain direction and see what you bump into).

### `ORDER`

Trust: 0. Every character sees this. Source: `help.are:547`.

Syntax: order <character> command
Syntax: order all command

ORDER orders one or all of your charmed followers (including pets) to
perform any command.  The command may have arguments.  You are responsible
for the actions of your followers, and others who attack your followers
will incur the same penalty as if they attacked you directly.

Most charmed creatures lose their aggresive nature (while charmed).

If your charmed creature engages in combat, that will break the charm.

### `REST`

Trust: 0. Every character sees this. Source: `help.are:561`.

Also answers to: `SLEEP`, `STAND`, `WAKE`.

Syntax: rest
Syntax: sleep
Syntax: stand
Syntax: wake

These commands change your position.  When you REST or SLEEP, you
regenerate hit points, mana points, and movement points faster.
However, you are more vulnerable to attack, and if you SLEEP,
you won't hear many things happen.

Use STAND or WAKE to come back to a standing position.  You can
also WAKE other sleeping characters.

### `FOLLOW`

Trust: 0. Every character sees this. Source: `help.are:955`.

Also answers to: `GROUP`.

Syntax: follow <character>
Syntax: group
Syntax: group <character>

FOLLOW starts you following another character.  To stop following anyone else,
just FOLLOW <yourself>.

GROUP <character> makes someone who is following you a member of your group.
Group members share experience points from kills and may use the GTELL and
SPLIT commands.  If anyone in your group is attacked, you will automatically
join the fight.

If the <character> is already a member of your group, then GROUP will
kick out the <character> from your group.  Characters can also leave your
group by using a FOLLOW command to stop following you.

GROUP with no argument shows statistics for each character in your group.

You may FOLLOW and GROUP only with characters who are within five levels of
your own.

### `VISIBLE`

Trust: 0. Every character sees this. Source: `help.are:978`.

VISIBLE cancels your hiding and sneaking, as well as any invisibility,
making you visible again.

### `RECALL`

Trust: 0. Every character sees this. Source: `help.are:1006`.

Also answers to: `/`.

Syntax: RECALL

RECALL prays to your god for miraculous transportation from where you are
back to the Temple of Midgaard.  '/' is a synonym for RECALL.
If you are a member of a clan that has it's own reincarnation room,
your god will transport you there, unless you have been labeled a thief
or killer.

If you RECALL during combat, you will lose experience (more than for fleeing),
and you will have a chance of failing (again, more than for fleeing).  This
chance is based on your recall skill, although a 100% recall does not
insure success.

RECALL costs 1/4 of your movement points.

RECALL doesn't work in certain god-forsaken rooms.  Characters afflicted by a
curse may not recall at all.

### `GATE`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `rot.are:584`.

The gate spell is a powerful transportation magic that opens up a portal
between your character and another person or creature somewhere else in the
world.  This portal will transport you and any pet you might have, but not
other members of your group.  Monsters recieve a save against gate, and
monster or players more than 3 levels higher than you can not be gated to at
all.  God rooms, private rooms, and no recall rooms cannot be gated to, and
no recall rooms cannot be gated out of.  Finally, any god or hero is also
immune to gate, as well as any player who has no summon set.  Clan members
may not be gated to except by their fellow Clan members.

## Related

- [Movement systems](../../systems/movement.md)
- [Combat](combat.md)
- [Information and status](information.md)
