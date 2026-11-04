# Engine Mechanics

**Status:** reference manual for `src/RotMud.Core/Domain/` and the combat and
update paths. The Phase 2 value types and entity graph are in place; the combat,
regeneration, and reset routines described here arrive in later phases. Values
come from `ROT1_4Src/src/merc.h`, `fight.c`, `update.c`, and `db.c`.

This document covers the rules the engine executes. The file formats that feed
those rules are in [the area specification](../formats/area-file-spec.md).

## 1. Vitals

| Field | Type | Range |
| --- | --- | --- |
| `Hit` / `MaxHit` | 16-bit signed (`sh_int`) | 0 to 32,767 |
| `Mana` / `MaxMana` | 16-bit signed | 0 to 32,767 |
| `Move` / `MaxMove` | 16-bit signed | 0 to 32,767 |
| `Stun` | 32-bit signed | 0 or more, no maximum |

There is no fourth vital and no maximum stun. Maxima are derived from class,
level, and constitution, but the saved value is authoritative on load.

Characters are either player characters (PCs) or non-player characters (NPCs).
This document uses the abbreviations after this point.

`Stun` is a combat round counter, not a health state. It is easy to confuse with
`POS_STUNNED`, which means the character has negative hit points.

## 2. Position and hit points

`update_pos` maps hit points to a position:

| Condition | Position |
| --- | --- |
| `Hit > 0` and position at or below `POS_STUNNED` | `POS_STANDING` |
| `Hit > 0` and already standing or above | unchanged |
| NPC and `Hit < 1` | `POS_DEAD` |
| PC and `Hit <= -11` | `POS_DEAD` |
| PC and `-10 <= Hit <= -6` | `POS_MORTAL` |
| PC and `-5 <= Hit <= -3` | `POS_INCAP` |
| PC and `-2 <= Hit <= -1` | `POS_STUNNED` |

Position values: dead 0, mortal 1, incap 2, stunned 3, sleeping 4, resting 5,
sitting 6, fighting 7, standing 8.

### The position verbs

`stand`, `rest`, `sit`, `sleep`, and `wake` are the only ways a character's position moves
outside combat and `update_pos`. Each takes an optional piece of furniture, and the piece must
be an `ITEM_FURNITURE` carrying a bit for that verb and preposition, so a bed that accepts
`sleep in` need not accept `sit on`:

| Verb | Bits that accept the piece | Capacity field |
| --- | --- | --- |
| `stand` | `STAND_AT`, `STAND_ON`, `STAND_IN` | `value[0]` |
| `rest` | `REST_AT`, `REST_ON`, `REST_IN` | `value[0]` |
| `sit` | `SIT_AT`, `SIT_ON`, `SIT_IN` | `value[0]` |
| `sleep` | `SLEEP_AT`, `SLEEP_ON`, `SLEEP_IN` | `value[0]` |

The occupied piece is remembered in `Character.On`, which is what `hit_gain` and `mana_gain`
read to divide their gain by the furniture's rate in `value[3]` and `value[4]`. `CountUsers`
counts the characters in the room whose `On` is that object, so a bench with a capacity of one
takes one body and refuses the second unless that body is already on it.

`stand` from sleeping clears `On` and re-describes the room, because a sleeper has not seen it
yet. `sleep` is the only one of the five that never looks. `wake` with no argument is `stand`,
and `wake <someone>` stands them up through the same routine, which is why the two share a body.
A character held by the `sleep` spell answers `You can't wake up!` and stays where they are.

Two source quirks survive the port: one `stand` branch tells the room the character stands
`on` what the character was told they stand `in`, and one `sit` branch tells the room `at`
where the actor reads `on`.

### Doors

`open`, `close`, `lock`, and `unlock` take either a direction or a door keyword, plus an object
name. The object half covers a portal (`ITEM_PORTAL`, `EX_*` bits in `value[1]`, key in
`value[4]`) and a container or pit (`CONT_*` bits in `value[1]`, key in `value[2]`). The exit
half reads `Exit.Flags` and `Exit.Key`, where a negative key is how ROT spells "this door has no
lock", so `lock` on such a door answers `It can't be locked.` rather than asking for a key nought.

A door has two sides. Opening or closing one also moves the matching exit in the destination
room, but only when that exit points back, and the far room is told `The $d opens.` or
`The $d closes.` Locking and unlocking move the far side too and say nothing there, which is the
source's own asymmetry.

`find_door` resolves the argument: a direction word names its slot outright, with an
evil-aligned character preferring the underground slot six places later when one exists, and
anything else is a keyword search over the six standard slots. A slot that exists but is not a
door answers `You can't do that.`, and an argument that matches neither an object nor a door
answers `I see no <word> here.`

### Containers, food, and drink

`put` is the only way into a container. It runs the four pouch rules first (cubic zirconium only
in the silk pouch, every other gem only in the leather pouch, and each pouch refusing anything
else), then the quest flag, then a container that carries a weight discount, then two fit checks:
the object's total weight plus the container's true weight against `value[0] * 10`, and the
object alone against `value[3] * 10`. A pit that cannot be picked up stamps what it holds with a
timer of 100 to 200 pulses so a donation pit cleans itself out.

`eat` and `drink` are the only verbs outside the tick that move the condition counters, which is
what makes hunger and thirst playable rather than merely modelled:

| Verb | `COND_FULL` | `COND_HUNGER` | `COND_THIRST` | `COND_DRUNK` |
| --- | --- | --- | --- | --- |
| `eat` | `+ value[0]` | `+ value[1]` | unchanged | unchanged |
| `drink` | `+ amount * full / 4` | `+ amount * food / 2` | `+ amount * thirst / 10` | `+ amount * proof / 36` |

A drink's `amount` is the liquid's swallow size, capped by what the container holds, and tripled
for a fountain. A fountain is never emptied by drinking; a fountain of blood is, because the
drink destroys it. Drinking above ten points of drunkenness fails outright, eating above forty
points of fullness is refused, and either can poison the character through `value[3]`.

`fill` tops a carried container up in one step, and `pour` moves only as much as the destination
can still take. Both read the same liquid table, so a container of ale poured into a flask of
water is refused rather than mixed.

`pick` is the one door verb with a skill behind it, and it is the only place in the port where a
refusal still costs the wait, because the source sets the lag before it looks at anything:

1. Charge `skill_table[gsn_pick_lock].beats`, which is twelve pulses.
2. Refuse while an awake mobile stands in the room whose level is more than five above the
   picker's.
3. Roll the learned percentage; a roll above it answers `You failed.` and trains the skill down
   a step.
4. Run the portal, container, or exit half.

An immortal skips the closed, no-lock, and pickproof gates on a door, so a builder can open what
a player cannot pick. A portal has no "already unlocked" check at all, which means picking an
unlocked gate still reports success.

### Reading the room

`exits`, `scan`, `look`, and the auto-exit flag all share one walk of the six exit slots, and all
of them apply the evil-aligned preference for the underground slot six places later:

| Verb | What it reports |
| --- | --- |
| `exits` | Each open door with its destination, and the room number for an immortal |
| `exits auto` | The single `[Exits: north east]` line `look` appends for the flag |
| `scan` | Every character up to three rooms away, by depth and direction |
| `look <direction>` | The exit's own description |

A closed door is not an exit for `exits`, but it is for `look`. A portal object named for a
direction counts as an exit when the room has none, which is how a builder fakes a door.

`scan` has three depths, and each has its own sentence: `right here.`, `nearby to the north.`,
`not far north.`, and `far to the north.` Above the first depth the scanner normally sees
`Something is moving`, and only the farsight affect names the character.


## 3. The stun counter

Lifecycle:

1. `set_fighting` sets `Stun = 0`. Starting a fight clears stun.
2. A successful bash may also stun. If the first `gsn_stun / 5` percent roll
   succeeds, a second roll of the same chance decides: success sets `Stun = 2`,
   failure sets `Stun = 1`. If the first roll fails, stun stays at 0.
3. `multi_hit` runs once per violence pulse (3 s). If `Stun > 0`, it
   decrements by one and returns before any attack.
4. When the decrement reaches 0, the character sees `You regain your
   equilibrium.` and the room sees `$n regains $m equilibrium.` No attack
   happens on that round.
5. The next violence pulse can attack normally.

While `Stun > 0`, the character still has a normal position. The command gate
compares `Position`, so stun does not block commands; it only suppresses combat
rounds.

## 4. Combat round

`violence_update` iterates the character list once per violence pulse:

1. Skip characters with no target or no room.
2. If the character is awake and in the target's room, call `multi_hit`.
   Otherwise call `stop_fighting`.
3. If still fighting, run `check_assist`.
4. For NPCs, fire `TRIG_FIGHT` and `TRIG_HPCNT` MobProgs.

`multi_hit`:

1. For NPCs, decrement `wait` and `daze` by `PULSE_VIOLENCE`.
2. Return if `position < POS_RESTING`.
3. Apply the stun rule above.
4. NPCs use `mob_hit` (the offense flags decide kick, trip, disarm, and so on).
5. PCs make one primary attack, then a dual-wield attack when a secondary
   weapon is equipped. The dual-wield chance is
   `(dual_wield_skill / 3) * 2 + 33` percent.

`one_hit` resolves hit chance, damage dice, damage type, and defenses, then
calls `damage`.

For a non-immortal attacker and a damage type at or above `TYPE_HIT`, `damage`
clamps incoming damage above 1,200. It then applies two compression steps:

