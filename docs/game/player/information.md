# Information and Status

**Status:** Reference. The `help` topics the server prints for a player asking
the game about the world or about themselves. Reproduced from the loaded help
data by `tools/generate_help_docs.py` and checked against it on 2026-11-05.

The read-only verbs: who is on, where they are, what your score says, what the
clock is doing. Nothing on this page changes state.

`help score` is worth reading first, because half the numbers a new player
sees come from it.

## Topics

| Topic | Trust | Source |
| --- | --- | --- |
| `ALIGN` | -1 | `help.are:105` |
| `SUMMARY` | -1 | `help.are:133` |
| `TICK` | 0 | `help.are:393` |
| `!` | 0 | `help.are:409` |
| `FINGER` | 0 | `help.are:499` |
| `AREAS` | 0 | `help.are:733` |
| `WHO` | -1 | `help.are:757` |
| `WHOIS` | -1 | `help.are:783` |
| `WHERE` | 0 | `help.are:789` |
| `HELP` | 0 | `help.are:800` |
| `MAP` | -1 | `rot.are:154` |
| `COUNT` | -1 | `rot.are:578` |
| `AFFECTS` | -1 | `rot.are:596` |
| `STORY` | 0 | `game-help.are:3` |

## Topics in full

### `ALIGN`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `help.are:105`.

Also answers to: `ALIGNMENT`.

Alignment is an expression of your attitudes on life and how you react
to situations. There's good, neutral, and evil alignment. Your alignment
is affected by the alignment of the foes you kill; kill an evil monster
and your alignment shifts towards good, kill a good one, and you head
towards the dark side of things.

Alignment is expressed in numbers from 1000 (pure good) to -1000 (pure evil),
with 0 being true neutral. Most creatures are neither wholly evil nor wholly
good and have alignment scores between 500 and -500. You can check your
alignment by typing SCORE. Spells such as DETECT GOOD, DETECT EVIL, and KNOW
ALIGNMENT will show you the alignment of others.

Alignment affects what equipment you may wear, weapons you may use, how
creatures react to you, experience gained, and, in some cases, what exits
you see.  The Temple of Thoth houses recall for good and high-neutral aligned
characters.  The Temple of Belan is home to those of evil and low-neutral
alignment.  Equipment that is not suited to your alignment will be "zapped"
off of you when you try to wear it. If you are of good alignment, on occasion,
Thoth will protect you from harm in battle (usually from teleport spells),
but Belan, being evil, leaves his followers to fend for themselves.

Should you wish to change your alignment in some way other than fighting
oppositely-aligned foes, you will pay dearly.  Go to the church in Midgaard
near Clan Road and either REPENT ALIGN or CURSE ALIGN at the appropriate
priest for the alignment you wish to become.

### `SUMMARY`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `help.are:133`.

MOVEMENT                            GROUP
north south east west up down       follow group gtell split
exits recall
sleep wake rest stand

OBJECTS                             INFORMATION / COMMUNICATION
get put drop give sacrifice         help credits commands areas
wear wield hold                     report score time weather where who
recite quaff zap brandish           description password title
lock unlock open close pick         bug idea typo
inventory equipment look compare    gossip cgossip say shout tell yell
eat drink fill                      emote pose
list buy sell value                 note

COMBAT                              OTHER
kill flee kick rescue disarm        ! save quit
backstab cast wimpy mock                practice train

For more help, type 'help <topic>' for any command, skill, or spell.
Also help on: DAMAGE DEATH EXPERIENCE NEWS STORY TICK WIZLIST

### `TICK`

Trust: 0. Every character sees this. Source: `help.are:393`.

Many of the game actions are based upon interval timers, including combat,
most autonomous monster actions, hp/mana/move regeneration, spell duration,
weather, and area resetting.

Of these timers, the hp/mana/move regeneration timer is popularly called the
'tick'.  Ticks on this mud average 30 seconds of real time, but the actual
amount varies randomly from 15 seconds to 45 seconds.

