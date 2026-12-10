# Combat

**Status:** Reference. The violence round, the damage ladder, the eleven combat
skills, who may be attacked, and what a death leaves behind. Values come from
`rot14-src/src/fight.c`, `update.c`, and `handler.c`, and were checked against
the port on 2026-11-04.

The engine lives in the command layer, in `RotMud.Commands.Combat.Fight`,
because almost every step of a blow speaks. The arithmetic it does not need a
voice for lives in `CombatMath`, `KillReward`, and `AttackTable` in the domain.

## The round

One violence pulse (every 12 pulses, 3 seconds) walks the character list once. A single character's
path through it:

```mermaid
stateDiagram-v2
    [*] --> Engaged: kill or murder
    Engaged --> MultiHit: violence pulse, same room
    Engaged --> Stopped: target gone, or fled
    MultiHit --> OneHit: primary attack
    OneHit --> DualWield: secondary weapon wielded
    DualWield --> OneHit
    OneHit --> CheckAssist: victim still standing
    OneHit --> Death: hit points reach zero
    CheckAssist --> [*]
    Death --> RawKill
    RawKill --> [*]
    Stopped --> [*]
```

`violence_update` iterates the character list once per violence pulse:

1. Skip characters with no target or no room.
2. If the character is awake and in the target's room, call `multi_hit`.
   Otherwise call `stop_fighting`.
3. If still fighting, run `check_assist`.
4. For NPCs, fire `TRIG_FIGHT` and `TRIG_HPCNT` MobProgs.

`multi_hit`:

1. For NPCs, decrement `wait` and `daze` by `PULSE_VIOLENCE`.
2. Return if `position < POS_RESTING`.
3. Apply the stun rule in [vitals and position](vitals-and-position.md).
4. NPCs use `mob_hit` (the offense flags decide kick, trip, disarm, and so on).
5. PCs make one primary attack, then a dual-wield attack when a secondary
   weapon is equipped. The dual-wield chance is
   `(dual_wield_skill / 3) * 2 + 33` percent.

`one_hit` resolves hit chance, damage dice, damage type, and defenses, then
clamps incoming damage above 1,200. It then applies two compression steps:

```text
if (dam > 35) dam = (dam - 35) / 2 + 35;
if (dam > 80) dam = (dam - 80) / 2 + 80;
```

Then it applies immunities, resistances, vulnerabilities, shields, and
position changes. A victim with positive hit points becomes `POS_FIGHTING` and
enters combat with the attacker. A victim with zero or fewer hit points goes
through `update_pos` and can die.

Assist rules, in `check_assist`, are ordered: NPC assist-player flags, player
`PLR_AUTOASSIST` and charmed followers, then NPC assist-all, group, race,
alignment, and same-vnum flags. The last group has a 50 percent chance to
engage and picks a random member of the victim's group.

The attack roll deserves one note. `one_hit` draws five bits and rejects anything
at or above twenty, so the roll is 0 to 19. A zero always misses and a nineteen
always hits; that is what lets a scripted generator force either outcome without
touching thac0 or armour.

## What the port implements

`CombatHandler` runs the engine on the violence phase.

| Step | Where | Notes |
| --- | --- | --- |
| `kill`, `murder`, `murde` | `KillCommand`, `MurderCommand` | The safe-room, service, pet, kill-steal, and charm refusals, the murder gate, and the lag of one round |
| `flee` | `FleeCommand` calling `Fight.Flee` | Six attempts, daze as a failure chance, the exp loss, and the Thoth penalty for a fight the fleer started |
| `wimpy`, `consider` | `WimpyCommand`, `ConsiderCommand` | The threshold is a fifth of the maximum by default; the estimate bands seven outcomes |
| `multi_hit`, `mob_hit` | `Fight` | Dual wield, haste, the second to fifth attack ladder with the slow divisors, and the one-in-nine skill pick a free mobile makes after it |
| `one_hit` | `Fight` | thac0 interpolation, armour slot by damage class, the five bit attack roll, weapon dice times weapon skill, enhanced damage, position multipliers |
| `damage` | `Fight` | The 1,200 cap, both compression steps, sanctuary and protection, parry and dodge and shield block, immunity, the hit point ladder, wimp-out, and death |
| `raw_kill` | `Fight` | A mobile leaves the world; a player returns to their clan's death room with vitals at one and armour reset |
| `group_gain`, `xp_compute` | `Fight`, `KillReward` | Experience, the alignment shift, and the misaligned-object zap |
| `aggr_update` | `Aggression` (gates), `Fight.AggressionUpdate`, `AggressionHandler` | Per pulse rather than per phase, because `update_handler` calls it after the whole phase block. The nine state refusals, the five level window, the one-in-two roll, and a reservoir sample over the room |
| `check_assist` | `Fight.CheckAssist` | The seven ladders, the safe-room refusal on the player branches, and the group sample the mobile branches end in |

