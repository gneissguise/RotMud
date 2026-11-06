# Combat Skills

**Status:** Reference. The `help` topics the server prints for a player
training a fighting skill. Reproduced from the loaded help data by
`tools/generate_help_docs.py` and checked against it on 2026-11-05.

The weapon and defence skills, including the four that add an extra attack.
Each row states the class that may learn it, the level it arrives at, and what
it costs in practice.

## Topics

| Topic | Trust | Source |
| --- | --- | --- |
| `SHIELD BLOCK` | -1 | `group.are:835` |
| `ATTACK` | -1 | `group.are:843` |
| `BACKSTAB` | -1 | `group.are:1097` |
| `BASH` | -1 | `group.are:1105` |
| `BERSERK` | -1 | `group.are:1112` |
| `DIRT` | -1 | `group.are:1119` |
| `DISARM` | -1 | `group.are:1127` |
| `DODGE` | -1 | `group.are:1134` |
| `ENHANCED DAMAGE` | -1 | `group.are:1142` |
| `ENVENOM` | -1 | `group.are:1149` |
| `HAND TO HAND` | -1 | `group.are:1162` |
| `KICK` | -1 | `group.are:1170` |
| `PARRY` | -1 | `group.are:1177` |
| `RESCUE` | -1 | `group.are:1185` |
| `TRIP` | -1 | `group.are:1194` |
| `SECOND ATTACK` | -1 | `group.are:1201` |
| `THIRD ATTACK` | -1 | `group.are:1208` |
| `FOURTH ATTACK` | -1 | `group.are:1215` |
| `FIFTH ATTACK` | -1 | `group.are:1222` |
| `HIDE` | -1 | `group.are:1229` |

## Topics in full

### `SHIELD BLOCK`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:835`.

Shield block is a rather fancy name for the art of parrying with a shield.
Characters with no shield block skill will not be able to defend themselves
well with a shield.  All classes may learn shield block, but only warriors and
clerics are good at it.  Beware, flails ignore shield blocking attempts, and
whips have an easier time getting around them.  Axes may split shields in two.

### `ATTACK`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:843`.

The attack spells are essentially powerful curses, fueled by divine energy
rather than magical power (like the combat spells are). They are less powerful
than the combat spells, but can still deal out a stinging blow.  Mages and
thieves cannot use this group.  The attack spell group consists of the
following spells:

demonfire       a powerful, but very evil, spell
dispel evil     torments evil foes
dispel good     calls down unholy power on good creatures
earthquake      brings the power of earth to bear against your foes
flamestrike     sends a column of flame from the heavens
heat metal      heats metal equipment to searing temperatures
ray of truth    sends forth a blinding ray of holy energy

### `BACKSTAB`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:1097`.

Backstab is the favored attack of  thieves, murderers, and other rogues.  It
can be used with any weapon type, but is most effective with piercing weapons.
The damage inflicted by a backstab is determined by the attacker's level, his
weapon skill, his backstab skill, and the power of his opponent.
Only thieves may learn the backstab.

### `BASH`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:1105`.

The bash skill is a warrior talent, a brute-force attack designed to knock
your foe to his knees.  Its success depends on many factors, including the
bash rating, your weight, and the size of your opponent.  Bashing a dragon
is not generally a wise idea.

### `BERSERK`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:1112`.

Only powerful warriors can master berserking, the ability to enter insane rage
in combat.  Its effects are not altogether unlike the frenzy spell -- a huge
surge of combat prowess, coupled with a disregard for personal safety.
Berserking warriors are more resistant to the effects of magic.

### `DIRT`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:1119`.

Also answers to: `DIRT KICKING`.

Consider by some to be a cowardly skill, dirt kicking gives the clever
combatant a chance to blind his opponent by casting dirt into his eyes.  The
blindness does not last long, but can provide an edge in combat.  Dexterity
helps in hitting or avoiding a dirt kick.  Only warriors and thieves may
learn this skill.

### `DISARM`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:1127`.

Disarm is a somewhat showy and unreliable skill, designed to relieve your
opponent of his weapon.  The best possible chance of disarming occurs when you
are skilled both your own and your opponent's weapon. Only talented thieves
and warriors may learn this skill.

### `DODGE`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:1134`.