```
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

### What the port implements

`RotMud.Commands.Combat.Fight` owns the engine, and `CombatHandler` runs it on the
violence phase. The command layer hosts it because almost every step speaks, and
the arithmetic it does not need a voice for lives in `CombatMath`, `KillReward`,
and `AttackTable` in the domain.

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

### The eleven skills

`bash`, `dirt`, `trip`, `kick`, `disarm`, `backstab`, `circle`, `berserk`, `gouge`,
`feed`, and `rescue` are methods on `Fight` alongside the rounds they belong to,
because a skill is a refusal chain followed by one percentage roll and then a
`damage` call. The refusals run in the source's order: the level or offense-flag
gate, the target, the position, the safe-room and kill-steal rules, the charmed
refusal, the stun counter, and for some verb the sight check or the victim's
condition. Each verb then builds its chance from a different mix of size, weight,
strength, dexterity, speed, level, terrain, and the three weapon skills, and the
source's subtraction rules decide whether a dodge, a grip, or a flying victim
spoils it.

Three of them sit apart from the rest. `gouge` is the blind twin of `dirt` with
none of the terrain, landing a zero duration hit-roll affect of four. `feed`
bites for negative energy between a third and two thirds of the two levels
combined, on a third of the skill, or on any victim who is asleep once the skill
is worth two percent. `rescue` does not add a blow at all: it releases both sides
of the victim's bout and puts the rescuer into the attacker's place, which is what
makes the next swing land on the rescuer instead.

`mob_hit` finishes a round with one pick out of nine once the mobile has no lag
left, and the offense flags and act bits decide whether the pick becomes a verb.
A missed rung of the multi-attack ladder does not skip that pick: the source
nests the ladder and then falls through, which is why a mobile that cannot even
double attack still kicks.

The attack roll deserves one note. `one_hit` draws five bits and rejects anything
at or above twenty, so the roll is 0 to 19. A zero always misses and a nineteen
always hits; that is what makes a scripted test generator able to force either
outcome without touching thac0 or armour.

### Who may be attacked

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

### Deferred in combat

- The weight drop `affect_modify` performs when a strength affect changes under a wielded
  weapon.
- The food-to-trash conversion of a body part cut from something inedible, which needs a
  per-instance item type.
- The acid and poison effects, which nothing calls yet: the poison proc applies its affect
  directly, as the source does.
- MobProg triggers on a fight, on a kill, and on death; and wiznet.

### Death, the body, and the money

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

## 5. Affects and spells

An affect is one spell or item effect sitting on a character. It does two things at
once: it sets a flag bit on a vector (`affected_by`, `imm_flags`, `res_flags`,
`vuln_flags`, or `shielded_by`), and it adds a modifier to one field. Both are
applied when the affect arrives and undone when it leaves, which is why the rest
of the engine reads `HitRoll`, `DamRoll`, the armour array, and `ModStats` without
ever scanning the affect list. `AffectEngine` owns those transitions and nothing
else may mutate `Character.Affects`.

The pieces are:

| Operation | Source | Behaviour |
| --- | --- | --- |
| `Add` | `affect_to_char` | Prepends a copy, then applies the bit and the modifier |
| `Remove` | `affect_remove` | Unapplies, unlinks, then re-checks the bit against the affects that remain |
| `Join` | `affect_join` | Averages the level with the old affect, adds duration and modifier, replaces it |
| `Strip` | `affect_strip` | Removes every affect of one spell |
| `Find` | `affect_find` | First affect of a spell, which is what a saving throw or a cure looks for |
| `Check` | `affect_check` | Re-sets a bit another affect still carries |

The durations tick on the tick phase. A positive duration counts down, a negative one
never expires, and reaching zero sends the spell's `msg_off` line once and then removes
the affect. One in five ticks also drops the affect's level by one, so a spell weakens
with age.

What the tick does to a body is one chain, not three independent checks. Plague wins over
poison, and the slow death of the incapacitated is only reached when neither is running:

| Branch | Effect |
| --- | --- |
| plague | A line to the victim and the room, then the room is offered the strain: everyone within the room saves at two levels below the carrier or catches it on a one in sixteen roll. The strain weakens by one level each hour, so a plague burns out. The victim loses one mana and one movement per point of damage, capped at their level. |
| poison | The victim shivers and takes `level / 10 + 1` poison damage, unless they are also slowed. |
| incap | A coin flip costs a hit point. |
| mortal | A hit point, every hour. |

Casting resolves in this order: the spell name, the caster's class level and learned
percentage, the minimum position, the mana cost, the target, the safe-target refusal,
the mana check, the incantation, the lag, and the concentration roll. Failing the roll
costs half the mana and no effect. A class without mana gains casts at three quarters of
its level, which only ever matters for a switched immortal because every non-mana class
has a spell level of 102 or higher in the table. A classmate hears the spell's real name
and everyone else hears the syllable substitution, which is the whole of ROT's language
system.

An object affect is stored rather than applied: `TO_OBJECT` sets an extra flag on the object,
a `TO_WEAPON` affect reaches the weapon flags in `value[4]`, and the modifier is felt only
while the object is worn. `bless`, `curse`, `fireproof`, and `remove curse` all take an object
target, and bless and curse each try to dispel the other's aura first. `poison`, `invis`, and
`detect poison` take one too: the first two store an affect, the third reads the food or
drink flag back.

The status cohort is ported and uniform: refuse when the target already carries the bit or
the affect, otherwise store the affect and say so to the target, with `Ok.` to a caster who is
somebody else. The cures (`cure blindness`, `cure disease`, `cure poison`) instead run a dispel
check rather than storing anything, so one failed save leaves the ailment alone.
`detect evil`, `detect good`, `detect hidden`, `detect invis`, and `detect magic` all last one
hour a level; `infravision` lasts two; `fly` lasts three more than the level; `giant strength`
and `haste` add one point of their attribute plus one at levels eighteen, twenty five, and
thirty two; `haste` halves its duration when cast on the caster and dispels a slow spell
instead of hasting; `refresh` restores movement; `invis` and `mass invis` set the invisible
shield bit; and `protection evil` and `protection good` exclude each other.

### The offensive family

Fourteen routines share one shape: build the damage, give the victim one saving throw against
the damage class, halve what survives it, then hand the result to `damage_old`. The differences
between them are all in the build:

| Spell | Damage |
| --- | --- |
| `acid blast` | `level d 12` |
| `lightning bolt` | a level ladder, silent below seventeen and rising a point every level to sixty four |
| `colour spray` | a level ladder between half and twice its damage rung |
| `flamestrike` | `(6 + level / 2) d 8` |
| `cause light` | `1d8 + level / 3` |
| `cause serious` | `2d8 + level / 2` |
| `cause critical` | `3d8 + level - 6` |
| `harm` | the victim's hit points less a d4, floored at twenty and capped at a hundred; a save halves it and caps it at fifty |
| `dispel evil` / `dispel good` | `level d 4`, or the victim's own hit points when those are the smaller of the two |
| `earthquake` | `level + 2d8` |
| `chain lightning` | `level d 6` a hop, one third on a save, losing four levels a hop |

Three of them do more than damage. `colour spray` casts blindness at half the cast level on a
victim who fails the save, so the same roll that doubles the damage also takes its sight.
`harm` reads the victim's own hit points, which makes it the one spell that is deadlier the
healthier its target is. `dispel evil` and `dispel good` turn on a caster of that alignment
instead of the target, protect the opposite alignment outright, and find a neutral victim not
worth the mana.

`earthquake` and `chain lightning` are the two spells that reach past one target, and both ask
`Fight.IsSafeSpell` about every occupant rather than about the named victim: the caster is
always spared, a pet or charmed monster is spared, and so is anyone a player may not touch
under the clan, tier, and level rules. `earthquake` gives a flying victim nothing at all while
still rattling everyone else in the area, and `chain lightning` grounds out through the caster
when it finds nothing left to arc to.

The two dispels share one ladder of thirty affects. `dispel magic` makes a single saving throw
first and does nothing at all if it fails, then walks the ladder, then tries the sanctuary
shield; `cancellation` casts two levels stronger, skips the saving throw, and refuses a target
the caster is not already allowed to affect. Each rung is a `check_dispel`, which means a
defeated rung still wears the affect down a level, so a persistent caster always wins in the
end.

### The weapon procs

A weapon's `value[4]` bits decide what it does beyond its dice, and the whole block runs at the
end of `one_hit`, gated on the attacker still fighting the same victim:

| Proc | Effect |
| --- | --- |
| poison | `saves_spell(level / 2)` or the victim is poisoned at `level * 3 / 4` for `level / 2`; a weapon carrying its own venom affect spends two levels and an hour of it per hit and announces when it runs out |
| vampiric | `1` to `level / 5 + 1` extra damage quietly, one point of alignment, and half the damage back to the attacker with no ceiling |
| flaming | `1` to `level / 4 + 1` extra damage and a fire effect |
| frost | `1` to `level / 6 + 2` extra damage and a cold effect |
| shocking | `1` to `level / 5 + 2` extra damage and a shock effect |

The three elemental procs hand off to `effects.c`, which does the rest. A cold sinks into the
victim's strength on a failed save, a fire blinds them with smoke, and a shock leaves them dazed
for at least twelve pulses. Each then offers every object the victim carries to the object form,
where a roll built from the effect's level, its damage, the object's own level, and its type
decides whether the thing survives: potions shatter, scrolls and potions burn, wands and staffs
overload, and a burning container spills what it held into the room. Acid and poison are not
ported, because nothing calls them yet.

### The elemental shields

`ice shield`, `fire shield`, and `shock shield` are one routine with three colours, and they set
a `ShieldFlags` bit rather than an `AFF_*` one, which puts them in `shielded_by` beside sanctuary
and the two protections. That matters because the reflection at the end of `one_hit` reads them
directly: when a blow lands on a shielded character, the attacker takes damage in return.

| Shield | Returns | Class |
| --- | --- | --- |
| ice | `5` to `15` | cold |
| fire | `10` to `20` | fire |
| shock | `15` to `25` | lightning |

Each fires on its own, so a character wearing two bites back twice, and none of them fires when
the attacker already carries the same shield, which is what keeps two shielded fighters from
trading the same damage forever. The damage goes through `damage_old` with the shield's own skill
slot, as the source's `skill_lookup` does, which also means a defender can parry or dodge a
reflected bite.

All three refuse a monster outright with `You failed.`, and they last `level / 6` hours. The gate
that made a shield melt away when the caster's class learned the spell above the hero level is
commented out in the source and stays out here.

### The clerical tail

Nineteen routines that make things, hand out small boons, or smite. Five of them create an object
from a limbo prototype, which is why they arrive together: `continual light` drops a light ball
or makes a carried object glow, `create food` drops a mushroom whose food and drink values come
from the cast level, `create spring` drops a fountain that lasts as many ticks as the level,
`create rose` puts a flower in the caster's hands, and `create water` fills a drink container,
twice as fast in the rain.

The rest are one sentence each. `control weather` nudges the barometer by `level / 3` dice of four
and lets the weather tick carry the change; `know alignment` picks one of seven lines from the
victim's alignment; `mass healing` casts the real heal and refresh on every occupant of the
caster's own kind, which is what keeps it off the monsters; `restore mana` gives back fifty one;
`ventriloquate` makes a named bystander appear to say something, and a saving throw decides who
sees through it; `quest pill` grants a quest point, which is now a saved counter; `farsight` and
`protection voodoo` are an affect and a shield bit.

Four of them hurt. `ray of truth` scales its damage by the square of the victim's alignment
shifted by 350, so it is harmless against the good and murderous against the black-hearted, and
it turns on an evil caster. `demonfire` burns and curses, and turns on any caster who is not
evil. `holy word` fills the caster's own faith with frenzy and blessing, strikes the opposite
faith with a curse and `level` dice of six, strikes everybody else with a weaker curse if the
caster is neutral, and costs the caster half their hit points and all their movement either way.
`energy drain` takes experience, half the victim's mana, and half their movement, and hands the
caster the hit points it rolled. `recharge` is the only spell that refills a wand or staff, and
the only one whose failure destroys the item.

### The travel spells

Seven routines move a character rather than change them, and they are the first in the port that
look for somebody anywhere in the world instead of in the room. Their target kind is
`TAR_IGNORE`, so no victim is resolved for them; they read the name the player typed from
`SpellContext.Argument`, which `cast` fills with everything after the spell's name.

| Spell | Effect |
| --- | --- |
| `pass door` | `AFF_PASS_DOOR` for `number_fuzzy(level / 4)`; movement already lets a phased character through a closed door, though never a no-pass one |
| `word of recall` | the temple for an alignment of zero or above, the dark temple below it; halves the caster's movement and refuses a no-recall room or a cursed caster |
| `teleport` | a room drawn at random, refused by a no-recall room, a summon immunity, a caster in a fight, or the victim's save at `level - 5` |
| `summon` | pulls the named character to the caster, and refuses safe, private, solitary, or no-recall rooms at either end, an aggressive or shopkeeping monster, a player who has refused summons, a character already fighting, and a clan that may not be dragged into another's war |
| `portal` | a one-way gate into the target's room for `2 + level / 25` ticks, paid for with a warp stone in the caster's hand |
| `nexus` | two gates pointing at each other for `1 + level / 10` ticks, so the pair is a way home as well as a way there |
| `locate object` | every object in the world, offered two percentage rolls, reporting the outermost container it sits in |

The gates are objects rather than effects. A portal carries its contract in its values:
`value[0]` is the charge count, `value[1]` its `EX_*` door bits, `value[2]` its `GATE_*` flags, and
`value[3]` the vnum it leads to. `enter` reads them, refuses a closed gate to anybody below knight
trust, a curse or a no-recall room to anybody below that trust, and a room that is private or
that the traveller cannot see; it then moves the traveller, brings the charmed followers through
after them, spends a charge, and lets a spent gate fade where it stands.

A portal drags followers exactly the way a door does, since `enter_exit` repeats the tail of
`move_char` with `enter_exit` in place of the recursive move: a charmed companion stands up if it
was lying down, refuses to be carried into a law room when it is an aggressive mobile, and
otherwise says `You follow $N.` and steps through. A gate carrying `GATE_GO_WITH` moves itself to
the far side before its followers look for it, so it carries nobody, which is what the source
does too.

### The affect tail

Ten routines rewrite a character's numbers or their position rather than their hit points. Eight
of them are one affect and two lines, and only two carry machinery of their own.

| Spell | Effect |
| --- | --- |
| `calm` | the whole room: no fight, hit roll and damage roll `-5` (players) or `-2` (mobiles) for `level / 4` |
| `sleep` | `AFF_SLEEP` for `4 + level`, position to sleeping; the save is made at `level - 4` and a victim three levels above the caster is immune |
| `slow` | dexterity `-1 - (level >= 18) - (level >= 25) - (level >= 32)` for `level / 2`; against a hasted victim it dispels the haste instead |
| `weaken` | strength `-level / 5` for `level / 2` |
| `stone skin` | armour class `-40` for `level`, no bitvector |
| `charm person` | `AFF_CHARM` for `number_fuzzy(level / 4)`, the victim made a follower; refused in a `ROOM_LAW` room |
| `faerie fire` | armour class `+2 * level` for `level`; the one offensive affect with no saving throw |
| `frenzy` | hit roll and damage roll `+level / 6` and armour class `+10 * (level / 12)` for `level / 3`; the god only grants it to the caster's own alignment |
| `change sex` | the sex shifted by a draw, for `2 * level` |
| `heat metal` | the victim's metal belongings burn, `level + 2` to save against entirely |

Calm is the only spell whose difficulty is measured from the room rather than from a target. It
adds up the level of everybody fighting, half for a player, and rolls that against
`4 * level - highest level + 2 * fighters`; an immortal's calm always works. It then walks the
room and abandons the whole spell the first time it meets an occupant that is undead, immune to
magic, already calm, berserk, or frenzied, which means a single immune bystander protects
everybody.

Heat metal walks the victim's carried objects. Each one is offered a roll of `1` to `2 * level`
against its own level and its own saving throw; a weapon that is already flaming is skipped, and
`ITEM_NONMETAL` and `ITEM_BURN_PROOF` stop the burn outright. A worn piece the victim can still
pull off is thrown to the floor for a third of a roll against its level, and one that stays on
hurts a great deal more. If nothing burned, the caster is told the spell had no effect.

### The two enchantments

`enchant armor` and `enchant weapon` are the only two spells that rewrite an object's
permanent affects, and both are one roll against a failure percentage built from what the
piece already carries:

| Term | Armour | Weapon |
| --- | --- | --- |
| Base | 25 | 25 |
| Per existing bonus | `5 * bonus^2` on armour class | `2 * bonus^2` on hit roll and on damage roll |
| Per other affect | 20 | 25 |
| Cast level | `- level` | `- 3 * level / 2` |
| Blessed | -15 | -15 |
| Glowing | -5 | -5 |
| Clamped to | 5 to 85 | 5 to 95 |

One percentage roll then decides everything. Under a fifth of the failure the piece is
destroyed; under a third it is stripped of every affect and every extra flag, and marked
enchanted so the prototype's list never comes back; at or under the whole of it nothing
happens; above it the piece is enchanted, and above `90 - level / 5` (the armour) or
`100 - level / 5` (the weapon) the enchantment is exceptional and the piece glows too.

A successful enchantment grants one point of armour class, or one point of both hit roll and
damage roll on a weapon, and two of each on an exceptional roll. A weapon roll past four makes
the weapon hum. The object's level rises by one, and never past the hero level.

The first time a piece is enchanted its prototype affects are copied onto the object and the
object is marked enchanted, which is the flag `equip_char` already reads: from then on the
object's own list is the whole truth, so a further enchantment cannot double the prototype's
bonuses.

### The bindings and the pets

Five rows remain in the spell table after the enchantments, and none of them is a blast:
`empower` turns a spell the caster knows into an object, and `resurrect`, `conjure`,
`animate`, and `floating disc` leave something in the world.

`empower` binds a spell into a blank potion or scroll, which is the only way to carry a spell
that is not on the carrier's own list. The item type follows the bound spell's target: anything
aimed at the caster or their group becomes a potion, everything else a scroll. Two mana charges
are paid, one for the empower and one for the bound spell, and each follows the source's ladder:
fifty flat when the caster is two levels away from learning the spell, otherwise
`100 / (2 + level - required)` with the spell's own minimum as a floor. That divisor is the same
expression the test uses, which is why the equality case has to be answered first. Binding
`empower` itself is refused. The finished item carries the cast level in `value[0]`, the bound
spell's slot in `value[1]`, an object level five below the cast, and the spell's name appended
to the prototype's short description.

The three pet spells share one creation path, because the source writes the same
`create_mobile` dance three times: spawn from a fixed vnum, charm it, gag its channels, brand
its description with the caster's name, put it in the room as a follower, and copy the caster's
alignment. Only the numbers differ.

| Spell | Mobile | Level | Hit points | Armour |
| --- | --- | --- | --- | --- |
| `resurrect` | 3174 | half the caster plus half the corpse | level times 15 | level over 6, 6, 6, 8 |
| `conjure` | 3181 | the caster's | level times 30 | level over 2, 2, 2, 3 |
| `animate` | 3175 | the prototype's | the prototype's | the prototype's |

`resurrect` and `conjure` mark the pet with `ACT_PET`, which is the bit the engine reads when it
decides whether a mobile follows its master out of the world. `animate` does not: it sets the
charm bit only, and it is also the only one that takes its keywords and both descriptions from
the object being animated rather than from the prototype. Every one of them refuses when the
caster already has a pet, because a character owns exactly one.

Two smaller oddities are kept. `resurrect` spills the corpse's contents on the floor before the
body is removed, so the loot is never lost with the pet. And the source rebuilds a long
description by stripping its last twelve characters, which is the length of `lies here.\n\r`, and
appending a new tail; the port does the same arithmetic, so a description that does not end that
way loses real text. `conjure` needs a demon stone held in the caster's hand, and every casting
spends one of its charges; a stone with none left flares and is destroyed instead of calling
anything up. An immortal needs no stone and spends nothing.

`floating disc` is the one object of the five: a container worn in the float slot, which is what
makes it portable, with ten pounds of capacity and five pounds per item per level of the caster
and a timer of twice the level less a random half.

### Pets

`ACT_PET` is read in six places, and a character owns exactly one pet at a time, held in
`Character.Pet` while the mobile points back through `Master` and `Leader`.

| Rule | What it does |
| --- | --- |
| The carry caps | `can_carry_n` and `can_carry_w` both return 0 for a pet, so a pet carries nothing of its own |
| `stop_follower` | A pet that stops following loses `ACT_PET`, has its timer reset, and is stamped with `hastimer`, which is the dust countdown from `char_update` |
| `nuke_pets` | Ends the pet outright: it stops following, the room hears `$N slowly fades away.`, and it leaves the world with what it carried. `extract_char` runs it, so a pet dies with its owner at quit, and `remove_obj` runs it when a demon stone comes off a player whose pet is the demon |
| The pet shop | `ROOM_PET_SHOP` turns `list` and `buy` into a view of the mobiles in the room one vnum up (New Thalos jumps 9621 to 9706 instead). A purchase charges `10 * level * level` through the haggle, refuses a second pet and a pet above the buyer's level, then clones the mobile with `ACT_PET`, the charm bit, and the three channel refusals, names it with the second word of the command, brands its description with `A neck tag says '{cI belong to <name>{x'.`, and makes it a follower |
| `goto` | The bare form, which walks to the recall point, drags the pet along; `goto <room>` does not. `transfer` never moves a pet, and `order` needs only the charm bit the shop sets |

The record is a nested body in the save document, captured and rehydrated by the same code the
staff mobile clone and the login path use. Two things are the source's own. A pet's inventory is
not written, so anything it picked up is gone at logout. And `fread_pet` in ROT 1.4 creates the
mobile and then leaves it in no room, pointing at nothing, so the source's own pets evaporate on
every login; the port completes the intent and rebuilds the follower, which is recorded as a
deviation rather than a rule. A document whose vnum the world no longer loads drops the pet and
keeps the login, the same way a missing object prototype drops an item.

Two rows complete the table and neither does what its name suggests. `general purpose` and
`high explosive` are two spells from `mega1.are` that fire a flat 25 to 100 and 30 to 120 points
of piercing damage with no regard for the cast level or the caster's hit points, halved on a
saving throw. `transport` is a bare `return` in the source behind a target kind no verb
resolves, so it is ported as the no-op it is and stays unreachable from `cast`.

### The breath weapons

The five breath rows are one routine in five costumes. The damage is built from the breather's
own hit points and a dice roll at the cast level, combined so neither can be wasted:

| Breath | Hit points | Hit-point share | Dice | Reaches |
| --- | --- | --- | --- | --- |
| `acid breath` | at least 12 | 1/11 to 1/6 | level d16 | the target |
| `fire breath` | at least 10 | 1/9 to 1/5 | level d20 | a cone |
| `frost breath` | at least 12 | 1/11 to 1/6 | level d16 | a cone |
| `gas breath` | at least 16 | 1/15 to 8 | level d12 | the room, including the breather |
| `lightning breath` | at least 10 | 1/9 to 1/5 | level d20 | the target |

With $p$ the hit-point share and $d$ the dice roll, the damage is
$\max(p + d/10,\ d + p/10)$.

What differs is how far the breath reaches. Acid and lightning are aimed at one victim. Fire and
frost are cones: the aimed victim takes the roll, everybody else in the room takes half, and the
room's floor loses half again to the elements. Gas takes no aim at all, walks the breather's own
room, and sours the floor at full strength, so the breather is a candidate for their own cloud.

Every breath has a saving throw, and the throw never changes what happens, only how much: a save
halves the damage and also halves the level the elemental effect is rolled at, so a saved breath
is both weaker and less likely to leave a lasting mark. The splash on a cone is a quarter rather
than a half when it is saved against, and it is thrown at two levels below the breath, because a
bystander is easier to shrug off than the person it was aimed at.

The element is applied through `Effects`, which is `effects.c`: cold, fire, and shock were ported
first, and acid and poison joined them for these spells. The two new ones are not the same shape
as the three. Poison keeps a blessed object outright where the others only discount it by five,
and ignores the no-purge flag entirely. Acid has no character half at all, and its object form
does not destroy armour but etches it: the piece is marked enchanted, one `APPLY_AC` affect is
deepened or added, and the wearer loses a point in each of their four armour values. Poison has
no such table at all: its only object form is food and drink, which it sours by setting
`value[3]`, where cold and fire destroy what they catch.

One quirk is kept because it is visible in play: a gas cloud spares mobiles that are already
fighting each other and catches the ones that are not, while the cones do the opposite, because
the source wrote one test with `==` and the other with `!=`.

### Identify

`identify` is the one spell in `magic.c` that makes no roll: every line it writes is a fact
read off the object. It prints the name, type, extra flags, weight in tenths of a pound, value,
and level, then one block chosen by item type:

| Item type | What the block reports |
| --- | --- |
| Scroll, potion, pill | The cast level and up to four spell names |
| Wand, staff | The charge count, the cast level, and the spell |
| Drink container | The colour and name of the liquid in `value[2]` |
| Container, pit | Capacity, maximum weight, `CONT_*` flags, and the weight multiplier unless it is 100 |
| Weapon | Type, damage as dice or as a range, and `WEAPON_*` flags |
| Armor | The four armour classes, pierce, bash, slash, and magic |

The clan owner and the class that may use it follow, then two apply loops. The prototype's
list is skipped when the object is enchanted, because an enchantment has already copied that
list onto the object and printing both would double every number. The instance's list prints
the remaining hours, or nothing when the affect is permanent.

Two asymmetries in the source are kept. The prototype loop has no `TO_WEAPON` case, so a weapon
apply written into an area file prints as `Unknown bit 5: <vector>`; the instance loop does have
one and prints the flags. And the weapon type words come from the spell's own `switch`, which
says `spear/staff` and `mace/club` where the `weapon_table` column the rest of the port uses
says `spear` and `mace`.

The names it needs live in `ObjectNames` (`item_type_name`, and the `liq_table` name and colour
columns) and `FlagNames` (extra, weapon, container, affect, immunity, resistance, vulnerability,
and shield bits).

## 6. Regeneration

Regeneration belongs to `char_update` on the tick phase (every 240 pulses, 60 s) and
applies only when `Position >= POS_STUNNED` (that is, not mortal, incap, or dead).
It is implemented in `Regeneration` for the formulas and `CharUpdate` for the
tick that drives them.

PC hit gain, before modifiers:

```
gain = max(3, con - 3 + level / 2) + class.hp_max - 10
```

Then:

| Modifier | Effect |
| --- | --- |
| Fast healing skill roll | adds `number * gain / 100` |
| Sleeping | no reduction |
| Resting | `gain / 2` |
| Fighting | `gain / 6` |
| Other positions | `gain / 4` |
| Hunger 0 | `gain / 2` |
| Thirst 0 | `gain / 2` |
| Room heal rate | `gain * heal_rate / 90` |
| Furniture | `gain * value[3] / 90` |
| Poison | `gain / 4` |
| Plague | `gain / 8` |
| Haste or slow | `gain / 2` |

The result is capped at `MaxHit - Hit`. Mana uses the same shape with
`(wis + int + level) / 3 * 2`, a meditation roll, and `mana_rate`. Movement uses
`max(15, level)` plus dexterity when sleeping or resting, then the same room,
furniture, condition, poison, plague, and haste modifiers.

NPC gains are simpler: `5 + level` for hit and mana, `level` for movement, with
multipliers for sleeping, resting, and fighting. `AFF_REGENERATION` doubles NPC
hit gain. Mobiles have no conditions, so hunger and thirst never apply to them.

Regeneration itself does not train anything: `char_update` in the source calls no improvement
hook, so a fast healing roll grants the extra hit points and nothing more. The improvement that
does exist is described under "Learning by doing" below.

After regeneration, `char_update` calls `update_pos` for characters at
`POS_STUNNED`, so a character who regenerates above zero stands up.

### Conditions and the light timer

Four counters in `pcdata->condition` drift each tick, and a new character starts
at 48 for full, thirst, and hunger and 0 for drink:

| Condition | Change per tick | Announcement |
| --- | --- | --- |
| drunk | -1 | `You are sober.` on reaching 0 from a non-zero value |
| full | -2, or -4 above medium size | none |
| thirst | -1 | `You are thirsty.` on reaching 0 |
| hunger | -1, or -2 above medium size | `You are hungry.` on reaching 0 |

Counters clamp between 0 and 48, and a counter of -1 is frozen for that
character. The hunger and thirst lines repeat every tick while the counter sits
at zero, matching the source. Mobiles and immortals are skipped.

The same tick burns one hour off a lit `ITEM_LIGHT` in the light slot: the charge
in `value[2]` falls, `a torch flickers.` is sent while five or fewer remain, and
at zero the room's light count falls, the object is extracted, and the holder and
the room are told the light went out.

### The idle timer and the void

`char_data.timer` is one field with two jobs. A player below immortal advances it
once a tick, and an abandoned pet counts down to dust on it as well.

| Timer | What happens |
| --- | --- |
| 12 | The void opens. The room is remembered in `was_in_room`, any fight is released, the room hears `$n disappears into the void.`, the player is told `You disappear into the void.`, is saved if above level one, and is moved to limbo |
| 30 | The player is remembered, and after the loop `char_update` runs `do_quit(ch, "")` on them |
| 6 (`hastimer`) | A pet that lost its master decays into dust and is extracted with what it carries |

Every input line calls `stop_idling` before anything is parsed, page and password
prompts included: the counter returns to zero, `was_in_room` is cleared, and the
room hears `$n has returned from the void.` An immortal never reaches the counter,
so staff are never collected; the source carries a second `IS_IMMORTAL` test that
pins the counter to zero but sits inside the guard that already excludes them, so
it can never fire.

The tick also dismisses the entering player's own alternates: `nanny` sweeps
`pcdata->dupes` through `get_char_mortal` and runs `force_quit` on any that are
already playing, which costs 25 experience for a connected fighter and 50 for an
incapacitated one, twice that for a link-dead copy. Until a line arrives, a tell to
a player whose link has gone is held in their tell buffer rather than lost.

One branch of `char_update` is not ported. The wander-home test reads `ch->zone`,
and nothing in ROT 1.4 ever assigns that field anything but NULL: `char_to_room`
does not touch it, `alloc_perm` hands out zeroed memory, and the only three writers
clear it. The branch cannot fire and is recorded as dead code rather than given a
home-zone concept the source does not have.


### Travel cost

Walking charges movement points from `movement_loss[]` in `const.c`, indexed by
sector type and clamped at `SECT_MAX - 1`:

| Sector | Cost | Sector | Cost |
| --- | --- | --- | --- |
| inside | 1 | water (swim) | 4 |
| city | 2 | water (no swim) | 6 |
| field | 2 | unused | 1 |
| forest | 3 | air | 6 |
| hills | 4 | desert | 10 |
| mountain | 6 | | |

The cost for one step is `(loss[from] + loss[to]) / 2`. Flying or haste halves
it, slow doubles it, and a character whose movement points are below the cost
sees `You are too exhausted.` and stays put. Only players pay; mobiles move for
free.

### Moveable exits and the chain

A gate is an object rather than an exit. It is an `ITEM_EXIT` whose keyword list is `exit
<direction>` and whose short description is the bare direction word, so `north` answers to it,
and whose `value[0]` is the room it leads to. Three readers make one work:

- `exits` and the `[Exits:]` line list the direction a gate stands for when the room has no exit
  there, which is how the chain gate appears at all.
- Walking a direction the room has no exit for runs `enter_exit` when an object answers to that
  word, so `down` in the chain room steps through the gate. This only happens when nobody is
  reading quietly, which is why a mobile never walks into one.
- `enter <gate>` is a different routine over a different object type: that is `do_enter`, the
  portal spell's `ITEM_PORTAL` gate, which carries a charge count and gate flags. A gate has
  neither, so `enter` will not take you through one.

`enter_exit` charges the same average sector cost `move_char` does but not the guild-room refusal,
and it charges one round of lag where a walk charges none, so a gate is a way past a locked door
rather than a free step. Its departure line names the gate (`$n leaves $p.`) instead of a
direction, and its follower chain recurses into itself rather than into `move_char`.

`randomize_entrances` is what builds them. It has two branches and three callers:

| Branch | Runs when | What it does |
| --- | --- | --- |
| clan halls | the boot pass, or `randclan` | rebuilds one reciprocal gate pair per hall |
| the chain | the boot pass, or the tick | drifts the chain to a random neighbour |

The clan branch asks for a hall with no exit in the drawn direction and a landing room that keeps
both its own door and its evil-aligned twin clear, and refuses a landing that is private, safe,
solitary, implementor only, gods only, heroes only, newbies only, lawful, nowhere, or locked. All
fifteen rows of the shipped `clan_table` point at the altar, so in practice `randclan` still moves
nothing; the branch exists for a builder who gives a clan a hall.

The chain branch runs only for room 7914 in `redferne.are`, gives up half the time, and moves the
chain one room. It reads the current room out of the `exit down` gate in 7914, draws a door from
0 to 3 that leads into the castle's own rooms (3100 to 3141 except 3106, 3110, 3114, 3137, and
3138, plus 3270 to 3273, 3144, and 3255), announces `The chain drifts off to the <direction>.` to
the room it leaves and `A chain drifts in from the <opposite>.` to the room it reaches, rebuilds
the gate in 7914, and drops the chain object in the new room. The `chain` room number also makes
`look` append the huge black iron chain sentence to whichever room it is hanging over, which is
the only trace a player who is not standing in it ever sees.

Two of the source's loops here are unbounded, because they keep drawing until the data satisfies
a filter that a sparse vnum space may never satisfy. The port bounds both and gives up instead.

## 7. Equipment

### Wearing an object

`equip_char` does three things in order, and `unequip_char` undoes each of them exactly.

1. The armour contribution is subtracted from the four armour slots. Only `ITEM_ARMOR`
   contributes, and the slot decides the multiplier: a body covering counts triple, a head,
   about-cloak, or face covering double, and everything else face value, all read out of the
   object's own `value[AC_PIERCE]` through `value[AC_EXOTIC]`.
2. The wear slot is taken.
3. Every affect the object carries is applied to the wearer, through the same
   `affect_modify` the spells use, so a ring of strength raises the attribute and a cursed
   sword lowers the saving throw. An enchanted object skips its prototype's list, because the
   instance list is then the whole truth.

Two lists exist for a reason. The prototype's affects are shared by every copy of an object,
so a sword from a reset is affected the same way as any other. The instance list is where a
spell writes, so blessing one sword in a stack does not bless the others.

Removal re-checks the flag bits with `affect_check`, which is what keeps a bit alive when a
second source still provides it, and a lit light adjusts the room's light count on the way in
and out.

Three rules sit around that core. An object flagged `ITEM_QUESTPOINT` pays a quest point as it
is put on, clearing the flag and telling the wearer and the room. A shield cannot be worn while
a two-handed weapon is wielded, and a two-handed weapon cannot be wielded while a shield or a
second weapon is held, unless the class is exempt: mage and wizard always are, and cleric,
priest, and strider stop being refused at level 50, 25, and 50. An exempt character levitates
the piece in front of them instead of wearing it. Finally, `affect_modify` ends with a weight
check: when a strength change leaves the wielded weapon heavier than `wield * 10`, the weapon
is dropped on the floor and both the holder and the room are told.

### Item decay

`obj_update` runs on the same tick as `char_update`, after it. Each object ages twice.

An affect on the object counts its duration down, and one tick in five also drops its level,
which is how a curse cast by a low caster weakens before it goes. At duration zero the skill's
`msg_obj` line is sent once per run of the same spell, so `blessed` tells the holder
`a long sword's holy aura fades.` and the room as well when the object floats. A negative
duration never expires.

