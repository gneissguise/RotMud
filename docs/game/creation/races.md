# Races

**Status:** Reference. The `help` topics the server prints for a new character
choosing a race, and a player reading about one. Reproduced from the loaded
help data by `tools/generate_help_docs.py` and checked against it on
2026-11-05.

The nineteen playable races, the one page of race rules, and the practice room
note.

Each race row states its stat maximums, its experience multiplier, and the
skills it grants for free. `RaceTable` in the port carries the same numbers.

## Topics

| Topic | Trust | Source |
| --- | --- | --- |
| `RACE HELP` | -1 | `group.are:3` |
| `ROOMS` | -1 | `group.are:25` |
| `DWARF` | -1 | `group.are:280` |
| `ELF` | -1 | `group.are:292` |
| `HUMAN` | -1 | `group.are:305` |
| `GIANT` | -1 | `group.are:313` |
| `PIXIE` | -1 | `group.are:326` |
| `HALFLING` | -1 | `group.are:340` |
| `HALFORC` | -1 | `group.are:353` |
| `GOBLIN` | -1 | `group.are:367` |
| `HALFELF` | -1 | `group.are:383` |
| `AVIAN` | -1 | `group.are:400` |
| `GNOME` | -1 | `group.are:420` |
| `DRACONIAN` | -1 | `group.are:436` |
| `CENTAUR` | -1 | `group.are:452` |
| `GNOLL` | -1 | `group.are:459` |
| `HEUCUVA` | -1 | `group.are:467` |
| `KENKU` | -1 | `group.are:474` |
| `MINOTAUR` | -1 | `group.are:484` |
| `SATYR` | -1 | `group.are:494` |
| `TITAN` | -1 | `group.are:505` |

## Topics in full

### `RACE HELP`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:3`.

Also answers to: `RACE`, `RACES`.

ROT has the following races for player characters:
  Human      the standard race
  Dwarf      good warriors and clerics, cost 8 creation points
  Elf        good thieves and mages, cost 5 creation points
  Giant      huge, tough warriors, cost 6 creation points
  Pixie      good mages and druids, cost 6 creation points
  Halfling   very adept thieves and mages, cost 5 creation points
  HalfOrc    good warriors, cost 6 creation points
  Goblin     good thieves and vampires, cost 5 creation points
  HalfElf    good rangers or druids, cost 2 creation points
  Avian      good druids or clerics, cost 5 creation points
  Gnome      natural mages, cost 4 creation points
  Draconian  good mages and warriors, cost 11 creation points

Different races have different starting statistics, and also different
stat maximums for magic items and training.

Creation points increase the amount of experience it takes to gain a level.
For more information, see the help files for each race (i.e. 'help dwarf')

### `ROOMS`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:25`.

Clan Room may be bought using cubic zirconiums, see 'help prices'
for a list of the prices.  Only one clan room within an organization
may be set as a healing room. The price quoted for the mana/heal option
will set BOTH up to 200%, which is the max.
Likewise, a clan may only have 1 healer, who will be reset into the main
clan room.

Healers are the same FOR ALL CLANS, so DO NOT ask that
your healers prices be lowered, or that it give out free spells to
higher level players!

No clan may have thier own donation pit, so do not even bother asking
for one.

Clans may not have thier own money-changers, guildmasters, fountains,
money-machines, mana-trees, specialized potions, etc...

Only clan leaders may make a request for additional rooms, etc...
What we need from you when you request a clan item:
    Mobiles:
            Job of the Mobile (healer/store keeper/practice dummy/etc.)
            Name of the mobile
            Description of the mobile
    Rooms:
            Name of room
            A full description of the room

Clans with a large number of rooms will be given consideration for having
more than one entrance to thier area in different areas of the realms.

Any mail not following the guidlines above will be tossed in the trash.

### `DWARF`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:280`.

Also answers to: `DWARVES`.

Dwarves are short, stocky demi-humans, known for foul temper and great
stamina.  Dwarves have high strength and constitution, but poor dexterity.
They are not as smart as humans, but are usually wiser due to their long
lifespans.  Dwarves make excellent fighters and priests, but are very poor
mages or thieves.

Dwarves are very resistant to poison and disease, but cannot swim, and so
are very vulnerable to drowning.  They recieve the berserk skill for free
(if warriors), and can see in the dark with infravision.

### `ELF`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:292`.

Also answers to: `ELVES`.

Elves are slightly taller than humans, but have a much lighter build.  They
lack the strength and stamina of the other races, but are far more agile,
both in body and mind.  Elves are superb mages and thieves, but have at
best fair talent as warriors or priests.

Elves resist charm spells most effectively, due to their magical nature.
However, they are burned by the touch of iron, and so are barred from the
use of iron or steel in their adventuring careers.  Elves are notoriously
hard to spot, and so elven warriors and thieves recieve the sneak and hiding
automatically. They may see in the dark with infravision.

### `HUMAN`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:305`.

Also answers to: `HUMANS`, `MAN`.

