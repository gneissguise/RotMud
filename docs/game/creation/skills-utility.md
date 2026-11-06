# General Skills

**Status:** Reference. The `help` topics the server prints for a player using
a skill that is not a weapon or a spell. Reproduced from the loaded help data
by `tools/generate_help_docs.py` and checked against it on 2026-11-05.

The skills that read, repair, steal, hide, or make a character learn faster.
`wands`, `staves`, and `scrolls` are the three item skills, and a character
without them fails at the item verbs.

## Topics

| Topic | Trust | Source |
| --- | --- | --- |
| `WANDS` | -1 | `group.are:513` |
| `FAST HEALING` | -1 | `group.are:1237` |
| `LORE` | -1 | `group.are:1245` |
| `HAGGLE` | -1 | `group.are:1254` |
| `PEEK` | 0 | `group.are:1263` |
| `PICK` | -1 | `group.are:1274` |
| `MEDITATION` | -1 | `group.are:1281` |
| `STEAL` | -1 | `group.are:1288` |
| `ALIAS` | -1 | `group.are:1512` |

## Topics in full

### `WANDS`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:513`.

Also answers to: `STAVES`, `SCROLLS`.

Magical items require training to use properly.  If your character lacks the
necessary skill to use an item, he will fail, possibly destroying it.  The
item skills are as follows:

scrolls         The reading of magical scrolls and books (see 'help recite')
staves          The use of staves and similar devices (see 'help brandish')
wands           The use of wands and similar items (see 'help zap')

### `FAST HEALING`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:1237`.

The fast healing skill improves wound healing rates, whether walking, resting,
or sleeping. It represents knowledge of healing herbs or just general
toughness and stamina.  Fast healing is checked every tick, and it is
possible for it to fail.  All class may learn this skill, but mages find it
very difficult to master, due to their bookish lifestyle.

### `LORE`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:1245`.

Lore is a general skill, consisting of knowledge of myths and legends. Use
of the lore skill gives a chance of obtaining information on an object,
concerning its power and uses.  It also may occasionally increase the value
of an object, because more will be known about its worth.  All classes may
learn lore, although thieves are best at it, and warriors find it very hard
to use.

### `HAGGLE`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:1254`.

Also answers to: `HAGGLING`.

Haggling is an indispensable skill to the trader.  It allows a character to
match wits with a merchant, seeking to get a better price for merchandise,
or to buy at the lowest possible cost.  Unfortunately, most merchants are
already very skilled at haggling, so the untrainined adventurer had best
guard his treasure closely.  Thieves are natural masters at haggling,
although other classes may learn it as well.

### `PEEK`

Trust: 0. Every character sees this. Source: `group.are:1263`.

Peek is both a skill and a command.

The peek skill is useful for seeing what a player or monster is carrying,
the better to use the steal command with.

Syntax: peek <char>
This will attempt to peek at a characters inventory, you may also make
this automatic during a: look <char>  by turning on AUTOPEEK.

### `PICK`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:1274`.

Also answers to: `PICK LOCK`.

Lock picking is one of the prime skills of thieves, allowing them to gain
access to many secured areas.  Lock picking chances are improved by
intelligence, and hindered by the difficulty of the lock. Other classes may
learn to pick locks, but they will never find it easy.

### `MEDITATION`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:1281`.

This skill is similar to fast healing, but relies on the concentration and
mantras to increase mana recovery when the character is sleeping or resting.
Thieves and warriors, with their troubled minds and violent attitudes, have
much trouble learning to meditate.

### `STEAL`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:1288`.

Theft is the defining skill of the thief, and is only available to that class.
It allows items to be stolen from the inventory of monsters and characters,
and even from shops!  But beware, shop keepers gaurd their merchandise
carefully, and attempting to steal from a character earns you a THIEF flag
if you are caught (making you free game for killing).

### `ALIAS`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:1512`.

Also answers to: `UNALIAS`.

Syntax: alias
        alias <word>
        alias <word> <substitution>
        unalias <word>

The alias command allows limited shortening of command names.  At this time,
aliases cannot call other aliases, and cannot generate more than one command.
Alias by itself lists your current aliases, Alias <word> lists the alias with
that name (if such exist), and alias with both a word and and argument
produces a new alias.  You cannot alias either alias or unalias to a new
command.  Examples of use:

alias gc get all corpse --> typing gc will equal typing 'get all corpse'
alias ff cast 'fireball' --> ff orc will equal 'cast 'fireball' orc'

Only the first word on the line will be subsituted at this time.

## Related

- [Objects and equipment](../player/objects.md)
- [Combat skills](skills-combat.md)
- [Preferences](../player/preferences.md)
