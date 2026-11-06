# Spells: Movement and Utility

**Status:** Reference. The `help` topics the server prints for a spellcaster
moving, examining, or reshaping something. Reproduced from the loaded help
data by `tools/generate_help_docs.py` and checked against it on 2026-11-05.

`cast` itself is the first topic here, because the syntax every other spell
page assumes is described once. The rest move a character, read a fact, or
make a permanent change to a piece of equipment.

`help voodoo` is worth reading in full: it is the only way to reach a player
who is hiding, and it needs a body part.

## Topics

| Topic | Trust | Source |
| --- | --- | --- |
| `CAST` | 0 | `help.are:426` |
| `CHANGE SEX` | 103 | `help.are:1666` |
| `CHARM PERSON` | 0 | `help.are:1672` |
| `CONTROL WEATHER` | 0 | `help.are:1698` |
| `DISPEL MAGIC` | 0 | `help.are:1795` |
| `EMPOWER` | 0 | `help.are:1818` |
| `ENCHANT WEAPON` | 0 | `help.are:1827` |
| `ENCHANT ARMOR` | -1 | `help.are:1837` |
| `IDENTIFY` | 0 | `help.are:1878` |
| `KNOW ALIGNMENT` | 0 | `help.are:1904` |
| `LOCATE OBJECT` | 0 | `help.are:1910` |
| `PASS DOOR` | 0 | `help.are:1916` |
| `RESURRECT` | 0 | `help.are:1932` |
| `ANIMATE` | 0 | `help.are:1940` |
| `CONJURE` | 0 | `help.are:1948` |
| `VOODOO` | 0 | `help.are:1957` |
| `SUMMON` | 0 | `help.are:2022` |
| `TELEPORT` | 0 | `help.are:2029` |
| `VENTRILOQUATE` | 0 | `help.are:2036` |
| `WORD OF RECALL` | 0 | `help.are:2052` |

## Topics in full

### `CAST`

Trust: 0. Every character sees this. Source: `help.are:426`.

Syntax: cast <spell> <target>

Before you can cast a spell, you have to practice it.  The more you practice,
the higher chance you have of success when casting.  Casting spells costs mana.
The mana cost decreases as your level increases.

The <target> is optional.  Many spells which need targets will use an
appropriate default target, especially during combat.

If the spell name is more than one word, then you must quote the spell name.
Example: cast 'cure critic' frag.  Quoting is optional for single-word spells.
You can abbreviate the spell name.

When you cast an offensive spell, the victim usually gets a saving throw.
The effect of the spell is reduced or eliminated if the victim makes the
saving throw successfully.

See also the help sections for individual spells.

### `CHANGE SEX`

Trust: 103. Printed only to a character whose trust is 103 or higher. Source: `help.are:1666`.

Syntax: cast 'change sex' <victim>

This spell changes the sex of the victim (temporarily).

### `CHARM PERSON`

Trust: 0. Every character sees this. Source: `help.are:1672`.

Syntax: cast 'charm person' <victim>

This spell, if successful, causes the victim to follow you and to take orders
from you.  Use ORDER to order your charmed followers.

You are responsible for the actions of your followers.  Conversely, other
people who attack your followers will be penalized as if they attacked you.

### `CONTROL WEATHER`

Trust: 0. Every character sees this. Source: `help.are:1698`.

Syntax: cast 'control weather' better
Syntax: cast 'control weather' worse

This spell makes the weather either better or worse.

### `DISPEL MAGIC`

Trust: 0. Every character sees this. Source: `help.are:1795`.

Also answers to: `CANCELLATION`.

Syntax: cast 'dispel magic' <character>
        cast 'cancellation' <characte>

Both of these spells remove magical effects from the target.  Dispel magic
has a reduced chance of working, and is considering an attack spell.
Cancellation can only be used on allies, but is much more effective and does
not provoke attack.  Unfortunately, the spells do not discriminate between
harmful and benign spells.

The chance of dispelling is based on the level of the spell. Permanent spells
(such as mobile sanctuary) are much harder to remove.  Not all spells may
be dispelled, notable examples are poison and plague.

### `EMPOWER`

Trust: 0. Every character sees this. Source: `help.are:1818`.

Syntax: cast empower <spell>

This spell magically binds another spell to either a scroll, or a
potion, depending on the type of spell being bound.  This spell
can be quite costly in terms of mana, since not only does it use
mana for this spell, but also for the spell being bound.

### `ENCHANT WEAPON`

Trust: 0. Every character sees this. Source: `help.are:1827`.