Three of the numbers that round reads are not raw fields. `CombatMath.HitRoll` and
`CombatMath.DamRoll` add the `str_app[STR].tohit` and `str_app[STR].todam` columns to the
character's own rolls, and `CombatMath.ArmorRating` adds `dex_app[DEX].defensive` to a slot
while the defender is awake. The source keeps those terms in the `GET_HITROLL`,
`GET_DAMROLL`, and `GET_AC` macros (`merc.h:2178`), which is why the dexterity term is added
before the caller divides the rating by ten, and why `consider`, which sums four `GET_AC`
terms by hand, counts it four times.

## The eleven skills

`bash`, `dirt`, `trip`, `kick`, `disarm`, `backstab`, `circle`, `berserk`, `gouge`, `feed`, and
`rescue` are methods on `Fight` beside the rounds they belong to, because each one is the same
shape: a refusal chain, one percentage roll, then a `damage` call.

- Refusals run in the source's order: the level or offense-flag gate, the target, the position, the
  safe-room and kill-steal rules, the charmed refusal, the stun counter, then for some verbs the
  sight check or the victim's condition.
- Each chance is built from a different mix of size, weight, strength, dexterity, speed, level,
  terrain, and the three weapon skills.
- The source's subtraction rules decide whether a dodge, a grip, or a flying victim spoils it.

Three sit apart. `gouge` is `dirt`'s blind twin with none of the terrain, landing a zero-duration
hit-roll affect of four. `feed` bites for negative energy between a third and two thirds of the two
levels combined, on a third of the skill, or on any victim who is asleep once the skill is worth two
percent. `rescue` adds no blow at all: it releases both sides of the victim's bout and puts the
rescuer into the attacker's place, so the next swing lands on the rescuer.

`mob_hit` finishes a round with one pick out of nine once the mobile has no lag
left, and the offense flags and act bits decide whether the pick becomes a verb.
A missed rung of the multi-attack ladder does not skip that pick: the source
nests the ladder and then falls through, which is why a mobile that cannot even
double attack still kicks.

## Who may be attacked

`is_safe` answers whether a blow is refused, and `is_safe_spell` is its silent twin for a spell.
Both split on what the victim is. A mobile is protected by a safe room, a shopkeeper, a service
role, and, from anybody but its owner, by being a pet or a charmed monster. A player is protected
by a ladder that runs in this order, and the order matters because a refusal ends the question:

1. A victim already fighting the attacker, or the attacker themselves, is fair game.
2. An immortal attacker may hit anybody.
3. A `PLR_TWIT` victim is fair game.
4. A voodoo doll naming the attacker makes a victim above level nineteen fair game, whatever
   follows.
5. A safe room refuses.
6. Either side being on a quest refuses, with `Not while you are on a quest.` for the attacker
   and `They are on a quest, leave them alone.` for the victim.
7. Both must be in clans, both clans must allow player killing, and the clans must differ.
8. Both must be in the same class tier, and their levels must be within ten of each other.

`is_safe_spell` runs the same ladder with two differences: it puts the attacker's clan checks
ahead of the safe room, and it refuses silently, which is what lets a room-wide spell ask it about
every occupant without printing a reason for each.

One quest rule sits outside combat. `can_quest` refuses a second quest item to a character who
already carries one, which is `get`'s guard rather than a fight rule: the check is on the item
being taken and on what the taker carries, and a mobile forced to run `get` has no descriptor so
the source lets it through.

## Death, the body, and the money

A death resolves in four steps, and the order matters because each one reads state the
next depends on.