The decay timer comes next, and only objects with a positive timer are touched at all, which
is why reset stock never rots. When the count reaches zero the object says its last line:

| Item type | Line |
| --- | --- |
| fountain | `$p dries up.` |
| corpse (player or mobile) | `$p decays into dust.` |
| food | `$p decomposes.` |
| potion | `$p has evaporated from disuse.` |
| portal | `$p fades out of existence.` |
| floating container or pit | `$p flickers and vanishes, spilling its contents on the floor.` |
| floating container or pit, empty | `$p flickers and vanishes.` |
| anything else, containers included | `$p crumbles into dust.` |

The line goes to whoever holds the object, and to the room as well when it is floating. A
shopkeeper is the exception: the keeper says nothing and banks a fifth of the object's cost in
silver, which is how shop stock disappears without the customer watching it crumble.

Two cases leave something behind. A player's corpse and a floating container spill their
contents, into the container that held the dead object if there was one, otherwise into the
holder's room if it was floating or the holder's pack if it was worn, otherwise into the room
it lay in, and only then into nothing. Everything else takes its contents with it, recursively,
which is the second loop in `extract_obj`.

## 8. Communication

Five checks decide whether a channel message goes out, and they run in this order, because
that is the order the player experiences:

1. Quiet mode refuses the speaker: `You must turn off quiet mode first.`
2. A revoked channel refuses the speaker: `The gods have revoked your channel priviliges.`
3. A mortal sending one of the two screened words is refused.
4. A mortal in the corner room is refused, whatever they say.
5. Speaking a channel clears the speaker's own off bit, so talking turns it back on.