Syntax: cast 'enchant weapon' <weapon>

This spell magically enchants a weapon, increasing its to-hit and to-dam
bonuses by one or two points.  Multiple enchants may be cast, but as the
weapon grows more and more powerful, it is more likely to be drained or
destroyed by the magic.  Also, every successful enchant increases the level
of the weapon by one...and there is no turning back.

### `ENCHANT ARMOR`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `help.are:1837`.

The enchant armor spell imbues armor with powerful protective magics. It is
not nearly as reliable as enchant weapon, being far more prone to destructive
effects.  Each succesful enchant increases the plus of the armor by 1 or 2
points, and raises its level by one.

### `IDENTIFY`

Trust: 0. Every character sees this. Source: `help.are:1878`.

Syntax: cast identify <object>

This spell reveals information about the object.

### `KNOW ALIGNMENT`

Trust: 0. Every character sees this. Source: `help.are:1904`.

Syntax: cast 'know alignment' <character>

This spell reveals the alignment of the target character.

### `LOCATE OBJECT`

Trust: 0. Every character sees this. Source: `help.are:1910`.

Syntax: cast 'locate object' <name>

This spell reveals the location of all objects with the given name.

### `PASS DOOR`

Trust: 0. Every character sees this. Source: `help.are:1916`.

Syntax: cast 'pass door'

This spell enables the caster to pass through closed doors.

### `RESURRECT`

Trust: 0. Every character sees this. Source: `help.are:1932`.

Syntax: cast resurrect

This spell will resurrect the first corpse in the room it finds, turning
it into a zombie.  Zombies are considered pets, and cannot be created if
you already have a pet.

### `ANIMATE`

Trust: 0. Every character sees this. Source: `help.are:1940`.

Syntax: cast animate <object>

This spell will reanimate dead body parts from your inventory into charmed
mobiles.  These are not considered pets, so there is no limit to the
number of body parts you can animate.

### `CONJURE`

Trust: 0. Every character sees this. Source: `help.are:1948`.

Syntax: cast conjure

This spell will conjure up a powerful pet demon.  As pets, a demon cannot
be conjured if you already have a pet.  The conjure spell requires a
special source of power to be used, similar to the portal and nexus
spells, though not the same source.

### `VOODOO`

Trust: 0. Every character sees this. Source: `help.are:1957`.

Syntax: cast voodoo
        voodoo <pin|trip|throw>

The voodoo spell will turn a sliced-off body part of a PC character into
a voodoo doll.  Hold the body part in your hand when casting.

The voodoo command can be used to inflict pain, trip, or throw another
player accross the room (or sometimes out of the room).  Hold the
voodoo doll in your hand when using the command.

Voodoo dolls in your name can be destroyed with the help of the priests
in the church, but at a hefty price.

After the successful use of a voodoo doll, your victim will be immune to
the effects of another use for 1 tick.

WARNING WARNING WARNING WARNING WARNING WARNING WARNING WARNING
Having a voodoo doll in your inventory makes you vulnerable to
PKILL by the victim of the curse, with NO restrictions
of level, tier, or clan affiliation.
Because of this, you cannot give a voodoo doll to another person,
or use the transport spell on a doll, they must pick it up of thier
own free will.  If you pick up your own voodoo doll, it will soon
vanish.

### `SUMMON`

Trust: 0. Every character sees this. Source: `help.are:2022`.

Syntax: cast summon <character>

This spell summons a character from anywhere else in the world into your room.
Characters who are fighting may not be summoned.

### `TELEPORT`

Trust: 0. Every character sees this. Source: `help.are:2029`.

Syntax: cast <teleport>

This spell takes you from your current location to a random location somewhere
in the world.

### `VENTRILOQUATE`

Trust: 0. Every character sees this. Source: `help.are:2036`.

Syntax: cast ventriloquate <speaker> <message>

This spell throws your voice, making it appear that some other object or
character in the room is saying your message.  Victims who make their saving
throw will know that someone is using ventriloquism, but not who.  Victims who
fail their saving throw will think that the object or character really did say
your message.

### `WORD OF RECALL`

Trust: 0. Every character sees this. Source: `help.are:2052`.

Syntax: cast 'word of recall'

This spell duplicates the built-in RECALL ability.  It is provided solely for
Merc-based muds which wish to eliminate the built-in ability while still
providing the spell.

## Related

- [Affects and spells](../../systems/affects-and-spells.md)
- [Movement](movement.md)
- [Objects and equipment](objects.md)
