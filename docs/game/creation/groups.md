# Skill Groups

**Status:** Reference. The `help` topics the server prints for a new character
spending creation points. Reproduced from the loaded help data by
`tools/generate_help_docs.py` and checked against it on 2026-11-05.

The eighteen skill groups, plus the three pages that explain the creation menu
itself. A group is a package price for a set of skills, and the first one a
character takes is its class default.

## Topics

| Topic | Trust | Source |
| --- | --- | --- |
| `GROUP HEADER` | -1 | `group.are:523` |
| `GROUP HELP` | -1 | `group.are:528` |
| `MENU CHOICE` | -1 | `group.are:540` |
| `GROUPS` | -1 | `group.are:543` |
| `EXOTIC` | -1 | `group.are:803` |
| `TRANSPORT` | -1 | `group.are:827` |
| `BEGUILING` | -1 | `group.are:859` |
| `BENEDICTIONS` | -1 | `group.are:872` |
| `COMBAT` | -1 | `group.are:885` |
| `CREATION` | -1 | `group.are:903` |
| `CURATIVE` | -1 | `group.are:918` |
| `DETECTION` | -1 | `group.are:928` |
| `DRACONIAN` | -1 | `group.are:946` |
| `ENCHANTMENT` | -1 | `group.are:959` |
| `ENHANCEMENT` | -1 | `group.are:970` |
| `HARMFUL` | -1 | `group.are:982` |
| `HEALING` | -1 | `group.are:994` |
| `ILLUSION` | -1 | `group.are:1008` |
| `MALADICTIONS` | -1 | `group.are:1020` |
| `PROTECTIVE` | -1 | `group.are:1034` |
| `SHIELDING` | -1 | `group.are:1052` |
| `TRANSPORTATION` | -1 | `group.are:1067` |
| `WEATHER` | -1 | `group.are:1083` |

## Topics in full

### `GROUP HEADER`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:523`.

The following skills and groups are available to your chacter:
(this list may be seen again by typing list)

### `GROUP HELP`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:528`.

The following commands are available:
list         display all groups and skills not yet bought
learned      show all groups and skills bought
premise      brief explanation of creation points and skill groups
add <name>   buy a skill or group
drop <name>  discard a skill or group
info <name>  list the skills or spells contained within a group
help <name>  help on skills and groups, or other help topics
done         exit the character generation process

### `MENU CHOICE`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:540`.

Choice (add,drop,list,help)?

### `GROUPS`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:543`.

Also answers to: `INFO`, `PREMISE`.

The ROT skill system allows you to fully customize your new character, making
him or her skilled in the skills you choose.  But beware, the skills you pick
at character creation are the only skills you will ever learn.  Skills are
paid for with creation points, and the more creation points you have, the
harder it is to gain a level.  Furthermore, higher-cost skills are harder to
practice.

Skill groups are like package deals for characters -- sets of skills or spells
that are closely related, and hence can be learned as a unit.  There is a
default skill group for each class, which can be selected for a balanced
selection of skills at a somewhat reduced cost.

The experience breakdown is as follows:
points   exp/level     points   exp/level
40        1000         90        6000
50        1500         100       8000
60        2000         110      12000
70        3000         120      16000
80        4000         130      24000
The table continues in a similar manner for higher point totals.

### `EXOTIC`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:803`.

Also answers to: `WEAPONS`, `WEAPON`, `WEAPONSMASTER`, `AXE`, `DAGGER`, `FLAIL`, `MACE`, `POLEARM`, `SPEAR`, `SWORD`, `WHIP`.

Each weapon skill applies to a specific group of armaments, and determines how
well a character fights with a particular weapon.  The weaponsmaster group
provides talent in all weapons (save exotics), from chair legs to halberds.
If the character has the parry skill as well, he can parry incoming attacks.
The chance of parrying is best if the character in question is skilled at
both his weapon and his opponent's.

The weapon skills consist of the following:

weaponsmaster   skill group of all weapons listed below (save exotic weaponry)
axe             the use of axes, ranging from hand to great (but not halberds)
dagger          the use of knives and daggers, and other stabbing weapons
flail           skill in ball-and-chain type weapons
mace            this skill includes clubs and hammers as well as maces
polearm         the use of pole weapons (except spears), including halberds
spear           this skill covers both spears and staves, but not polearms
sword           the warrior's standby, from rapier to claymore
whip            the use of whips, chains, and bullwhips
exotic          the use of strange magical weapons

The exotic skill cannot be purchased, and is dependent solely upon level.