An empty argument toggles the listener bit instead and still costs the channel's lag,
`max(2, 9 - level)` pulses. A shout is the exception: it costs a combat round and its toggle
is free.

Delivery is a walk of the world list. Every row skips mobiles, skips the speaker, and skips
anyone carrying that channel's `COMM_NO*` bit or `COMM_QUIET`. A tell is the only message with
a private address, so it alone can be held: an away or fighting recipient stores the line in
`Character.BufferedTells` and `replay` drains it, which is what `afk` counts.

The ranges are the reason the three spoken verbs stay apart:

| Verb | Reaches | Lag | Refusals |
| --- | --- | --- | --- |
| `emote` | the room | none | emotions off |
| `yell` | the area | none | shouts off, corner |
| `shout` | the world | one combat round | shouts off, corner |

A tell also sets the recipient's reply address, which is the only thing `reply` reads.

### Groups and followers

Following and grouping are two different links, and the source keeps them apart:

| Link | Field | Set by | Meaning |
| --- | --- | --- | --- |
| follow | `Character.Master` | `follow`, `charm person` | this character obeys that one |
| group | `Character.Leader` | `group` | this character shares that one's rewards |

A group is a star. Every member points at the leader and the leader points at itself or at
nothing, so `is_same_group` resolves both sides and compares the two. That single rule is what
the kill reward, `gtell`, `mass invis`, coin splitting, and the loot rights in `get` already
read.

