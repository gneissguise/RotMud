# Classes

**Status:** Reference. The `help` topics the server prints for a new character
choosing a class. Reproduced from the loaded help data by
`tools/generate_help_docs.py` and checked against it on 2026-11-05.

The fourteen classes, the basic skills every character starts with, and the
`class` verb that lists what a class may learn.

## Topics

| Topic | Trust | Source |
| --- | --- | --- |
| `CLASS` | -1 | `group.are:566` |
| `BASICS` | -1 | `group.are:578` |
| `MAGE` | -1 | `group.are:592` |
| `CLERIC` | -1 | `group.are:621` |
| `THIEF` | -1 | `group.are:651` |
| `WARRIOR` | -1 | `group.are:676` |
| `RANGER` | -1 | `group.are:696` |
| `DRUID` | -1 | `group.are:721` |
| `VAMPIRE` | -1 | `group.are:747` |
| `WIZARD` | -1 | `group.are:775` |
| `PRIEST` | -1 | `group.are:779` |
| `MERCENARY` | -1 | `group.are:783` |
| `GLADIATOR` | -1 | `group.are:787` |
| `STRIDER` | -1 | `group.are:791` |
| `SAGE` | -1 | `group.are:795` |
| `LICH` | -1 | `group.are:799` |

## Topics in full

### `CLASS`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:566`.

Syntax:  class
         class all
         class <group>

Typing class by itself will list all spell groups that you currently have.
The [class all] format will list all groups that are available to your
particular class.  The [class <group>] method will list all of the spells
available to your class within that group, along with the level at which
you recieve the spell.

### `BASICS`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:578`.

Also answers to: `ROT BASICS`.

The basic skills:

Every character starts with two skill groups, one for their class and a default
set that all characters receive.  The default skills are:

recall          essential escape skill (see help recall)
scrolls         reading of scrolls and other magical volumes
staves          use of magical staves
wands           use of magical wands

for class defaults, check the classes themselves.

### `MAGE`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:592`.

Also answers to: `MAGIC-USER`, `MAGE BASICS`, `MAGE DEFAULT`.

Mages specialize in the casting of spells, offensive ones in particular.
Mages have the highest-powered magic of any class, and are the only classes
able to use the draconian and enchanting spell groups.  They are also very
skilled at the use of magical items, though their combat skills are the
weakest of any class.

All mages have the power to levitate a shield in front of them, freeing
both hands for weapons.

All mages begin with skill in the dagger. Any other weapon skills must be
purchased, at a very high rate.  The default skill selection for mages is
as follows:

skills:
lore            the lore of magical items

spell groups:
beguiling       spells that control the mind
combat          offensive magics, such as fireball and chill touch
detection       informational magics, such as detect magic and identify
enhancement     spells that maximize physical potential, such as haste
illusion        magics for concealing and deceiving
maladictions    a selection of curses fit for any witch
protective      defensive magics, ranging from armor to stone skin
transporation   spells for getting from here to there
weather         spells for conjuring and mastering the elements

### `CLERIC`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:621`.

Also answers to: `CLERIC BASICS`, `CLERIC DEFAULT`.

Clerics are the most defensively orientated of all the classes.  Most of their
spells focus on healing or defending the faithful, with their few combat spells
being far less powerful than those of mages. However, clerics are the best
class by far at healing magics, and they posess an impressive area of
protective magics, as well as fair combat prowess.

Clerics recieve the power to levitate a shield in front of them once they
reach level 50, freeing both hands for weapons.

All clerics begin with skill in the mace.  Other weapon or shield skills must
be purchased, many at a very dear cost.  The default skill selection for
clerics is as follows:

skills:
flail           the proper use of flails

spell groups:
attack          a selection of offensive magics
creation        the making of physical objects, such as food and water
curative        spells that cure the sick and feeble of their ailments
benedictions    powerful magics that grant the blessings of the gods
detection       informational magics, such as detect magic and identify
healing         spells for treating wounds, from scratches to death blows
maladictions    an assortment of curses
protective      defensive magics, including the powerful sanctuary spell
transportation  spells for getting from here to there
weather         spells for conjuring and mastering the elements

### `THIEF`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:651`.

Also answers to: `THIEF BASICS`, `THIEF DEFAULT`.

Thieves are a marginal class. They do few things better than any other class,
but have the widest range of skills available.  Thieves are specialists at
thievery and covert actions, being capable of entering areas undetected where
more powerful adventurers would fear to tread.  They are better fighters than
clerics, but lack the wide weapon selection of warriors.

All thieves begin with the dagger combat skill, and are learned in steal as
well.  Any other weapon skills must be purchased, unless the default selection
is chosen.  This default skill package includes:

skills:
mace            the use of maces and other blunt weapons
sword           swordplay and fencing
backstab        the art of hitting your opponent by surprise
disarm          used to deprive your opponent of his weapon
dodge           the best way to take a punch is not to be there
second attack   with training, the skilled thief can hit twice as fast
trip            a good way to introduce an opponent to the floor
hide            the art of remaining undetected in a room
peek            used to look into a person's belongings
pick lock       a useful skill for breaking and entering
sneak           with this skill, a thief can walk into a room undetected