1. `death_cry` picks a line from a body table. A mobile with a body rolls the full table
   and a player rolls it only past level nineteen; everyone else hears the plain cry. The
   table often names a part, which then lands on the floor as an object with a timer, and
   a second roll may leave a pool of blood. Neighbouring rooms hear a muffled version. A part
   cut from a poisonous body is poisoned, so eating it hurts.
2. `make_corpse` builds the body. A mobile with `ACT_NO_BODY` leaves nothing, or drops its
   belongings where it fell when it also has `ACT_NB_DROP`. Otherwise everything carried
   moves in, with potions and scrolls given a decay timer, and a mobile's whole purse goes
   with it while a player's is halved and only on a clan kill. The corpse takes its name
   from the body, which is why an object carries per-instance keywords, text, and weight.
   Two carried objects never reach the body: stock carrying `ITEM_INVENTORY` is destroyed
   rather than buried, and an object in the float slot falls to the floor instead, where one
   that also carries `ITEM_ROT_DEATH` evaporates and scatters its contents.
3. `raw_kill` removes the body itself: a mobile leaves the world, so the reset counters see
   one fewer instance, and a player returns to their clan's death room.
4. The auto-loot tail runs for a player who killed a mobile: auto-loot empties the body,
   auto-gold takes only the coins and only when auto-loot is off, and auto-sacrifice burns
   the body unless auto-loot left something in it. The four flags behind it are set with
   `autoloot`, `autogold`, `autosac`, and `autosplit`, and `autolist` shows them.

Money is an object as well as a number. `MoneyFactory` turns a purse into the right one of
seven coins or piles, choosing a single coin of one metal where it reads better, and the
three value slots are silver, gold, and platinum in that order. Picking coins up banks them
and destroys the object; dropping or giving coins builds a new one.

A player corpse remembers its owner's name and, for a clan kill, the killer's name. Both
are text rather than references because either player may be offline, and `can_loot` grants
access to the owner, the killer, an immortal, anyone sharing the owner's group, and anyone
at all while the owner still has `PLR_CANLOOT` set.

## Measuring a blow with `mock`

`mock` rolls one swing and reports it. Nothing is applied: no fight starts, no hit
points move, no position changes, and the swing skips parry, dodge, and shield
block the way the source's `one_hit_mock` does.

The figure it reports is the figure a real swing would produce, and that is a
structural property rather than a promise. The source writes the swing arithmetic
twice, once in `one_hit` and once in `one_hit_mock`, and the modifiers of `damage`
twice as well. The port keeps one `ResolveSwing`, one `ModifyDamage`, and one
`ApplyImmunity`, so the two pipelines cannot drift apart. The mock does keep one
effect the real swing has: it trains the weapon skill and enhanced damage, because
`one_hit_mock` calls `check_improve`.

| Refusal | When |
| --- | --- |
| `Not in this room.` | The victim's room has `ROOM_SAFE` |
| `You can only use this on a player.` | The victim is a mobile |
| `This player is busy at the moment.` | The victim is fighting |
| `You've already got your hands full!` | The speaker is fighting |

An immortal skips the safe-room and mobile refusals entirely, which is the source's
first test. A character may mock themselves, and the report then speaks of "yourself"
and of the victim as `$mself`.

An implementor of the top level sees the total multiplied by sixty three, which is
the source's way of making the figure worth reading to somebody who cannot be hurt.

## Voodoo dolls

A doll exists because somebody cut a body part off a player and cast `voodoo` on it.
The spell rewrites the doll's keywords, short description, and long description so
the first word of the keywords is the player's name, and that word is the whole link
back to the victim. Nothing stores a name anywhere else, so a renamed doll is a doll
that points somewhere else.

Holding a doll and typing `voodoo pin`, `voodoo trip`, or `voodoo throw` works on the
player it names:

| Action | What the victim feels |
| --- | --- |
| `pin` | A sudden pain in the gut |
| `trip` | Their feet slide out and they land face first |
| `throw` | A gust that either throws them through a random exit or into a wall |

Every action hangs a one tick `SHD_PROTECT_VOODOO` shield on the victim, which is the
cooldown: a second action in the same tick is refused with `They are still realing
from a previous voodoo.` The same bit is what `protection voodoo` grants, so the
spell and the doll's own cooldown are the same thing.

The three refusals, in the source's order, are an immortal stronger than the speaker,
a victim below level twenty when the speaker is a mortal, and the shield.