Area resetting happens roughly every 3 minutes if no one is in the area; less
often (15 minutes) if some one is.  Also note that objects lying on the ground
will not be regenerated if anyone is in the area when it resets.

### `!`

Trust: 0. Every character sees this. Source: `help.are:409`.

Syntax: !

! repeats the last command you typed.

### `FINGER`

Trust: 0. Every character sees this. Source: `help.are:499`.

Syntax: finger <name>
The finger command will tell you the last time a player logged off
the system.  The entered name must match the players name completely,
and cannot be abbreviated.

### `AREAS`

Trust: 0. Every character sees this. Source: `help.are:733`.

Also answers to: `COMMANDS`, `REPORT`, `SCORE`, `TIME`.

Syntax: areas
Syntax: commands
Syntax: report
Syntax: score
Syntax: time
Syntax: weather

AREAS shows you a list of areas in the game.

COMMANDS shows you all the commands in the game.

REPORT shows your current statistics to you and also announces them to other
players in the room.  SCORE shows much more detailed statistics to you only.
Your ability scores are shown as true value(current value), so for example
Str: 15(23) means you have a 15 strength from training, but a 23 strength
from other factors (spells or items).

TIME shows the game time, as well as the time the mud was last started,
and the current local time for the host computer.

WEATHER shows the current game weather.

### `WHO`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `help.are:757`.

Syntax: who
Syntax: who <level-range>
Syntax: who <class or race>
Syntax: who <clan name>
Syntax: who <class or race> <level-range> <clan name>

WHO shows the people currently in the game.  Some people may choose to
remain unseen and won't appear on the WHO

WHO without any arguments shows all of the (visible) people currently playing.

With arguments, WHO can show players of certain classes or levels.
For example:

who 10          lists all players of level 10 or above
who 15 20       lists all players between level 15 and 20
who cleric      lists all clerics playing
who immortal    lists all immortals playing
who cleric 1 5  lists all clerics between levels 1 and 5
who elf cleric  lists all elven clerics
who demise e m  lists all elven mages in Demise (hi Alander!)

Classes and races may be abbreviated.

### `WHOIS`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `help.are:783`.

Syntax: whois <name>
The whois command identifies any user who matches the name given. For
example, 'whois a' shows all characters whose name begins with A.

### `WHERE`

Trust: 0. Every character sees this. Source: `help.are:789`.

Syntax: where
Syntax: where <character>

WHERE without an argument tells you the location of visible players in the same
area as you are.

WHERE with an argument tells you the location of one character with that name
within your area, including monsters.

### `HELP`

Trust: 0. Every character sees this. Source: `help.are:800`.

Syntax: help
Syntax: help <keyword>

HELP without any arguments shows a one-page command summary.

HELP <keyword> shows a page of help on that keyword.  The keywords include
all the commands, spells, and skills listed in the game.

### `MAP`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `rot.are:154`.

Also answers to: `MAPS`.

Thanks to Ezra for drawing the originals of several maps on ROM.

### `COUNT`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `rot.are:578`.

The count command displays the number of people (that you can see) logged
into the mud.  It also displays the highest number observed that day, if
it is higher.

### `AFFECTS`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `rot.are:596`.

Also answers to: `AFFECT`.

This command is used to show all the spells affecting your character. At
low levels, only the spell name will be displayed, at higher levels the
effects and duration of the spell will also be shown.  Spell effects
are no longer shown on score (this can be changed by using 'show' command).

### `STORY`

Trust: 0. Every character sees this. Source: `game-help.are:3`.

Also answers to: `LORE`, `HISTORY`.

Syntax: story

RotMud is a port of RoT 1.4, the Realms of Thoth codebase, which descends
from ROM 2.4, Merc 2.1, and the original DikuMud.

The world around you is the area set that ships with that source, and the
port reads those files without changing them, so a room reads the way it read
when the source was last released.

There is no single plot to follow. The story is the one you make: who you
follow, which clan you join, and what you leave behind.

See also: MAP, AREAS, RULES, CLAN, CREDITS

## Related

- [Combat](combat.md)
- [Movement](movement.md)
- [Keyword index](../appendix/topic-index.md)