In the words of one wise warrior, 'the best way to block a blow is to not
be where it lands'.  The dodge skill honors this tradition, by improving the
character's natural agility to the point where many blows will miss the
target. The chance of dodging is also affected by the dexterity of the
attacker and the target.  Any class may learn dodging.

### `ENHANCED DAMAGE`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:1142`.

Warriors and skilled thieves can become skilled enough in combat that they are
able to inflict more damage than other classes.  Enhanced damage is checked
for with each hit, although with a low skill, the chance of receiving a bonus
is very low indeed.

### `ENVENOM`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:1149`.

The envenom skill is a cowardly skill practiced only by thieves, designed to
win a battle through alchemy and treachery rather than skill or strength.
Or, put another way, it's a skill used by the smart to kill the foolish.
Food, drink, and weapons may be envenomed, with varying effects. Poisoned
food or drink puts a mild poison spell on the consumer, and is unlikely to
be more than a minor inconvience (after all, the typical adventurer could
drink sewer water with only a trace of the runs).  A poisoned weapon, on
the other hand, can inflict serious damage on an opponent as the poison
burns through his bloodstream.  But be careful, blade venom evaporates
quickly and is rendered almost powerless by repeated blows in combat.

### `HAND TO HAND`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:1162`.

Hand to hand combat is a rare skill in the lands of Midgaard.  Learning this
style of fighting gives the player a weapon even when disarmed -- bare hands.
Trained hand to hand experts are far more effective than many swordsmen.
Clerics and warriors are the best at this skill, although thieves and mages
may also learn it.

### `KICK`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:1170`.

Kicking allows the adventurer to receive an extra attack in combat, a powerful
kick. However, a failed kick may throw an unwary fighter off balance.  Fighters
and clerics are the most skilled at kicking, although thieves may also learn
it.

### `PARRY`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:1177`.

If at first you fail to dodge, block it.  Parry is useful for deflecting
attacks, and is succesful more often than dodge.  Parry requires a weapon for
full success, the hand-to-hand skill may also be used, but results in reduced
damage instead of no damage.  The best chance of parrying occurs when the
defender is skilled in both his and his opponent's weapon type.

### `RESCUE`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:1185`.

A friend in need is a friend indeed.  And when in combat, a warrior with
the rescue skill is just the friend you need.  Rescue allows you to intercede
in combat, protecting weaker characters from bodily harm. Hopefully the
favor will be returned.  Success in rescuing depends on the skill rating, as
well as a comparision of level, dexterity, and speed between the character and
the target. (note: you rescue a friend, not the monster)

### `TRIP`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:1194`.

Back by popular demand.  Trip is a somewhat dastardly attack, and involves
using any one of a number of methods to bring your opponent down to the ground.
Tripping large monsters is generally not a good idea, and agile ones will
find the attack easy to avoid.  Thieves and warriors may learn trip.

### `SECOND ATTACK`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:1201`.

Training in second attack allows the character a chance at additional strikes
in combat -- allow a 100% second attack does NOT guarantee 2 attacks every
round.  Any class may learn this skill, although clerics and mages have a
very hard time with it.

### `THIRD ATTACK`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:1208`.

Training in third attack allows the character a chance at an additional strike
in a combat, and increases the chance of a second attack as well.  Perfect
third attack does NOT assure three attacks per round.  Only warriors, rangers,
and highly skilled thieves may learn this skill.

### `FOURTH ATTACK`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:1215`.

Training in fourth attack allows the character a chance at an additional strike
in a combat, and increases the chance of a third attack as well.  Perfect
fourth attack does NOT assure four attacks per round.  Only warriors, rangers,
and highly skilled thieves may learn this skill.

### `FIFTH ATTACK`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:1222`.

Training in fifth attack allows the character a chance at an additional strike
in a combat, and increases the chance of a fourth attack as well.  Perfect
fifth attack does NOT assure five attacks per round.  Only warriors and highly
skilled rangers may learn this skill.

### `HIDE`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:1229`.

Also answers to: `SNEAK`.

Hide and sneak are similar skills, both related to remaining undetected.
Hide has a very high chance of success, but only works for as long as the
character remains stationary.  Sneak may be used when moving (including to
sneak by monsters), but has a lower chance of success.  Only warriors and
thieves may learn these skills.

## Related

- [Combat](../player/combat.md)
- [Skill groups](groups.md)
- [Spells and skills](skills-magic.md)