Following is what makes a mobile obedient: `order` only reaches a follower that is charmed and
only from its own master, and it re-runs the line as that follower, so the follower's own
permissions decide whether anything happens. A charmed follower that stops following loses the
charm, which is why `stop_follower` strips the affect rather than only clearing the link.

Following is also what makes a mobile move. The tail of `move_char` walks the room the mover just
left and drags every occupant whose `master` is the mover, in this order:

1. A charmed follower below `POS_STANDING` runs `do_stand` first, so a sleeping companion is on
   its feet before the door closes behind it. An uncharmed follower gets no such help and is left
   where it lies.
2. A follower that is still not standing, or that cannot see the destination, stays behind.
3. An `ACT_AGGRESSIVE` mobile is refused a `ROOM_LAW` destination: the mover reads
   `You can't bring <follower> into the city.` and the mobile reads
   `You aren't allowed in the city.`, and it stays where it is.
4. Anyone left says `You follow $N.` and runs the same `move_char` with the follow flag set and
   quiet clear, so its own arrival echoes and its own followers resolve in turn.

The whole loop is skipped when the move finished in the room it started from, which is the
source's "no circular follows" guard: without it, two rooms joined in both directions would
bounce a follower back and forth for ever. `enter_exit` carries the same loop with itself in place
of the recursive move, so a gate drags followers the way a door does.

Three events break the web, and all three go through `Followers`:

- `follow` on a new master stops the old follow first.
- `nofollow` sets `PLR_NOFOLLOW` and releases everyone attached, so the flag protects the
  player from the next asker and the release takes effect at once.
- Death, in `raw_kill`, releases the dying character's own master, its followers, and its
  group, whose members each become their own leader rather than being dissolved.

### Clans

A clan is an index into `clan_table`, held on the character as `Character.Clan`. Row 0 is the
clanless entry, row 1 is `loner` (the only independent clan a player can be put in), row 2 is
`example`, rows 3 to 13 are placeholders, and row 14 is `rot` itself. A row carries the death
room, the hall entrance, the pit vnum, and two flags: `independent`, which excludes a character
from the clan channels, and `pkill`, which decides whether the clan may fight other players.

Three fields describe a character's place in a clan, and they are set independently:

| Field | Set by | Meaning |
| --- | --- | --- |
| `Character.Clan` | `guild`, `member`, a login document | the clan they belong to |
| `Character.Clead` | `clead`, and `member` for the leader | the clan they lead |
| `Character.Invited` | `member`, an invitation from a leader | the clan awaiting their answer |

`is_clan` is a zero test on the first, `is_clead` a zero test on the second, so a character can
lead a clan they are not in and nothing in the source prevents it.

Two channels hang off the clan table. `clan` is the `{F` channel and reaches the members of the
speaker's own clan; it is the only channel with no lag and no profanity screen. `cgossip` is the
`{E` channel and reaches every clan at once plus the immortals, and it does screen the two words
the public channels screen. Both refuse a clanless mortal, and both are toggled by an empty
argument, which sets `COMM_NOCLAN` or `COMM_NOCGOSSIP` and silences the listener.

Equipping also reads the clan. An object whose prototype carries a clan index can only be worn
by a member of that clan, and one carrying a class index only by that class; an immortal passes
both, and a mobile has neither to compare. A piece the wearer may not use is zapped off and
dropped rather than equipped, which is the source's `equip_char` behaviour.

The runtime roster of `clans.c` does not exist in practice. `load_clanlist`, `save_clanlist`,
and `update_clanlist` all skip a clan whose extended name reads `Unused`, and every row of
`clan_table` carries exactly that, so no roster is ever loaded, no `<clan>.cln` file is ever
written, and `do_clanlist` prints its frame with no clan rows, no member counts, and no leader
names. The port keeps no roster either, and `clan list` prints the frame.

## 9. Currency

Three tiers, no copper:

```
1 platinum = 100 gold = 10,000 silver
1 gold     = 100 silver
```

`Normalize` carries silver into gold and gold into platinum so each field stays
below its base. Carried weight includes coin:

```
carry_weight = object_weight
             + silver / 10
             + gold * 2 / 5
             + platinum / 100
```

MobProgs see money as `gold + silver * 100`. Shop and trainer costs are
deducted through the currency helpers, never by editing fields directly.

### Shops

A shop is a row in the area's `#SHOPS` block, keyed by the keeper's mobile vnum, and the world
indexes those rows so any mobile can be asked whether it trades. Price is a chain of
multipliers and nothing else:

```
buy   price = item cost * profit_buy / 100
sell  price = item cost * profit_sell / 100, only if the item's type is one the shop buys
```

A shop that already stocks a matching item pays three quarters for another, or half for one it
has an unlimited line of. A wand or staff is finally scaled by the charges it has left. The
bucket loop is why a shop's offer falls twice when a player sells the same sword twice.

`buy` and `list` read the keeper's own inventory: a line marked `ITEM_INVENTORY` is unlimited
and is cloned on purchase, and anything else leaves the shelf. `sell` puts the item into that
inventory, merging it with an identical twin, and gives it a decay timer of 50 to 100 ticks so
unsold stock eventually rots. A keeper who cannot afford the offer says so rather than paying
what they do not have.

`buy` also gates on level: above 19 for a class below the tier boundary, above 27 for one at or
above it, and only when the item is above the buyer's own level. The count has to be written
`buy 3*sword`, because `mult_argument` only carries a count on the asterisk form.

A shopkeeper is protected from attack in `is_safe` before any other mobile rule applies.

## 10. Entity graph

The world is a cyclic object graph, not a tree:

- `Character.Fighting` and `Victim.Fighting` point at each other.
- `Character.InRoom` and `Room.People` point at each other.
- `Character.Master` points at the character being followed, and `Character.Leader` at the
  group leader, which is why both sides of a party have to be walked as a whole.
- `Object.CarriedBy` or `Object.InRoom` and the owner's content list point at
  each other.
- `Affect` lists hang off characters and objects.

C# collects these cycles. The port does not need manual reference clearing, but
it must never expose the graph to two threads at once. Every mutation happens
on the pulse loop; readers outside the loop receive immutable snapshots.

## 11. Time and area resets

### The clock and the weather

`weather_update` runs first in the tick's own work, so one real minute is one game hour. It advances
`WorldTime` and then walks the weather:

| Hour | Sun phase | Line |
| --- | --- | --- |
| 5 | daylight | `The day has begun.` |
| 6 | dawn | `The sun rises in the east.` |
| 19 | dusk | `The sun slowly disappears in the west.` |
| 20 | night | `The night has begun.` |

The sun phase is what `room_is_dark` reads, so an outdoor room becomes dark at dusk on its
own. A day is 24 hours, a month is 35 days, and a year is 17 months, which is a little under
four real hours from the first month of year zero to the next.