### `TRANSPORT`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:827`.

Syntax: cast transport <object> <char>

This spell will transport an obj from your inventory to the inventory of
another player.  You can turn off the ability to recieve transports using
the notran command.

### `BEGUILING`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:859`.

This insideous spell group is used to invade the minds of others.  It consists
of various charming magics, well suited for turning your foes to your cause.
Only mages and thieves have access to the beguiling magics, which consist of
the following:

animate         gives life to severed body parts
calm            if successful, stops all fighting in the room
charm person    turns an enemy into a trusted friend
resurrect       resurrects corpses, making them your pet
sleep           puts a foe into enchanted slumber

### `BENEDICTIONS`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:872`.

Benedictions are priestly spells, used to bestow divine favor upon your allies.
They are often restricted to those of like alignment.  Only clerics and
warriors may use these spells.  The benedictions spell group consists of the
following:

bless           bestows divine favor upon the target
calm            if successful, stops all fighting in the room
frenzy          puts the recipient into beserker rage
holy word       aids your allies while calling divine wrath upon your foes
remove curse    removes malevolent magic from players and items

### `COMBAT`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:885`.

These sorcerous spells are, in the words of one famous mage, just 'more ways to
toss energy around'.  They are the most powerful of the damaging spells, and
considered an essential part of most wizards' collections. Clerics and thieves
do not have access to these spells.  In order of power, the combat spell group
contains the following magics:

magic missile   send a weak energy bolt into a foe
chill touch     weakens your enemy with a frigid grasp
burning hands   sends a blast of fire into your foe
shocking grasp  sends a powerful jolt into a foe
lightning bolt  sends forth a single bolt of lightning into an enemy
colour spray    blasts your opponent with a rainbow spray, which may blind him
fireball        a powerful spell, great for burning your enemy to ashes
acid blast      sends forth a stream of acid to eradicate your foes
chain lightning sends lightning bolts arcing through foes

### `CREATION`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:903`.

The creation spell group is used to create objects, of temporary or permanent
duration.  Skill creators can travel without food or drink, and use their
powers to create nourishment as required.  All classes may become learned in
this group, which contains these spells:

continual light creates an eternal light source
create food     produces a nourishing mushroom
create rose     creates a beautiful red rose
create spring   calls forth a small but pure spring from the ground
create water    fills any available container with water
empower         creates a scroll or potion containing a spell
floating disc   creates a floating disc of force perfect for hauling treasure

### `CURATIVE`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:918`.

The curative spells are used to heal various unpleasant conditions that can
befall an adventurer.   For healing of damage, see the healing spell group.
Curative spells cannot be used by mages or thieves.

cure blindness  restored sight to the blind
cure disease    heals the plague
cure poison     removes the harmful effects of poison

### `DETECTION`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:928`.

The detection spells have may uses, all related to gathering information. They
can be used to see hidden objects, give information about treasure, or even
scry out the true nature of your foe.  All classes except warriors can use
detection spells.

detect evil     reveals the aura of evil monsters
detect good     similar to above, only for good monsters
detect hidden   shows the whereabouts of hidden foes
detect invis    allows the caster to see the unseeable
detect magic    reveals magical auras to the caster
detect poison   determines if food is safe to eat
farsight        searches for living beings near the caster
identify        gives information about the nature of an object
know alignment  determines the moral character of a monster or person
locate object   finds a specific item

### `DRACONIAN`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:946`.

The Draconian spell group deals with the magic of dragons -- in this case,
bringing forth the devastating power of their breath weapons upon your foes.
Only mages have the mental training necessary to cast these spells, and few
of them ever reach the level of mastery required to use them.

acid breath      uses the black dragon's attack upon an enemy
fire breath      calls forth the flames of a red dragon
frost breath     drains the life from a foe with the power a white dragon
gas breath       suffocates your enemies with poison gas
lightning breath summons the electrical fury of a blue dragon

### `ENCHANTMENT`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:959`.

The enchantment spell group is used to imbue items with magical properties.
Currently, this spell group consists of enchant weapon and enchant armor,
although more will be added in the future.  Only mages may enchant.

enchant weapon  increases the hit and damage bonuses of a weapon
enchant armor   increases the protective value of armor
fireproof       shields items from the harmful effects of fire and acid
recharge        restores power to a depleted wand or staff

### `ENHANCEMENT`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:970`.

The enhancement spells improve upon the body's potential, allowing feats of
superhuman strength and speed.  However, these spells may often have harmful
effects upon the recipient.

