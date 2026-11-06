# Combat

**Status:** Reference. The `help` topics the server prints for a player
fighting, fleeing, or dying. Reproduced from the loaded help data by
`tools/generate_help_docs.py` and checked against it on 2026-11-05.

The verbs that start a fight, end one, or tell you whether to start it. `help
consider` is the one to read before attacking anything, because it compares
the two characters rather than the two levels.

`surrender` is here even though the source ships its text in a file it never
loads; the port loads it, so the topic answers.

## Topics

| Topic | Trust | Source |
| --- | --- | --- |
| `DAMAGE` | 0 | `help.are:34` |
| `DEATH` | 0 | `help.are:169` |
| `FLEE` | 0 | `help.are:506` |
| `CONSIDER` | 0 | `help.are:948` |
| `STEAL` | 0 | `help.are:1041` |
| `SURRENDER` | 0 | `game-help.are:19` |

## Topics in full

### `DAMAGE`

Trust: 0. Every character sees this. Source: `help.are:34`.

The following are the damage messages, and the max amount of hp damage
for each message:
        0       miss            4       scratch
        8       graze           12      hit
        16      injure          20      wound
        24      maul            28      decimate
        32      devastate       36      maim
        40      MUTILATE        44      DISEMBOWEL
        48      DISMEMBER       52      MASSACRE
        56      MANGLE          60      DEMOLISH
        75      DEVASTATE       100     OBLITERATE
        125     ANNIHILATE      150     ERADICATE
        greater than 150 = UNSPEAKABLE

### `DEATH`

Trust: 0. Every character sees this. Source: `help.are:169`.

When your character dies, you are reincarnated back at the Altar of the Temple
of Midgaard.  Your corpse is left behind in the room where you were killed,
together with all of your equipment.

Any spells which were affecting you are canceled by death.

Following and groups are not affected by death.

You lose experience points for dying.  The amount you lose is two-thirds of
the way back to the beginning of your level.

Corpses decay after time, and the objects inside corpses decay with them.
Player corpses last *roughly* 30 hours of game time (15 minutes of real time).
Only the player who died, or someone in the same group, can retrieve objects
from a player's corpse.

### `FLEE`

Trust: 0. Every character sees this. Source: `help.are:506`.

Syntax: flee
Syntax: rescue   <character>

Once you start a fight, you can't just walk away from it.  If the fight
is not going well, you can attempt to FLEE, or another character can
RESCUE you.  (You can also RECALL, but this is less likely to work,
and costs more experience points, then fleeing).

If you lose your link during a fight, then your character will keep
fighting, and will attempt to RECALL from time to time.  Your chances
of making the recall are reduced, and you will lose much more experience.

### `CONSIDER`

Trust: 0. Every character sees this. Source: `help.are:948`.

Syntax: consider <character>

CONSIDER tells you what your chances are of killing a character.
Of course, it's only a rough estimate.

### `STEAL`

Trust: 0. Every character sees this. Source: `help.are:1041`.

Syntax: STEAL coins <character>
Syntax: STEAL <object> <character>

STEAL attempts to steal coins, or an object, from a character.

There are penalties for using STEAL on other players.

In order to STEAL successfully, you must practice the appropriate skill.

### `SURRENDER`

Trust: 0. Every character sees this. Source: `game-help.are:19`.

Syntax: surrender

When you're fighting, you may choose to SURRENDER your opponent. If you
surrender, you will cease fighting. Your opponent may ignore your action
(receiving one free attack) or react in some other way depending on the
situation. Fighting may always be resumed via kill command.
See also: KILL

## Related

- [Combat systems](../../systems/combat.md)
- [Weapon skills](../creation/skills-combat.md)
- [Objects and equipment](objects.md)
