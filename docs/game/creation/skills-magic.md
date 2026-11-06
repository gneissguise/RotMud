# Spell Skills

**Status:** Reference. The `help` topics the server prints for a caster
checking what a class skill does. Reproduced from the loaded help data by
`tools/generate_help_docs.py` and checked against it on 2026-11-05.

The class skills that behave like spells without being in a spell group: the
two detection skills, the holy and unholy attacks, the two transport skills,
and the four that change how fast a character acts.

## Topics

| Topic | Trust | Source |
| --- | --- | --- |
| `DETECT GOOD` | -1 | `group.are:1296` |
| `DISPEL GOOD` | -1 | `group.are:1303` |
| `RECHARGE` | -1 | `group.are:1310` |
| `DEMONFIRE` | -1 | `group.are:1319` |
| `RAY OF TRUTH` | -1 | `group.are:1327` |
| `PORTAL` | -1 | `group.are:1336` |
| `NEXUS` | -1 | `group.are:1347` |
| `HEAT METAL` | -1 | `group.are:1357` |
| `HOLY WORD` | -1 | `group.are:1368` |
| `FRENZY` | -1 | `group.are:1381` |
| `CALM` | -1 | `group.are:1392` |
| `HASTE` | -1 | `group.are:1404` |
| `SLOW` | -1 | `group.are:1414` |
| `PLAGUE` | -1 | `group.are:1424` |
| `CREATE ROSE` | -1 | `group.are:1433` |
| `PROTECTION GOOD` | -1 | `group.are:1440` |
| `GIANT STRENGTH` | 0 | `group.are:1449` |
| `CHAIN LIGHTNING` | -1 | `group.are:1455` |
| `SCAN` | -1 | `group.are:1466` |
| `MASS` | -1 | `group.are:1482` |
| `FLOATING DISC` | -1 | `group.are:1490` |
| `FIREPROOF` | -1 | `group.are:1502` |

## Topics in full

### `DETECT GOOD`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:1296`.

Syntax: cast 'detect good'

This spell enables the caster to detect good characters, which will
reveal a characteristic golden aura.

### `DISPEL GOOD`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:1303`.

Syntax: cast 'dispel good' <victim>

This spell invokes the wrath of Belan on a good victim. It can be very
dangerous for casters who are pure of heart.

### `RECHARGE`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:1310`.

Syntax: cast 'recharge' <item>

The recharge spell is used to restore energy to depleted wands and staves.
Fully exhausted items cannot be recharged, and the difficulty of the spell
is proportional to the number of charges used.  Magic items can only be
recharged one time successfully.

### `DEMONFIRE`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:1319`.

Syntax: cast 'demonfire' <target>

Demonfire is a spell of blackest evil, and as such can only be used by those
who follow the paths of darkness.  It conjures forth demonic spirits to
inflict terrible wounds on the enemies of the caster.

### `RAY OF TRUTH`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:1327`.

Syntax: cast 'ray of truth' <target>

Ray of truth opens a portal to the planes of positive energy, bringing forth
a beam of light of sufficient purity to harm or or annihilate the servants
of evil.  It cannot harm the pure of heart, and will turn and strike
casters who are tainted by evil.

### `PORTAL`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:1336`.

Syntax: cast 'portal' <target>

The portal spell is similar to gate, but creates a lasting one-way portal
to the target creature, instead of transporting the caster.  Portals are
entered using 'enter' or 'go' command, as in 'go portal'.  Portals cannot
be made to certain destinations, nor used to escape from gate-proof rooms.
Portal requires a special source of power to be used, unfortunately the
secret of this material component has been lost...

### `NEXUS`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:1347`.

Syntax: cast 'nexus' <target>

This spell is virtually identical to portal (see 'help portal'), with the
only difference being that while portal creates a one-way gate, a nexus
spell makes a two-sided gate.  It also lasts longer than the lower-powered
portal spell.  Both spells require an additional power source, the secret
of which has been lost...

### `HEAT METAL`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:1357`.

Syntax: cast 'heat metal' <target>

Heat metal is a powerful clerical attack spell, with effects that vary
according to the armor of the victim.  It heats up the metal equipment
(assumed to be all weapons and armor at this point in time) on the target,
causing him or her to drop them if possible, taking serious burns in the
process (possibly fatal if the equipment is too heavy to remove easily).
This spell does no damage to creatures who are immune to fire.

### `HOLY WORD`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:1368`.

Syntax: cast 'holy word'

Holy word involves the invocation of the full power of a cleric's god, with
disasterous effects upon the enemies of the priest coupled with powerful
blessings on the priest's allies.  All creatures of like alignment in the
room are blessed and filled with righteous divine wrath, while those of
opposite morals (or both good and evil in the case of neutral priests)
are struck down by holy (or unholy might) and cursed.  The cleric suffers
greatly from the strain of this spell, being left unable to move and
drained of vitality.  Experience loss is no longer associated with the spell.