Two of the doll's own consequences live elsewhere. A victim carrying a doll naming
their attacker is fair game whatever the clan rules say, which is `is_voodood` and
the only hole in the player fight rules. And `curse voodoo` or `repent voodoo` marks
every such doll for decay: the priest charges the full one platinum and promises the
curses will soon be destroyed, which is literally what the tick does to a doll whose
timer is one.

## Stealth and theft

Three bits and two affect rows describe whether anybody can see a character. They are kept in
step by hand, which is why the verbs that clear them touch all of them at once.

| State | Lives in | Cleared by |
| --- | --- | --- |
| Hidden | `AffectedBy.Hide` | `hide` (before it rolls), `visible` |
| Sneaking | `AffectedBy.Sneak` plus a `sneak` affect | `sneak` (before it rolls), `visible`, the affect tick |
| Invisible | `ShieldFlags.Invisible` plus an `invis` or `mass invis` affect | `visible`, the affect tick on the shield bit |

`hide` and `sneak` both strip their own state first and then roll the learned percentage, so a
second attempt is not a top-up: a character who fails loses what the last attempt won. `sneak`
goes through `AffectEngine`, so the tick that expires affects takes it away too; `hide` is a bit
with no affect row behind it, so nothing but `hide` itself, `visible`, or a fight clears it.

The bits matter because `can_see` reads them. A sneaking character vanishes from a viewer without
`detect hidden` when a percentage roll lands under
`skill + dexterity * 3/2 - viewer intelligence * 2 - (viewer level - sneaker level * 3/2)`, and a
hidden one is simply hidden; both stop applying once the character is fighting. The other three
predicates carry one clause each that a reader can feel: `can_see_room` refuses a mortal whose
clan is not the room's clan, `room_is_private` refuses an owned room to everybody including its
owner, and `can_see_obj` hides an exit object from everyone (holylight included), spares a potion
for a blind reader, shows a lit torch or a glowing object in the dark, and hides everything else
in an unlit room from a reader without infravision.

`steal` is the only verb that reads somebody else's purse. Its refusals run in this order, and
each one is a separate early return in `act_obj.c`:

1. No `what` or `whom`: `Steal what from whom?`
2. The mark is not in the room: `They aren't here.`
3. The mark is the actor: `That's pointless.`
4. `Fight.IsSafe`, which covers the safe room, the shopkeeper, the pet, and the level spread.
5. The mark is a mobile that is already fighting: `Kill stealing is not permitted.` twice.

The lag from the `steal` skill is charged after those, so a refused attempt is free and a rolled
one is not. The percentage takes `+10` when the mark is awake and `-50` when it is asleep, and
the attempt fails outright for a player in no clan, whatever the roll says. That clause is a
ROT 1.4 rule rather than a port accident: the source refuses a clanless thief so that a mark
cannot be farmed by somebody with nothing to lose.

A failed attempt writes `Oops.` to the thief, `$n tried to steal from $N.` to the room, and
`$n tried to steal from you.` to the mark, then has the mark yell one of four coloured insults
and, when the mark is a mobile, swing back through the combat round at whatever position the
thief is in. A failed attempt against a player also reaches the staff on the flags channel,
which is the only report the source makes of it.

## Off-hand weapons

`second` wields a second weapon in `WEAR_WIELD_SECONDARY`. The refusals, in source order: the
object is not carried, it is not a weapon with the wield flag, a shield is worn, an item is
held, the level is past the class ceiling, no primary weapon is wielded, either weapon is
two-handed, the off-hand is heavier than the primary, or the character cannot carry the extra
weight. A successful wield prints a confidence line drawn from the product of the weapon skill
and dual wield, halved.

`envenom` covers food, drink, and edged weapons. Food takes a poison marker and cannot be
blessed or fireproof; a weapon takes a `TO_WEAPON` affect carrying `WEAPON_POISON` and must not
be blunt, already special, or already envenomed.

## Invariants

- Do not run combat off the pulse loop.
- Keep the damage compression steps in the source order. Reversing them changes
  high-end damage.
- The attack roll is 0 to 19. Do not widen it to 0 to 20.

## Related

- [Vitals and position](vitals-and-position.md): hit points, the position ladder, and stun.
- [Engine mechanics](engine-mechanics.md): the hub for every other rule page.
