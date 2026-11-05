# Command Catalogue

**Status:** Reference. A quick reference for the verbs a player uses most, with a
real session behind every quotation. The handler behind any row, verb by verb, is
in [command implementations](command-implementations.md), and the table itself is
in [command dispatch](commands.md). Checked against the port on 2026-11-04.

Use this page when you want to know what a verb needs and what it says when it
refuses. Use [command dispatch](commands.md) when you want to know how the table
resolves a word, and [command implementations](command-implementations.md) when you
want the behaviour behind it.

## One real session

Everything quoted below comes from two sessions on a stock server, logged in as an
Implementor so the room number shows. ANSI colour is stripped.

```text
> stand
You are already standing.

> look
By the Temple Altar [Room 3054]
  You are by the temple altar in the northern end of the Temple of Thoth.
[..........S.] A healer is here, selling spells.

> exits
Obvious exits from room 3054:
South - Temple of Thoth (room 3001)
Up    - Head of the Rainbow Bridge (room 1215)

> say hello there
You say 'hello there'

> tell torvold hi
You tell Torvold 'hi'

> who
Visible Immortals:
[IMP Titan  Sag] Torvold the Implementor
Visible Mortals:
Players found: 1   Most on today: 1

> get sword
I see no sword here.

> wear vest
You stop using laerkai might.
You wear a sub issue vest on your torso.

> remove vest
You stop using a sub issue vest.

> put map pack
You put a map of Eastern Thera in a survival pack.

> get map pack
You get a map of Eastern Thera from a survival pack.

> drop map
You drop a map of Eastern Thera.

> get map
You get a map of Eastern Thera.

> practice
acid blast          87%  armor               75%  bless               75%
mace               100%  parry               78%  recall              75%
You have 219 practice sessions left.

> cast armor
You lost your concentration.

> help practice
PRACTICE
Syntax: PRACTICE

> kill healer
the healer is unaffected by your pound!
You parry the healer's attack.
The healer: [**********]
You: [*         ]

> flee
Temple of Thoth [Room 3001]
  You are in the southern end of the temple hall in the Temple of Thoth.
You flee from combat!
You lost 10 exp.

> hello
Huh?
```

Four details a reader can take from that:

- `say` and `tell` with no argument refuse rather than broadcast: `Say what?` and
  `Tell whom what?`.
- An unknown word answers `Huh?`, and a word that prefixes several rows takes the
  first match in table order, which is why `hi` reaches `hit` and answers
  `Kill whom?` rather than running a social.
- A wear that lands on an occupied slot swaps the old piece into the pack first,
  which is the `You stop using ...` line.
- `flee` prints the destination room before `You flee from combat!`, so the
  player sees where the escape landed and what it cost.

## Movement

| Verb | Syntax | Needs | Refuses with |
| --- | --- | --- | --- |
| `look` | `look [target]` | nothing | `You do not see that here.` for an absent target |
| `exits` | `exits` | nothing | nothing; an immortal also sees the room number |
| direction | `north`, `south`, `east`, `west`, `up`, `down` | standing, the movement points, an open door | `Alas, you cannot go that way.`, `The door is closed.`, `You are too exhausted.` |
| `stand` | `stand [furniture]` | nothing | `You are already standing.` |

## Communication

| Verb | Syntax | Needs | Refuses with |
| --- | --- | --- | --- |
| `say` | `say <text>` | text | `Say what?` |
| `tell` | `tell <player> <text>` | a player anywhere in the world, text | `Tell whom what?`, `They aren't here.` |
| `who` | `who [filters]` | nothing | nothing; filters cover level, class, race, clan, immortals |
| `help` | `help [topic]` | nothing | `No help on that word.` |

## Character information

| Verb | Syntax | Needs | Shows |
| --- | --- | --- | --- |
| `score` | `score` | nothing | title, level and age, race, sex, class, vitals, practices, carry, attributes, purse, experience, position, armour, hit and damage rolls, alignment |
| `inventory` | `inventory` | nothing | every carried object, with a status bracket and an instance level |
| `equipment` | `equipment` | nothing | the worn sheet in `where_order`, or `Nothing.` |
| `time` | `time` | nothing | the game clock, the boot time, and the system time |
| `weather` | `weather` | outdoors | `You can't see the weather indoors.` under a roof |

## Objects

| Verb | Syntax | Needs | Refuses with |
| --- | --- | --- | --- |
| `get` | `get <obj> [container]`, `get all`, `get all.<obj>`, `get <obj> from <container>` | the object in the room or container, carry capacity, loot rights | `I see no <obj> here.`, `You can't carry that much weight.`, `Don't be so greedy!` for a pit |
| `drop` | `drop <obj>`, `drop all`, `drop <n> coins` | the object carried | `You do not have that item.`, `You can't drop that.` |
| `put` | `put <obj> <container>` | a container that takes it | `They aren't here.`, the four pouch rules |
| `wear` | `wear <obj>`, `wear all` | a free slot, the level, the hands | `You can't wear that.`, `Your hands are tied up.` |
| `wield` | `wield <weapon>` | weapon skill, a free weapon hand | `You do not have that weapon.` |
| `remove` | `remove <obj>`, `remove all` | the object worn | `You aren't wearing that.` |

## Combat

| Verb | Syntax | Needs | Refuses with |
| --- | --- | --- | --- |
| `kill` | `kill <target>` | a target in the room that `is_safe` allows | `Kill whom?`, `They aren't here.`, `You must MURDER a player.` |
| `flee` | `flee` | a fight and an open exit | `You aren't fighting anyone.`, `PANIC!  You couldn't escape!` |
| `consider` | `consider <target>` | a visible target | `Consider whom?` |
| `wimpy` | `wimpy [percent]` | nothing | `Your courage exceeds your wisdom.` under zero |
| `cast` | `cast '<spell>' [target]` | the spell learned, the mana, concentration | `Cast which what where?`, `You don't have enough mana.`, `You lost your concentration.` |

## Progression and configuration

| Verb | Syntax | Needs | Notes |
| --- | --- | --- | --- |
| `practice` | `practice [skill]` | a trainer in the room, a session, being awake | a sleeping character reads `In your dreams, or what?` |
| `train` | `train [attribute]` | a trainer, a session | lists what is still below the race ceiling |
| `gain` | `gain <group>`, `gain convert`, `gain study`, `gain points` | a trainer carrying `ACT_GAIN` | spells cannot be bought singly |
| `save` | `save` | nothing | costs four rounds of lag |
| `quit` | `quit` | no fight, no near-death state | queues a save; its lag is set but nothing reads it yet |
| `help` | `help [topic]` | nothing | pages its entry |

## Why `hi` answered a kill prompt

Command resolution tests the first character, then the prefix, in table order. `hi`
matches `hit`, which is a row that shares the `kill` handler, so the line reaches
`do_kill` with an empty argument and answers `Kill whom?`. The full matching rules
are in [command dispatch](commands.md#4-matching-algorithm).

## Related

- [Command dispatch](commands.md): the pipeline, the table, and the gating rules.
- [Command implementations](command-implementations.md): what each handler does, in the order it refuses things.
- [Play and display](../systems/play-and-display.md): how a line is rewritten before it is matched.
- [Quickstart](../quickstart.md): the same verbs in a first session.
