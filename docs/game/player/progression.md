# Progression and Training

**Status:** Reference. The `help` topics the server prints for a player
gaining levels, learning skills, and spending practice. Reproduced from the
loaded help data by `tools/generate_help_docs.py` and checked against it on
2026-11-05.

Experience, the two training verbs, quests, and the creation-time leftovers a
player can still change: `outfit`, `restring`, and `gain`.

`help skills` lists what your class can cast and at what level.

## Topics

| Topic | Trust | Source |
| --- | --- | --- |
| `EXPERIENCE` | 0 | `help.are:190` |
| `PRACTICE` | 0 | `help.are:1052` |
| `TRAIN` | 0 | `help.are:1069` |
| `QUEST` | 0 | `help.are:1203` |
| `PACK` | -1 | `help.are:1606` |
| `GAIN` | -1 | `rot.are:451` |
| `RESTRING` | -1 | `rot.are:466` |
| `SKILLS` | 0 | `rot.are:514` |
| `OUTFIT` | 0 | `rot.are:522` |

## Topics in full

### `EXPERIENCE`

Trust: 0. Every character sees this. Source: `help.are:190`.

Also answers to: `LEVEL`, `XP`.

Your character advances in power by gaining experience.  You need a set
amount of experience points for each level based on your creation points.

You gain experience by:

    being part of a group that kills a monster

You lose experience by:

    fleeing from combat
    recalling out of combat
    being the target of certain spells
    dying

The experience you get from a kill depends on several things: how many players
are in your group; your level versus the level of the monster; your alignment
versus the monster's alignment; how many of this monster have been killed
lately; and some random variation.

### `PRACTICE`

Trust: 0. Every character sees this. Source: `help.are:1052`.

Syntax: PRACTICE
Syntax: PRACTICE <skill|spell>

PRACTICE without an argument tells you your current ability level in all
the skills and spells available to you.  You can check this anywhere.

PRACTICE with an argument practice that skill or spell.  Your learning
percentage varies from 0% (unlearned) to a some maximum between 80% and 100%,
depending on your class.  You must be at a guild master to practice.

The higher your intelligence, the more you will learn at each practice
session.  The higher your wisdom, the more practice sessions you will
have each time you gain a level.  Unused sessions are saved until you
do use them.

### `TRAIN`

Trust: 0. Every character sees this. Source: `help.are:1069`.

Syntax: train <str int wis dex con hp mana>

TRAIN increases one of your attributes.  When you start the game, your
character has standard attributes based on your class, and several
initial training sessions.  You can increase your attributes by
using these sessions at a trainer (there are several in town).

It takes one training session to improve an attribute, or to increase
mana or hp by 10.  You receive one session per level.

The best attributes to train first are WIS and CON.  WIS gives you more
practice when you gain a level.  CON gives you more hit points.
In the long run, your character will be most powerful if you train
WIS and CON both to 18 before practising or training anything else.

### `QUEST`

Trust: 0. Every character sees this. Source: `help.are:1203`.

Syntax: quest          Turns your quest flag on.
        quest <on|off> Imms only, turns global quest flag on/off.

The quest flag identifies players participating in a quest.  It also
protects the player during a quest, by making them non-pkill.

The quest flag can only be set when the global quest flag is on, and
can not be turned off until you either quit and relog, or the quest has
been completed.  Upon the completion of the quest, the flag will be
turned off automatically when the global quest flag is removed.

When the global quest flag is on, a message will be displayed at the
bottom of the 'who' list.

### `PACK`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `help.are:1606`.

Syntax: pack <character>

Pack is used to equip a newbie with a survival pack.

### `GAIN`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `rot.are:451`.

The gain command is used to learn new skills, once the proper trainer has
been found. (Check New Thalos) The following options can be used with gain:

gain list:    list all groups and skills that can be learned
gain points:  lower your creation points by 1 (costs two sessions)
gain <name>:  add a skill or skill group, at the listed cost
gain convert: turns 6 practices into one training session
gain study:   turns 1 training session into 6 practices

Gain uses training sessions, not practices. (see 'help train')
Gained skills and groups do NOT increase your experience per level or total
number of creation points.

### `RESTRING`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `rot.are:466`.

Syntax: restring obj <string>

The restring command is used to change the name of an object in your
inventory.  Only specific trainers have the ability to restring an object
for you (Check New Thalos), and charge you 8 quest points per item.

Restringing an object will only change the short name of the object, not
the long description or keywords associated with that object, so you will
still have to use the original keywords to use a restrung object.

For example:
    Object to be restrung is 'an imperial sword',

       > restring sword a battle axe

    This will now show up as 'a battle axe' in your inventory, and will use
    this string in actions:  '<char> wields a battle axe' or '<char> gets a
    battle axe'.

    Because the keywords of the object are not changed, to wield or
    manipulate this object, you will still need to use 'sword' or 'imperial',
    ie:  get sword     wield sword

### `SKILLS`

Trust: 0. Every character sees this. Source: `rot.are:514`.

Also answers to: `SPELLS`.

The skills and spells commands are used to display your character's list
of available skills (or spells, as the case may be).  They are listed in
order of level, with mana cost (for spells) or percentage (for skills)
listed where applicable.

### `OUTFIT`

Trust: 0. Every character sees this. Source: `rot.are:522`.

The outfit command, usable by levels 9 and below, equips your character with
a new set of sub issue gear (banner, weapon, helmet, shield, and vest),
courtesy of the Mayor's warehouses.  Only empty equipment slots are affected.

## Related

- [Progression systems](../../systems/progression.md)
- [Skill groups](../creation/groups.md)
- [Economy](economy.md)