giant strength  grants increased strength
haste           doubles the speed of the target, but slows down healing
infravision     allows monsters to be seen in the dark
refresh         restores energy to tired adventurers

### `HARMFUL`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:982`.

This spell group is the opposite of healing.  The harmful spells are designed
to tear flesh from bone, rupture arteries, and generally turn the body against
itself.  Only priests and warriors may use this spell group.
In order of power, the harmful spells are:

cause light     inflicts minor wounds on an enemy
cause serious   inflicts wounds on a foe
cause critical  causes major damage to the target
harm            the most deadly harmful spell

### `HEALING`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:994`.

The healing spells are used to cure the wounds that adventurers inevitably
suffer in battle.  For curing other conditions, such as poison, see the
curative spell group.  Only warriors and priests have access to this group.
In order of power, the healing spells are:

cure light      heals minor wounds
refresh         restores vigor to a tired adventurer
cure serious    heals wounds
cure critical   closes all but the worst wounds
heal            the most powerful healing spell
mass healing    casts a heal spell on each player in the room

### `ILLUSION`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:1008`.

The illusions spells are dedicated to deception and trickery.  They can be
used to mask appearances, or create distractions for the party.  Currently,
the illusion group is very small, but it will be expanded in the future.
Only thieves and mages can cast illusion spells, which consist of the
following:

invis           turns the target invisible
mass invis      turns the caster's group invisible
ventriloquate   allows the caster to put words in someone's mouth

### `MALADICTIONS`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:1020`.

Maladictions are a group of curses and other baneful spells, designed to
cripple, inconvenience, or torture, rather than kill outright.  These spells
may be cast by any class.

blindess        strikes the target blind
curse           prevents recalling and weakens the target in combat
energy drain    drains experience and mana, while strengthening the caster
plague          causes the target to suffer a slow, painful death from plague
poison          weaker than plague, but often fatal
slow            slows your enemies down, reducing their rate of attack
weaken          drains the strength of the target

### `PROTECTIVE`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:1034`.

The protective spells are used to shield against harm, whether from spells or
physical attack.  They range from the weak armor spell to the sought-after
sanctuary charm.  Also included in this group are several spells for dispeling
hostile magics. Any class may use this group, which consists of the following
spells:

armor           provides the target with an extra layer of defense
cancellation    a powerful dispel, used for removing spells from friends
dispel magic    removes spells from enemies, not as effective as cancel
fireproof       shields items from the harmful effects of fire and acid
protection evil provides defense from the attacks of evil creatures
protection good protects from the attacks of good beings
sanctuary       reduces all damage taken by the recipient by half
shield          puts a shimmering shield between you and your enemies
stoneskin       turns skin hard as stone, providing a huge armor boost

### `SHIELDING`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:1052`.

Also answers to: `FIRESHIELD`, `ICESHIELD`, `SHOCKSHIELD`.

These arcane and costly spells are only for the most learned of the ranks of
mages and clerics wandering the land.  They require great amounts of energy
and can be very devastating.  The following spells are included in this
group and are listed in order of strength:

        iceshield       surrounds target with a thick shell of ice
        fireshield      surrounds target with a flaming inferno
        shockshield     surrounds target with a crackling sphere

These spells were coded by Kelson (Micah Bartell) for use with ROM based muds,
and are released under the GNU license.(use them, edit them, give me mention)
Questions and comments can be sent to micah@cse.unl.edu.

### `TRANSPORTATION`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:1067`.

The transportation group is used for travel, whether by flight, magical
teleportation, or walking through walls.  All classes may learn these spells,
which are among the most useful in the game.

fly             allows the target to fly over nearly all obstacles
gate            transports the caster to the target
nexus           forms a two-way portal to a far off destination
pass door       allows the caster to walk through walls
portal          creates a one-way portal to a destination
summon          transports the target to the caster
teleport        sends the target to a random location
transport       sends the target object to another player
word of recall  transports the caster to safety in Midgaard

### `WEATHER`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:1083`.

These spells allow the caster to manipulate local weather conditions, as well
as summon fog clouds, lightning, or even electrical glows.  This group is
usable by all classes.

call lightning  summons a huge bolt from the heavens, if the weather is right
control weather changes the weather in the manner desired by the caster
faerie fire     surrounds the target in a glowing aura
faerie fog      reveals all hidden creatures in the room
lightning bolt  sends a bolt of electricity into the target

(the weather command, unrelated to this group, shows local weather conditions)

## Related

- [Classes](classes.md)
- [Combat skills](skills-combat.md)
- [Progression systems](../../systems/progression.md)