### `FRENZY`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:1381`.

Syntax: cast 'frenzy' <target>

The frenzy spell fills the target with righteous fury, greatly increasing
his or her attack skill and damaging capacity.  Unfortunately, this divine
wrath is coupled with a tendency to ignore threats to personal safety,
making the character easier to hit.  Frenzy provides immunity to the calm
spell (see 'help calm'), and may only be used on those of the caster's
alignment.

### `CALM`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:1392`.

Syntax: cast 'calm'

One of the most useful and often overlooked abilities of the master cleric is
the calm spell, which can put an end to all violence in a room.  Calmed
creatures will not attack of their own volition, and are at a disadvantage
in combat as long as the spell soothes their minds.  The more violence
activity there is in a room, the harder the spell, and it is all or nothing --
either all combat in the room is ended (with the exception of those who
are immune to magic) or none is.

### `HASTE`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:1404`.

Syntax: cast 'haste' <target>

The haste spell increases the speed and agility of the recipient, allowing
an extra attack (or even a backstab) in combat, and improving evasive
abilities in combat.  However, it produces a great strain on the system,
such that recuperative abilities are halved.  Haste is capable of negating
the slow spell. (see 'help slow').

### `SLOW`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:1414`.

Syntax: cast 'slow' <target>

Despite popular mythology, slow is not the opposite of haste, but is a spell
with it's own unique set of effects.  When cast on an unfortunate victim,
it slows its movements, making it easier to hit and reducing its rate
of attack.  The effect of slow also double movement costs and halve healing
rates, due to reduced metabolism.

### `PLAGUE`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:1424`.

Syntax: cast 'plague' <target>

The plague spell infests the target with a magical disease of great virulence,
sapping its strength and causing horrific suffering, possibly leading to
death.  It is a risky spell to use, as the contagion can spread like
wildfire if the victim makes it to a populated area.

### `CREATE ROSE`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:1433`.

Syntax: cast 'create rose'

A romantic spell that creates a fragrant red rose, with utterly no game
use whatsoever.

### `PROTECTION GOOD`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:1440`.

Also answers to: `PROTECTION EVIL`.

Syntax: cast 'protection evil' <target>
        cast 'protection good' <target>

The protection spells reduce damage taken from attackers of the appropriate
ethos, and improve saving throws against all forms of magic. They may not
be cast on others, and one person cannot carry both defenses at the same
time.

### `GIANT STRENGTH`

Trust: 0. Every character sees this. Source: `group.are:1449`.

Syntax: cast 'giant strength' <character>

This spell increases the strength of the target character.

### `CHAIN LIGHTNING`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:1455`.

Syntax : cast 'chain lightning' <target>

Chain lightning is a deadly spell, producing a powerful bolt of lightning
that arcs from target to target in the room, until its force is fully
expended.  Allies of the caster may be hit by this spell if they are members
of a clan, while the caster himself will not be struck unless no other
viable target remains.  Chain lightning is most effective when used on
groups of creatures.

### `SCAN`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:1466`.

Also answers to: `FARSIGHT`.

scan farsight
Syntax: scan
        scan <direction>
        cast 'farsight'

The scan command allows the user to detect movement in surrounding areas.

The farsight spell expands the caster's consciousness, allowing him or her
to see far away beings like they were in the same room.  It takes intense
concentration, often leaving the caster helpless for several minutes.
The spell may be used for a general scan that reaches a short distance in
all directions, or with a directional component to see creatures much
farther away.

### `MASS`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:1482`.

Also answers to: `HEALING`.

Syntax: cast 'mass healing'

The mass healing spell, as its name might suggest, performs a healing spell
on all players in the room.  It also throws in a refresh spell for good
measure.

### `FLOATING DISC`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:1490`.

Syntax: cast 'floating disc'

This useful spell creates a floating field of force which follows the caster
around, allowing him or her to pile treasure high with no fear of weight
penalties.  It lasts no more than twice the casters level in hours, and
usually less.  It can hold 10 pounds per level of the caster, with a
maximum of five pounds per item.  The spell requires an open float location
on the character, and the only way to remove the disc is to die or allow it
to run out of energy.

### `FIREPROOF`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:1502`.

Syntax: cast 'fireproof' <object>

The fireproof spell creates a short-lived protective aura around an object,
to protect it from the harmful effects of acid and flame.  Items protected
by this spell are not harmed by acid, fire, or the heat metal spell.
Although inexpensive to use, the spell's short duration makes it impractical
for protecting large numbers of objects.

## Related

- [Spells: harm](../player/spells-damage.md)
- [Combat skills](skills-combat.md)
- [Skill groups](groups.md)