### `WARRIOR`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:676`.

Also answers to: `WARRIOR BASICS`, `WARRIOR DEFAULT`.

Warriors live for combat and the thrill of battle. They are the best fighters
of all the classes, but lack the subtle skills of thieves and the magical
talents of mages and priests.  Warriors are best for those who don't mind
taking the direct approach, even when another method might be called for.

Warriors begin with skill in the sword, and gain a second attack in combat.
Other weapon skills may be purchased cheaply, or gained in the default skill
package, which includes the following:

skills:
weaponsmaster   this group provides knowledge of all weapon types
shield block    the art of parrying with a shield
bash            a forceful rush with the body, designed to flatten your foes
enhanced damage this skill multiplies your damage in battle
parry           the art of parrying with weapons
rescue          allows you to take the blows aimed for a companion
third attack    allows the skilled warrior to land three blows in one round

### `RANGER`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:696`.

Also answers to: `RANGER BASICS`, `RANGER DEFAULT`.

Rangers are travelling warrior-druids, usually solitary and aloof.  They
are often the protectors of those far from home, travellers who are lost,
or even bounty hunters who track criminals in order to bring them to
justice or just to make a buck.  They are sometimes used as scouts for
armies, and sometimes make up their own force in times of war.

Rangers don't have the pure combat effectiveness of warriors, and lack
the total control of druidic magic that druids possess, but the combination
of those disciplines makes them a class to be reckoned with.

skills:
backstab        the art of hitting your opponent by surprise
enhanced damage this skill multiplies your damage in battle
parry           the art of parrying with weapons
shield block    the art of parrying with a shield
weaponsmaster   this group provides knowledge of all weapon types

spell groups:
curative        spells that cure the sick and feeble of their ailments
healing         spells for treating wounds, from scratches to death blows
transportation  spells for getting from here to there
weather         spells for conjuring and mastering the elements

### `DRUID`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:721`.

Also answers to: `DRUID BASICS`, `DRUID DEFAULT`.

Druids are the protectors of nature.  Some spend their lives in forests,
others in deserts, and some still in seas or mountainous regions.  Where
a druid can be closer to nature and life than to the constructs of mortals,
that druid can be happy.

They control a very powerful blend of magic, potent healing spells with
devastating combat spells, but they don't have transportation spells, as
druids are not wont to travel.  They aren't always well suited for it.

skills:
lore            the lore of magical items
second attack   with training, the skilled druid can hit twice as fast
shield block    the art of parrying with a shield
sneak           with this skill, a druid can walk into a room undetected

spell groups:
attack          a selection of offensive magics
benedictions    powerful magics that grant the blessings of the gods
creation        the making of physical objects, such as food and water
curative        spells that cure the sick and feeble of their ailments
healing         spells for treating wounds, from scratches to death blows
protective      defensive magics, including the powerful sanctuary spell
weather         spells for conjuring and mastering the elements

### `VAMPIRE`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:747`.

Also answers to: `VAMPIRE BASICS`, `VAMPIRE DEFAULT`.

Vampires are killers.  They aren't truly alive in the sense that most
mortals are, but are rather undead, not really subject to whithering of
old age or the fading of the mind that those who are truly alive find
themselves subject to.  As a result vampires are long lived, and almost
all of them eventually go insane.  They are very much like thieves, but
possess very potent powers of magic.

Vampires are not really a class in the traditional since, as many don't
choose to be what they are, and their powers are not the result of education
and training, but of undead nature.

skills:
backstab        the art of hitting your opponent by surprise
disarm          used to deprive your opponent of his weapon
dodge           the best way to take a punch is not to be there
shield block    the art of parrying with a shield
sneak           with this skill, a vampire can walk into a room undetected

spell groups:
beguiling       spells that control the mind
detection       informational magics, such as detect magic and identify
enhancement     spells that maximize physical potential, such as haste
illusion        magics for concealing and deceiving
maladictions    a selection of curses fit for any witch
transportation  spells for getting from here to there

### `WIZARD`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:775`.

Also answers to: `WIZARD BASICS`, `WIZARD DEFAULT`.

There is not yet a help file for this class.

### `PRIEST`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:779`.

Also answers to: `PRIEST BASICS`, `PRIEST DEFAULT`.

There is not yet a help file for this class.

### `MERCENARY`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:783`.

Also answers to: `MERCENARY BASICS`, `MERCENARY DEFAULT`.

There is not yet a help file for this class.

### `GLADIATOR`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:787`.

Also answers to: `GLADIATOR BASICS`, `GLADIATOR DEFAULT`.

There is not yet a help file for this class.

### `STRIDER`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:791`.

Also answers to: `STRIDER BASICS`, `STRIDER DEFAULT`.

There is not yet a help file for this class.

### `SAGE`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:795`.

Also answers to: `SAGE BASICS`, `SAGE DEFAULT`.

There is not yet a help file for this class.

### `LICH`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:799`.

Also answers to: `LICH BASICS`, `LICH DEFAULT`.

There is not yet a help file for this class.

## Related

- [Races](races.md)
- [Skill groups](groups.md)
- [Progression systems](../../systems/progression.md)