Humans are the most common race in the world, and make up the majority of
adventurers. Although they have no special talents like the other races,
they are more versatile, being skilled in all four classes. Humans may
also train their primary stat higher than any other race, and are able to
gain more benefit from magical devices.

### `GIANT`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:313`.

Also answers to: `GIANTS`.

Giants are the largest of the races, ranging from 9-12 feet in height.  They
are stronger than any other race, and almost as durable as the dwarves.
They aren't too bright, however, and their huge size makes them more clumsy
than the other races.  Giants make the best warriors of any race, but are
ill-suited for any other profession.

Giants resist heat and cold with nary a mark, due to their huge mass.  However,
their slow minds make them extremely vulnerable to mental attacks.  Giants,
due to their size and stamina, receive the fast healing and bash skills for
free. (Only giant warriors recive bash).

### `PIXIE`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:326`.

Also answers to: `PIXIES`.

Pixies are very much like the elves...and share with them a vulnerability
to iron weapons.  They also share the nature-loving attitude and peaceful
demeanor, but beyond this pixies reach an extreme.  They are extremely
magical creatures which, unlike elves, fly everywhere they go.  Their
wings are fairly redundant, as they don't really use them to fly.  It's
the sheer magical nature of a pixie that gives it it's special qualities.

They are a race of very small size, and because of their inquisitive
nature and mental power, tend also to be tinkerers and sometimes
pranksters.  While a pixie may be thousands of years old, almost all
of them act like human children...

### `HALFLING`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:340`.

Also answers to: `HALFLINGS`.

Halflings are a quiet folk who like to keep to themselves, and are not
often seen filling the role of an adventurer.  They would much rather
sit complacently by a fireplace enjoying a good book, good drink, and
good conversation.  They are, however, very adept thieves, and have the
mental capabilities to be quite powerful mages.  They are about half
as tall as the average human, thus the name halfling.  Because of this
small size and the fact that most devices are built to human proportions,
halflings are masters at lockpicking, disarming traps, and jewel craft.
They also have very easy access to pockets, and there is no door a
halfling can not open and slip through with the utmost of silence.

### `HALFORC`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:353`.

Also answers to: `HALFORCS`.

Halforcs are a cross between humans and orcs, dwarves and orcs, or sometimes
even giants and orcs.  These various combinations are almost always the result
of an orc raid on the habitation of one of those other races, and each type of
halforc is just as mean and hearty as the other.  They are also very agile,
and born athletes, however seldom is a halforc found that can even read or
speak coherently.  They are quite literally dumber than bricks, but there is
no more fearsome fighter around.

A halforc is a warrior, and if a halforc is not a warrior, then that halforc
is useless.  They can fight, and when it suits them they can also sleep, eat,
and fornicate, but that's it.

### `GOBLIN`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:367`.

Also answers to: `GOBLINS`.

Goblins are almost universally shunned because they are almost all natural
criminals, cutthroats, and killers.  Every crime boss or thief master is a
goblin, with very few exceptions.  They are extremely thrifty, known to
argue over a single silver piece, and will drop water in the desert before
dropping money. Goblins have diabolical minds, and few torture devices can
be named which a goblin did not think up.  They are extremely smart and also
have a knack for survival.  Stealth comes naturally to them, and their dusky
grey to green, sometimes even blue or black, skin tones make them hard to
spot at night.

Goblins are not really warlike, and don't really appreciate overt combat.
It's not their style.  A goblin would much rather satisfy its sadistic needs
through thievery or betrayal than through honorable combat.

### `HALFELF`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:383`.

Also answers to: `HALFELVES`.

Halfelves are a cross between a human and an elf, usually due to the fact
that human armies sometime make raids on elf lands. Halfelves are very
nearly human, although they tend to be a bit more thoughtful, and less
physically powerful.  Unfortunately they are also more bitter, and much
more aloof than either the most secretive elf or the most secluded human
hermit.  They see themselves as unwelcome in either elf or human society
and as a result tend to lead solitary lives as wandering adventurers who
follow no real creed.

A halfelf is a natural loner, and most of them are rangers or druids,
communing with the nature that they love much as the elves do.
They have much better eyesight than humans, due to their elven ancestry,
but unlike elves are more inquisitive about the world around them, much
as humans are.

### `AVIAN`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:400`.

Also answers to: `AVIANS`.

The avian race is a very secretive and mysterious one.  They are the size
of giants, towering over any human, but weigh about the same as an elf.
Their slight bone structure allows their wings to carry them as they fly
from place to place, but it also requires them to rely on mental prowess
instead of brawn for survival. Many speculate that they are a people who
evolved in the mountains, perhaps magically.  However they came to be,
they are fiercely religious, and worship a nature diety.  Most choose to
become druids since that allows them to be closest to their god, however
they do well in clerical magicks as well.  They have uncanny powers of
sight, and it is said that an avian can see everything you do. For this
reason many avians are hired as watchkeepers, and they make wonderful
explorers and missionaries.  Their amazingly unusual bodies, which
basically look like emaciated humans with wings, and the fact that they
are used to an isolated environment, makes them very susceptible to
disease and poison.  Many an avian has ventured out of his or her
homeland only to fall victim to one of the many plagues that ravage the
world at large.

