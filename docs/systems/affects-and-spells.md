# Affects and Spells

**Status:** Reference. The affect engine, the tick that ages an affect, casting
order, every spell family the port carries, the weapon procs, the shields, the
pets a spell can make, and `identify`. Values come from
`ROT1_4Src/src/magic.c`, `magic2.c`, `effects.c`, `handler.c`, and `update.c`,
and were checked against the port on 2026-11-04.

An affect is one spell or item effect sitting on a character. It does two things at
once: it sets a flag bit on a vector (`affected_by`, `imm_flags`, `res_flags`,
`vuln_flags`, or `shielded_by`), and it adds a modifier to one field. Both are
applied when the affect arrives and undone when it leaves, which is why the rest
of the engine reads `HitRoll`, `DamRoll`, the armour array, and `ModStats` without
ever scanning the affect list. `AffectEngine` owns those transitions and nothing
else may mutate `Character.Affects`.

## The six operations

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

## Casting order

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

## The offensive family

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

## The weapon procs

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
overload, and a burning container spills what it held into the room. The acid and poison effects
were not called by anything when the procs landed; they came with the breath weapons, below.

## The elemental shields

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

## The clerical tail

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

## The travel spells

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

## The affect tail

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

## The two enchantments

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

## The bindings and the pets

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

## Pets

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
saving throw. `transport` is a bare `return` in the source, so the spell is ported as the no-op
it is; its work happens in the casting verb's `TAR_OBJ_TRAN` branch, described under
[command dispatch](../reference/commands.md).

## The breath weapons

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

## Identify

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

## Related

- [Vitals and position](vitals-and-position.md): the pools a buff changes.
- [Combat](combat.md): where `one_hit` calls the procs and the shields.
- [Equipment](equipment.md): the prototype and instance affect lists a worn piece carries.
- [Regeneration](regeneration.md): the tick that ages an affect and runs the plague chain.