The barometer is a bounded random walk. Each hour it takes a step of `diff * dice(1, 4)` plus
and minus two `dice(2, 6)` rolls, clipped to plus or minus twelve, and the pressure is clipped
to 960 through 1040. `diff` is minus two above 1015 in the first nine months and above 985 in
the last eight, so the second half of the year is stormier. The sky follows thresholds:
cloudless clouds over below 1010 on a one in four chance per hour and always below 990, cloud
turns to rain below 990 on a chance and always below 970, rain turns to lightning below 970,
and everything clears again above 1030 or 1010 depending on the state.

Every line goes to awake players standing outdoors. A sleeping character, a character under a
roof (`ROOM_INDOORS`), and a mobile hear nothing, which is the source's `IS_OUTSIDE` and
`IS_AWAKE` pair.

The port starts at six in the morning on the first day of the first year rather than seeding
from the host clock, so a restart never changes the world's date or its sun phase. `time` and
`weather` report the clock and the sky, and a shopkeeper's opening and closing hours are read
off it.

### The player clock

The game clock is the world's, and the player clock is the host's. Three numbers make it up,
all of them on the character:

| Field | Meaning | Saved |
| --- | --- | --- |
| `Played` | whole seconds banked by earlier sessions | `Plyd` |
| `Logon` | host time at which this session began | no |
| `LastLevel` | played hours at the most recent level change | `LLev` |

Elapsed time is `Played + (now - Logon)`, and every reader recomputes it rather than storing
it, which is why a save never has to touch the in-memory totals. `Logon` is stamped when the
character is attached at login, the equivalent of `clear_char` setting it as the struct is
allocated. `Played` is only raised when the character file is written, so two saves in one
session write the same total twice instead of counting the gap twice.

`score` reports the age as `17 + elapsed / 72000`, so twenty hours of play is one year and a
character starts at seventeen. `stat` reports all four numbers, the age, the played hours, the
last level stamp, and the idle timer, on one line. `advance_level` and its quiet counterpart
both stamp `LastLevel` from the elapsed hours before they roll anything, so a level changes the
stamp as well as the vitals.

`APPLY_AGE` reads as though it should shift the age and does not: `affect_modify` is a bare
`break` for that location, and the port keeps the same no-op.

### The tick and the noon rollover

The tick is one pass of `update_handler` at 240 pulses, sixty seconds, and it runs in a fixed
order: the `TICK!` line to the staff who asked for `ticks`, then `weather_update`, `char_update`,
`obj_update`, and finally the chain drift. The staff line names nobody, so it reaches every
subscriber, including a staff member who is the only one online.

Separately from the game's own clock, `count` watches the **host** clock. ROT 1.4 keeps a file
static, `is_pm`, and every `count` sets or clears it; the one moment it is cleared after having
been set is the crossing back past noon, and that crossing is the only noon housekeeping the
server has:

1. The peak player counter resets to zero.
2. The stale notes go, through the ten day sweep described with the boards.
3. The clan hall gates are reshuffled.

Because it hangs off a player typing `count`, the rollover is a side effect of the report rather
than a scheduled job: a server nobody queries never rolls over, and a server that starts in the
afternoon misses that first day. Both are the source's behaviour. The housekeeping runs once per
crossing rather than once per call, so an afternoon of `count` calls does nothing at all.

### Area resets

`area_update` runs on the area phase (480 pulses, 120 s). Each area has an
`age` counter:

1. Increment `age`. Skip while `age < 3`.
2. Reset when `!empty && (playerCount == 0 || age >= 15)`, or when
   `age >= 31`.
3. After a reset, set `age` to a random value 0 to 3. The school area is set to
   13 and the clan area to 11, so they repop sooner.
4. An area with no players is marked `empty` after a reset.

At 120 s per area pulse, `age >= 15` is 30 minutes and `age >= 31` is 62
minutes. A reset is announced to the staff on the resets channel as
`<name> has just been reset.`, which nobody hears on the boot pass because no session
is attached yet.

### Applying the reset block