### `GNOME`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:420`.

Also answers to: `GNOMES`.

Gnomes are to dwarves what pixies are to elves.  That is to say, they are
smaller, smarter, less-strong cousins.  Where dwarves are known for their
mental dullness but great wisdom, gnomes are known for quick minds and a
very analytical nature.  They are nowhere near as strong or hearty as
dwarves are, but are much the same, being creatures of earth who can't
swim (and thus drown easily like dwarves) and have eyes attuned to seeing
in the dark.  Where a dwarf would see a mine shaft and it's glittering
jewels, though, a gnome notices the girders and struts and supports within
the mine and contemplates ways to make them better.  Gnomes love technology,
metallurgy, and any other form of science.  This makes them natural mages,
possessing mental powers that rival elves.  They are not, however, a stealthy
race like elves, goblins, or halflings.  They are engineers, architects,
artisans, and sometimes workers of great magicks.

### `DRACONIAN`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:436`.

Also answers to: `DRACONIANS`.

The draconians are a fearsome race, and almost as secretive as the avians.
Like the avians, they can fly, and come from some not-so-well-known place
far away.  Unlike any other race though, draconians are not mammalian.
They more closely resemble lizards, snakes, and especially dragons.
They tower over even giants in size, reaching over 12 feet in height, with
leathery wings that can stretch to over 30 feet when extended, and can fold
up neatly on the back, causing no real hindrance in movement.  The sheer
size of a draconian DOES, however, cause problems, because most things in
the world are built with human size in mind.  Draconians are very strong,
and tougher even than dwarves.  Unlike most races that reach such large
proportions, they retain a keen mind, and make good mages as well as
warriors.  Because of their strange biology, and some degree of reptilian
nature, draconians are immune to almost all poisons and plagues.

### `CENTAUR`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:452`.

Also answers to: `CENTAURS`.

Centaurs are woodland beings who shun the company of men.  They dwell in
remote, secluded glades and pastures.  The appearance of a centaur is
unmistakable: they have the upper torso, arms, and head of a human being,
and the lower body of a large, powerful horse.

### `GNOLL`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:459`.

Also answers to: `GNOLLS`.

Gnolls are large, evil, hyena-like humanoids that roam about in loosely
organized bands.  While the body of a gnoll is shaped like that of a human,
the details are those of a hyena.  They stand erect on two legs and have
greenish grey skin, darker near muzzle, with a short reddish grey to dull
yellow mane.

### `HEUCUVA`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:467`.

Also answers to: `HEUCUVAS`.

The heucuva is an undead spirit similar in appearance to a skeleton, but
more dangerous and more difficult to dispel.  The heucuva appears to be
a humanoid skeleton of normal size.  The bones are covered by a robe that
is little more than tattered rags.

### `KENKU`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:474`.

Also answers to: `KENKUS`.

Kenku are bipedal, humanoid birds that use their powers to annoy and
convience the humand and demihuman races.  The typical kenku resembles
a humanoid hawk wearing human clothing.  Kenku have both arms and wings.
The wings are usually folded across the back and may be mistaken at a
distance for a very large backpack.  Height ranges from 5 to 7 feet.
The feathers are predominantly brown with white underfeathers and face
markings.  The eyes are a brilliant yellow.

### `MINOTAUR`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:484`.

Also answers to: `MINOTAURS`.

Minotaurs are either cursed humans or the offspring of minotaurs and
humans.  They usually dwell in underground labyrinths, for they are not
confused in these places, which gives them an advantage over their prey.
Minotaurs are huge, well over 7 feet tall, and quite broad and muscular.
They have the head of a bull but the body of a human male.  Their fur is
brown to black while their body colouring varies as would a normal normal
human's.  Clothing is minimal, usually a loin cloth or skirt.

### `SATYR`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:494`.

Also answers to: `SATYRS`.

Also called fauns, satyrs are a pleasure loving race of half-human, half-goat
creatures.  They symbolize nature's carefree ways.  Satyrs have the torso,
head, and arms of a man, and the hind legs of a goat.  The human head is
surmounted by two sharp horns that poke through the satyr's coarse, curly
hair.  The skin of the upper body ranges from tan to light brown, with rare
individuals (1%) with red skin.  A satyr's hair is medium reddish, or dark
brown.  The horns and hooves are black.  Satyrs living near centaurs are
likely to be friendly with them.

### `TITAN`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:505`.

Also answers to: `TITANS`.

Titans are gargantuan, almost godlike men and women.  They, quite simply,
look like 25 foot tall people of great physical strength and beauty.  They
are commonly dressed in traditional Greek garb, favoring togas, loincloths,
and such.  They wear rare and valuable jewelry and in other ways make
themselves seem beautiful and overpowering.  Titans are very close to nature.

## Related

- [Classes](classes.md)
- [Skill groups](groups.md)
- [Progression systems](../../systems/progression.md)