`AreaReset.ResetRoom` walks `room.Prototype.Resets` and keeps three pieces of
state the source keeps: `last` (the object most recently created), `lastMob`
(the mobile most recently created), and `level` (that mobile's level).

| Letter | Meaning | Notes |
| --- | --- | --- |
| `M` | Spawn a mobile | Global and per-room instance limits; a dark room gives the mobile infrared; a pet shop gives it `ACT_PET`; level is clamped one below hero |
| `O` | Spawn an object | Skipped while the area has a player or the room already holds that prototype; level is `min(fuzzy(level), 100)` and cost is zeroed |
| `P` | Fill a container | The container is found by scanning the world for the prototype; the flag limit of `-1` means 999 and any value above 50 means 6 |
| `G` | Give to the last mobile | Needs `last` and `lastMob`; the object lands in the mobile's inventory |
| `E` | Equip the last mobile | Same conditions, then `Wear` puts the object in the reset's wear slot |
| `D` | Set a door state | Parsed and applied when doors become mutable; currently a no-op |
| `R` | Shuffle up to four doors | Random permutation of the first `arg2` exits |

Exit flags are restored from `Prototype.ExitInfo` after the letters run, in both
directions, so a door closed by gameplay opens again on reset.

### Room darkness

`RoomIsDark` mirrors `room_is_dark`: a lit room is never dark, the dark flag wins
next, indoor and city rooms are never dark, and otherwise the sun decides.

### Mobile movement

`mobile_update` runs on the mobile phase (16 pulses, 4 s). The source applies
five rules in order, and the first two are gates rather than actions:

1. The mobile is examined when it is a non-player, is in a room, is not charmed,
   and either its area is empty or it carries `ACT_UPDATE_ALWAYS`.
2. It runs its special procedure, if it has one, and a true answer ends its
   pulse there. This is the gate that runs before the standing test, so a
   sleeping dragon still breathes.
3. A mobile that is not standing is done for the pulse.
4. A scavenger takes the highest-cost takable object in the room once in 64
   attempts.
5. The wander check fails seven times in eight; on success a five-bit roll picks
   door 0 to 31, and anything past the sixth door is discarded. The exit must be
   open and its destination must not carry `ROOM_NO_MOB`, and `ACT_STAY_AREA`,
   `ACT_OUTDOORS`, and `ACT_INDOORS` constrain the destination further.

`ACT_SENTINEL` mobiles fail the wander rule at its first test, and the move
itself goes through the command layer's `MovementCommands.Move`, the same
`move_char` port a player uses, so the room echoes match.

### Special procedures

A mobile with a procedure behaves like its prototype says rather than like a
wanderer. The binding comes from the area's `#SPECIALS` block: `WorldAssembler`
reads every block in the corpus, resolves each name through `SpecFuns.TryLookup`,
and stamps a `SpecFun` on the prototype. The 62 listed areas name 532 mobiles,
and every name resolves.

| Procedure | What it does |
| --- | --- |
| `spec_breath_any`, `_acid`, `_fire`, `_frost`, `_gas`, `_lightning` | Breathes at whoever is fighting it; the gas breath takes no aim |
| `spec_cast_adept`, `_cast_clan_adept` | Blesses or heals a passing player, the clan version at half level and for its own clan only |
| `spec_cast_cleric`, `_cast_mage`, `_cast_undead` | Picks a spell its level allows and casts it at whoever is fighting it |
| `spec_cast_judge` | Casts `high explosive`, and nothing else |
| `spec_executioner`, `spec_guard` | Yells at a twitted player and attacks; the guard falls back on the most evil fighter in the room |
| `spec_fido` | Eats one non-player corpse per pulse, spilling what it held |
| `spec_janitor` | Picks up one piece of trash |
| `spec_mayor` | Walks a fixed route, opening and closing the city gate at six and twenty |
| `spec_poison` | Bites its opponent and casts `poison` |
| `spec_thief` | Lifts gold and silver from one player in thirty-two |
| `spec_nasty` | Backstabs a slightly stronger player, then robs and flees the fight |
| `spec_troll_member`, `spec_ogre_member` | Picks a fight with the other group, unless the watch is in the room |
| `spec_patrolman` | Breaks up a fight, blowing a whistle that carries across the area |
| `spec_dog_pee` | Relieves itself on a player |
| `spec_boaz` | Talks, and only sometimes |

Two of the twenty-five are never assigned by the shipped corpus:
`spec_boaz` and `spec_cast_clan_adept` wait for the OLC editor.

The procedures live in the command layer because almost all of them act, cast,
or swing, while the identity lives in `RotMud.Core.Domain` so a prototype stays a
plain record. The three stateful oddities are recorded rather than tidied:

- **The mayor's walk is shared.** The source keeps the route, the position on it,
  and the moving flag in `static` variables, so every mayor advances one counter.
  The port keeps that state on the world, which gives each test a fresh mayor and
  keeps two servers in one process apart.
- **`spec_boaz` talks to itself.** Its first roll is a gate dressed as a message
  assignment: seven rolls in ten abandon the procedure before it says anything.
- **The adepts' tenth roll returns false.** A roll of nine casts `heal` and then
  falls out of the switch, so the heal lands and the mobile still gets its wander
  roll afterwards.

A procedure speaking to the whole room uses `TO_ALL`, which the port gained with
these: the source's target switch skips recipients only for the four narrower
targets, so `TO_ALL` reaches everybody, the speaker and their mark included.

### The jukebox

`music.txt` sits beside the area files and is read once at boot. A record is an
artist to a tilde, a title to a tilde, one lyric line per line of the file, and
then a line holding a single tilde. A record whose first character is `#` ends the
file. The source stops at 20 songs and 100 lyric lines a song, and so does the port.
Blanks are skipped before every token, so a blank line can never become a lyric.

The shipped file holds sixteen songs, and the shipped corpus holds one jukebox,
object 3200 in Midgaard.

A jukebox carries its state in its five values:

| Slot | Meaning |
| --- | --- |
| `value[0]` | How far into the current song the box has got, or -1 before the title |
| `value[1]` | Song table position of the song playing |
| `value[2]` to `value[4]` | The three songs queued behind it |

`create_object` arms all five to -1, which is what makes an unplayed box readable
as idle rather than as playing song zero from line zero.

`play <prefix>` queues a song whose title starts with what was typed, `play list`
prints the titles two to a row, `play list artist` prints artist and title, and
`play loud <prefix>` queues on the world channel instead of the box. Three source
behaviours are deliberate:

- `play list word` filters nothing. `one_argument` consumes the word and only
  `list artist word` leaves a prefix behind to match.
- A box announces its artist and title on the pulse after the song is queued, then
  gives one lyric line every six seconds.
- A finished song scrolls the queue forward one slot rather than clearing it,
  which is how the next song starts without anything copying the queue by hand.

`PULSE_MUSIC` is 24 pulses, six seconds. `MusicHandler` runs on that phase: one
line for the world channel, then one line for each playing box. The channel
reaches every player without `COMM_NOMUSIC` or `COMM_QUIET`; a room echo about a
box only reaches occupants who are at least resting, because it goes through
`act` rather than `act_new`.

### Measuring a blow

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

### Voodoo dolls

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

## 12. Stealth and theft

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

### Reading a command line

A line is rewritten before it is interpreted, and the rewrite happens once:

1. A character with a prefix gets it prepended, unless the line starts with `prefix`.
2. A player with aliases gets the first word replaced by its substitution, unless the line
   starts with `alias`, `una`, or `prefix`.
3. The rewritten line is trimmed, `AFF_HIDE` is cleared, and the command table is scanned.

Neither step recurses, so an alias that expands to another alias stops after one replacement.
The prefix is also written after every prompt, which is why one string serves both jobs: a player
who sets `tell thoth` is reminded what they were doing and saves the typing.

`forget` is the other half of a line: it keeps up to five names, and the channel broadcast
delivers nothing from a speaker a recipient has forgotten. The source spells that check out in
each of `do_ooc`, `do_gossip`, `do_qgossip`, `do_grats`, `do_quote`, and `do_ask`; the port puts
it in the one shared channel loop.

### Colour

Three things decide what a player sees. `PLR_COLOUR` turns the brace transform on at all. The
stored `Color` selection is applied after every reset, so a player can pick a terminal colour
without a colour code in every string. The twenty-two per-channel overrides then win over a
channel token's built-in colour, with zero meaning "use the channel's own colour". The overrides
live on the character rather than in the writer, because the writer runs per message and a
palette rebuilt per message would be twenty-two bytes of garbage each time.

### Emotes

An emote is a line one player writes and everybody in the room reads slightly differently. Two
courtesies apply, and both live in the per-observer rewrite:

- A name in the text becomes `you` for the person it names.
- A name followed by `'` becomes `your`, and a name followed by `s` swallows the `s`, so a plural
  reads as one.

`pmote` expands the line through `act`, which is what turns `$n` into the speaker's name for
each reader; `smote` sends it verbatim, which is why it insists the speaker's own name appears.
Neither reaches a mobile, because the source skips every occupant without a descriptor and a
mobile in this engine has none.

`pose` is the other kind of emote: a fixed line from `pose_table`, chosen by a band no higher
than the character's level so a low-level character cannot show off a high-level pose, and a
class slot that folds the second half of the class list onto the first.

### Tracking

Every step a character takes is written into a twenty-entry ring on the character, replacing
the oldest entry. Movement writes it on the way out of a room; a recall writes the room it left
with a zero destination, because a recall is not a step through an exit. That zero is load
bearing: `track` walks the ring for an entry whose source room is the tracker's room, matches
the destination against each exit, and reports a direction. An entry with no matching exit is
the source's `$N seems to have vanished here.`, which is what a recall leaves behind and what
makes a recall untraceable.

The search is two passes: every player in the world first, then mobiles in the same area only,
because a mobile is worth reporting from inside its own area. Both passes cost movement. A
failed roll costs half a step and reports no tracks, so a hunt is never free.

`peek` is the other awareness skill and is deliberately loud: a victim who can see the peeker
is told `$n peers intently at you.` before the roll resolves. The roll only decides whether the
inventory is listed.

### Recall

`recall` picks a destination in this order: a clan hall, unless the clan's hall is the altar;
the evil temple for an evil-aligned character, the ordinary temple otherwise. A character with
no destination, a room flagged `ROOM_NORECALL`, or the curse affect at or below hero level is
refused. Recalling out of a fight costs experience and, for a player who was the aggressor
against another player, a quarter of their hit points. The pet recall is a recursive call with
the pet as the actor, which is how a pet inherits its master's hall and temple.

### Off-hand weapons

`second` wields a second weapon in `WEAR_WIELD_SECONDARY`. The refusals, in source order: the
object is not carried, it is not a weapon with the wield flag, a shield is worn, an item is
held, the level is past the class ceiling, no primary weapon is wielded, either weapon is
two-handed, the off-hand is heavier than the primary, or the character cannot carry the extra
weight. A successful wield prints a confidence line drawn from the product of the weapon skill
and dual wield, halved.

`envenom` covers food, drink, and edged weapons. Food takes a poison marker and cannot be
blessed or fireproof; a weapon takes a `TO_WEAPON` affect carrying `WEAPON_POISON` and must not
be blunt, already special, or already envenomed.

### The command table dumps

`commands` and `wizhelp` are one walk over the ordered table with two gates, and both read the
`show` column that every row carries:

- `commands` keeps a row whose level is under hero, at or under the reader's trust, marked shown,
  and either first tier or available to a classed or heroic character.
- `wizhelp` keeps a row marked shown and at or under the reader's trust, when it is either
  immortal-only or second tier.

Names print twelve wide, six to a row. Because a row's `show` column is what decides presence,
`recall` appears in `commands` while its `/` alias does not, and the immortal rows stay out of
the mortal dump no matter how the reader's trust compares.

`areas` is a different shape: it halves the loaded area list and prints index `i` beside index
`i + half`, so reading order runs down each column. The half is a floor division, which means an
odd count silently drops the final area, and every brace in the assembled row becomes a bracket,
so a credit string carrying colour tokens prints them literally.

### Staff travel

`at` and `goto` share a location search: a room vnum, then a visible character anywhere in the
world, then a visible object anywhere in the world. `at` runs a level 104 row, so a builder who
is not an immortal can still try a line against a room they are not in; it moves the character,
dispatches the rest of the line through the interpreter, and moves them home only when the
character is still in the world, because `at <room> quit` removes them. `goto` is immortal only,
stops any fight on the way out, refuses a private room that already has more than one occupant,
and prints the arrival line to the room it lands in before looking.

Both print the plain swirling mist lines. The customised pair comes from `poofin` and `poofout`,
which are not ported, so the port leaves the hook where the source has it.

### Service counters

`heal`, `repent`, and `curse` are the paid services, and all three run the same path with
different tables:

1. Find the shopkeeper in the room by its act flag: `ACT_IS_HEALER` for the healer,
   `ACT_IS_PRIEST` for Thoth's priest, `ACT_IS_SATAN` for Belan's.
2. With no argument, have the shopkeeper recite the price list. With an argument, match its
   first word against the command's own table, first match wins.
3. Refuse when the purse cannot cover the price, charge `PULSE_VIOLENCE` of lag, take the coins,
   have the shopkeeper utter the words, and then hand the spell to the shopkeeper at the
   shopkeeper's level. The priest's power does the healing, not the buyer's.
4. A spell service is refused to the wrong alignment. The `align` word is exempt from that test,
   because it is not a prayer: it moves alignment by two hundred in the priest's direction, caps
   at the thousand mark, and drags the buyer's pet along.

Two asymmetries in the source are kept on purpose. `curse` compares the price against gold and
silver only, so a purse of platinum buys nothing from Belan even though `heal` and `repent` count
it. And the voodoo service always takes the cheap branch, charging a fifth and reporting that no
doll names the buyer, because nothing in this world is a voodoo doll.

`compare` is the other side of the same shopkeeper logic: it scores armour as the sum of its
three value slots and a weapon as its damage, and with one argument it compares against the
first worn object of the same type that shares a wear flag other than `ITEM_TAKE`. That flag test
is what stops a sword being compared against a hat.

### Training and the group table

Three currencies buy knowledge, and they are not interchangeable without a trainer:

- A practice buys a percentage of a skill the character already knows, through `practice`.
- A training session buys a vital, through `train`.
- A training session also buys a whole group or a single skill, through `gain`.

`gain` needs a mobile carrying `ACT_GAIN` in the room. Its four fixed words move value between the
currencies: `convert` spends six practices for a session, `study` spends a session for six
practices, and `points` spends two sessions to buy one creation point back and then recomputes
the experience total from the cheaper level cost. Everything else is a group name first and a
skill name second, in that order, because a name can be both.

The price of a group is its `rating` column for the character's class, and zero or negative means
the class cannot buy it at all. That column is fourteen entries wide, one per class, and it lives
in the generated table beside the member list. A skill is priced the same way from the skill
table's own `rating` column, and a spell cannot be bought singly at all: `gain` answers that the
whole group is needed, which is why the listing skips every spell row.

Holding a group is tracked separately from knowing its skills. `group_known` is its own ledger on
the character, because a group can be held while one of its member skills is still at one
percent, and buying the same group twice is refused on the ledger rather than on the skills.
Creation and training both write that ledger, so the two paths cannot disagree.

`groups` and `class` are three views of the same table over the same ledger: what the character
holds, the whole table, and one group's members. `class` prices each member by the level the
character's class learns it, so a member the class never learns is simply absent.

### The boards

Six boards share one routine: `note`, `idea`, `penalty`, `news`, `changes`, and `weddings`. Each
is an ordered list on the world, appended to on post and numbered from the head, which is what the
source's linked lists did.

Read state is one stamp per board, not a flag per note. A note is unread when its posting stamp is
newer than the reader's stamp for that board, so `catchup` is a single assignment and the store
never has to remember who read what. The six stamps travel in the character document. A note also
counts as read when the reader wrote it, and it is invisible entirely when it is not addressed to
them:

- `all` in the recipient list addresses everybody.
- `immortal` addresses anyone at immortal trust or above.
- A clan name addresses that clan's members.
- An exact name match addresses that player.

A draft in progress lives on the character and is not saved, so an unfinished note is lost on
logout, exactly as the source leaves it.

Writing is gated: `news` needs knight trust, `changes` needs creator trust, `weddings` needs the
`wedpost` flag or immortality, and the `penalty` row is immortal at the table. `bug` and `typo` are
not boards at all: they append a timestamped row to the report table.

The store holds one row per note in the `notes` table, in board order, which is the same record the
source kept, one file per board named as `merc.h` names them (`notes.not`, `ideas.not`,
`penal.not`, `news.not`, `chang.not`, `wedds.not`) with `Sender`, `Date`, `Stamp`, `To`, `Subject`,
and `Text` fields and tilde terminated strings. Those files are still readable: when the table is
empty, boot imports them once and never touches them again. Commands run on the pulse loop, so a
post or a removal snapshots the boards and queues the write; a background worker performs it. The
queued item carries the snapshot, so the rows match what the command saw rather than whatever the
loop has done since.

The ten day expiry sweep runs from `count`, which is the only thing in ROT 1.4 that watches the host
clock cross noon. The sweep covers the `note` and `idea` boards only; the four staff and
announcement boards are kept for ever. It also keeps the source's bug: it counts the notes older
than 864000 seconds and then removes that many from the **head** of the board, so a board only
loses its true oldest entries when the posting order happens to agree with the age order. A board
with mixed ages therefore loses some young notes and keeps some old ones, which is what a running
ROT 1.4 server has always done.

### The connection directory

Every staff verb that reaches across sessions needs the same answer: who is connected, and with
what? The transport already keeps a registry of descriptors, but the command layer cannot see it and
should not learn what a socket is. `IConnectionDirectory` is that seam. It exposes one method,
`Snapshot()`, returning `SessionInfo` records of an id, the character once the descriptor is past
login, the state number, and the host. The interface lives in `RotMud.Commands/Interp` and the
implementation, `SessionDirectory`, in `RotMud.Server/Net`, over the registry the server already
had.

`CommandContext.Connections` carries it and is optional. A handler that needs the view refuses
politely when it is absent, which is the REPL and unit-test case; `GameCommandExecutor` supplies the
real one, and `CommandContext.For` propagates it so a nested dispatch keeps the same picture. Two
session semantics matter once more than one verb starts reading the directory:

- A descriptor that is connected but still in the login state is a session. It counts toward the on
  total and prints `(none)` where a name would go, exactly as the source's name field is empty.
- The listing hides what the reader could not see in game: mobiles never appear, and neither does
  anybody above the reader's level or invisible to them, so an immortal's listing is not a
  privilege escalation.

The directory has grown past that first snapshot. Besides `sockets`, it now answers `snoop` (is
there a session to read, and can the watcher be pointed at it), `switch` and `return` (move a
connection between bodies), and `mstat` (which host is behind this character). `disconnect`,
`wizlock`, and the cross-session cases of `teleport` are the remaining callers, and none of them
are blocked on missing mechanics any more.

### The wiznet channel

`wiznet` is one preference vector and one broadcast. The vector is `Character.Wiznet`, saved with the
character, and its twenty options come from `wiznet_table` in `WiznetTable`: a word, a bit, and the
trust floor that may toggle it. A bare `wiznet` flips the `on` bit, `status` prints what is set,
`show` prints what the reader's trust reaches, and any other word flips one option.

`WiznetBroadcast` is the helper every staff command announces through, and it applies the source's
eligibility test in one place: a playing player who is a hero or has a class at or above half the
class count, who holds `WIZ_ON`, whose vector holds the requested bit and not the skip bit, whose
trust reaches the floor, and who is not the speaker. The line is expanded per reader with the
speaker in the `$N` slot, because the source passes the speaker as `act`'s second party and every
wiznet string names them that way.

Trust floors matter twice over: they decide who may toggle an option and, through the caller's
`min_level`, who receives the line. Most calls pass the speaker's own trust, so a line is whispered
to equals and above rather than down the ladder, and `WIZ_SECURE` exists to keep the sensitive ones
away from a reader who asked for everything else.

The five echoes are a smaller thing with the same shape: pick an audience, then send an optional
bracket and the line as typed. The bracket appears only for a reader at or above the speaker's
level, which is how a staff member can see where an echo came from while the players cannot.

Five lines run without a command behind them, which is why they were the last piece of the channel
to land: the area reset (`<name> has just been reset.` on `WIZ_RESETS`, sent by the area pass
through a callback the core hands it), the level gain (`$N has attained level <n>!` on `WIZ_LEVELS`,
once per level of a batch), the two clan penalties `noclan` sends (`allows` and `forbids` on
`WIZ_PENALTIES`, skipped by anybody who hides penalties behind `WIZ_SECURE`), the failed theft
against another player (`tried to steal from <victim>.` on `WIZ_FLAGS`), and the burnt offering
`sacrifice` sends up (`$N sends up $p as a burnt offering.` on `WIZ_SACCING`).

### The log and snoop block

`interpret` writes each accepted line twice before dispatching it: to the server log when the
character carries `PLR_LOG`, when the global log-all switch is on, or when the row is `LOG_ALWAYS`
and the speaker is not the implementor; and to whoever holds the snoop, as typed. `StaffLog` is that
block, and it runs after the table scan, so a line that misses the table is still logged and
snooped, which is what the source's terminating row policy produces.

Both writes go through the sink rather than the world, because both need a descriptor: `LogCommand`
hands the line to the server log and `SnoopLine` copies it to the reader's connection. That keeps
the command and interpreter layers free of transport types, and it lets a test assert on a snoop
without a socket.

Two details are worth knowing because they surprise:

- A `LOG_NEVER` row blanks the line before either consumer sees it, so a password typed at a command
  prompt reaches neither the log nor a snooper.
- The secret announcement rebuilds the line into a `wiznet` message, which runs it through the `$`
  expansion a second time. A typed `$` therefore expands in the announcement, exactly as it does in
  the C server, and that is kept rather than fixed.

### Switching bodies

`switch` moves a connection into a mobile; `return` moves it back. The descriptors belong to the
transport, so the swap is asked of the connection directory and the commands keep only the
refusals and the announcement. What the model adds is `Character.Original`: the body records the
player puppeting it, which is what `mwhere` prints as `(in the body of ...)`, what `switch` tests to
refuse a second body, and what `TrustResolver` reads before anything else.

That last point is the one that matters. The source reads `desc->original` at the top of `get_trust`,
so a switched body answers with its puppeteer's trust. Without it, `return` (immortal at the table)
is unreachable from inside the body it is meant to leave, and every gated verb a staff member tries
from a puppet refuses.

`switch` copies the prompt and the comm word into the body, and `return` frees the prompt again; the
comm word is left behind on the mobile because that is what the C does.

### The staff dumps

`stat` is a dispatcher with a fallback: `room`, `obj`, `char`, and `mob` choose a dump, and a bare
word is tried as an object, then a character, then a room. Each dump prints one field per line,
which is what a builder reads on a narrow terminal, and the flag vectors go through the `FlagNames`
family so `act`, `comm`, `off`, `form`, `parts`, `wear`, and `room` all name their bits the way the
source names them.

`memory` reports the loaded table counts. Four of the source's counters have no managed meaning, so
they are replaced rather than faked: the affect total is the live count on characters and objects
instead of an allocator high-water mark, and the string, permit, and block counters are one managed
heap figure. `dump` reports the same numbers to `mem.txt` through the queued report channel and says
nothing on screen, because the pulse loop may not write to the disk; the C writes `mem.dmp`
synchronously and the port cannot.

`mwhere` and `owhere` are the two world searches, and both look where the character is standing
before sweeping the world, with the `2.keyword` form picking the second match. `mwhere` with no
argument lists the players on, which is a descriptor scan in the source and therefore shows a
switched body as its puppeteer; an ordinary mobile has no connection and never appears.

### The pager

`page_to_char` translates a listing's brace tokens and then hands it to `show_string`, which copies
out at most `ch->lines` lines, writes them, and leaves the rest staged on the descriptor. The port
splits it the same way: `Pager` holds the text and the offset on `DescriptorData`, and each call
writes one page through `PromptWriter`, so colour and the leading break are the writer's business
rather than the pager's.

Two consequences follow, and both matter more than the paging itself.

- A waiting page consumes the next line. `read_from_buffer` checks `d->showstr_point` before it
  looks at the connection state, so the pager outranks the string editor, the OLC editors, and the
  command table. The port asks the pager first in `DescriptorRouter`, for the same reason: an empty
  line asks for the next page and any word throws the rest of the listing away, and neither reaches
  the interpreter.
- A page length of zero sends everything at once. `scroll 0` sets it, and a browser terminal with
  scrollback is the case the pager was never written for, which is why the row is last in the family.

`Character.Lines` holds the value and is saved under `Scro`. `PageLengths` records the source's own
arithmetic, including the inconsistency it inherits: `PAGELEN` is 22, `do_scroll` stores the count it
reports minus two, and a new character boots at the unreduced 22, so `scroll` on a fresh character
reports 24 lines per page. Page breaking differs in one detail. The source breaks between the two
characters of a `\n\r` pair and carries the second into the next page; the port ends each page on the
whole break, which is the same bytes in the same order.

### The password prompt

`do_password` reads `password <old> <new>` and compares the old value with `crypt` inline. That
cannot survive the move to Argon2id: a verification at the project floor costs sixty four mebibytes
and three passes, which is far too long to spend on the pulse thread. `PasswordFlow` therefore keeps
the exchange on the descriptor, the way the `nanny` states keep login on it: `password` turns on the
mask and asks for the current value, the verify runs on the thread pool, and the answer comes back
through `MudWorld.EnqueueAction`. A second prompt collects the replacement, which is hashed on the
pool and written by `CharacterRepository.SetPasswordHashAsync`, a statement that touches only the
hash and the timestamp so it cannot race an autosave.

The refusals are the source's. A wrong password costs `WAIT_STATE(ch, 40)`, which is the ten seconds
the message promises, and ends the exchange rather than re-prompting. A replacement shorter than five
characters is refused. A mobile is ignored in silence. The one dropped check is the tilde, which
guards the player file format the port does not have.

`wedpost` belongs to the same group and shares none of the machinery: it toggles one flag at the
`ML` gate, which is `MAX_LEVEL`, and neither `fwrite_char` nor `fread_char` mentions the flag, so the
right lapses on the next login exactly as it does in the source.

### The display layer

Everything a player reads about a character or an object goes through three routines in
`act_info.c`, and all three come in two forms. A viewer without `COMM_LONG` sees a bracket whose
dots the set flags overwrite, and a viewer who set `long` sees the same facts spelled out as
parenthesised words.

The character block (`show_char_to_char_0`) fills twelve slots: invisible, hide, charm, pass door,
faerie fire, the ice, fire, and shock shields, the evil and good auras, sanctuary, and the quest
marker. The auras are the odd pair: they need the viewer to carry the matching detection, so two
people looking at the same character see different letters. `CharacterAffixes.Status` copies the
template, overwrites the slots, and drops the whole bracket when nothing was written, which is how
the source tests the string against its own template. `AFK` and `Wizi` follow the bracket in both
forms and sit outside it, and `TWIT` follows both branches.

The position clause is the part that does not generalise. A standing character with no furniture
says ` is here.`, not ` is standing here.`, so each position carries a verb for the furniture case and
a whole tail for the floor case. Furniture is named with the preposition its `value[2]` flags select:
`at`, `on`, or `in`.

The character view (`show_char_to_char_1`) ends with the elemental shield lines, the worn sheet, and
the automatic peek. The sheet walks `where_order` rather than slot order and skips anything the
viewer cannot see. The peek is free: an observer who set `autopeek` and makes the skill roll reads
the target's inventory, and that is the only way this half of the skill ever trains, because the
`peek` command itself is a different code path.

The object form (`format_obj_to_char`) has its own bracket of seven slots: invisible, evil with
detect evil, blessed with detect good, magical with detect magic, glow, hum, and quest. It rejects an
object with no long description even when only the short one was asked for, so a listing can only
show objects an area file actually described. `show_list_to_char` then drops worn and invisible
objects, merges identical lines for a mobile or combining viewer, and puts a two column count where
an unmerged line carries five spaces. `inventory`, `look in`, `peek`, and the `is using:` sheet all
share it.

Two of the sheets carry columns of their own. `who` writes the clan column between the quest marker
and the status flags, and only for a character who has a clan, because row zero of the clan table
holds blanks. `score` builds its remaining lines straight from `do_score`, including the alignment
band, which shares a line with the alignment number from level ten.


## 13. Invariants

- Do not widen vitals beyond the 16-bit cap. Clamp at 32,767.
- Do not add a stun maximum or a stun prompt token.
- Do not reset `Stun` anywhere except `set_fighting` and the decrement in the
  violence round.
- Do not treat `POS_STUNNED` and `Stun > 0` as the same state.
- Do not introduce copper or a 4-tier currency.
- Do not run combat or regeneration off the pulse loop.
- Keep the damage compression steps in the source order. Reversing them changes
  high-end damage.

## Related

- [Classes, races, and progression](progression.md)
- [Area file specification](../formats/area-file-spec.md)
- [Command dispatch](../reference/commands.md)
