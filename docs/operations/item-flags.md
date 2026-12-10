# Item Flags

**Status:** Operator guide. How an immortal sets the extra, wear, and weapon flags on
a weapon or a piece of armor, through `oedit` for the prototype and `flag obj` for one
live copy, with the word tables and the spelling traps. The rest of the item workflow
is on [item authoring](item-authoring.md) and [item editing](item-editing.md). Checked
against the port on 2026-11-08.

Three vectors ride on every object, and each has a prototype route and a live-copy
route. The prototype route is the one that survives a reset, so it is the route for
anything a player should keep. The live-copy route is for a repair on an object that
is already out there.

## 1. The two routes

| Vector | Prototype route | Live copy route | Field word |
| --- | --- | --- | --- |
| Extra flags | `oedit` then `extra <words>` | `flag obj <name> extra <flags>` | `extra` |
| Wear flags | `oedit` then `wear <words>` | `flag obj <name> wear <flags>` | `wear` |
| Weapon flags | `oedit` then `v4 <words>` | `flag obj <name> weapon <flags>` | `weapon` |

`oedit` toggles each word you name and answers `Extra flag toggled.` or
`Wear flag toggled.`, and `v4` answers `SPECIAL WEAPON TYPE TOGGLED.` followed by the
value block. A word the table does not hold answers the syntax line instead, and
`? extra` lists what the table carries. The prototype route is the one to use for
anything a player should keep, because `flag obj` is lost at the next reset.

```text
> oedit 3500
> wear wield
Wear flag toggled.
> extra magic
Extra flag toggled.
> extra glowing
Extra flag toggled.
> extra anti_good
Extra flag toggled.
> v4 flaming
SPECIAL WEAPON TYPE TOGGLED.
> show
Wear flags:  [wield]
Extra flags: [glowing magic anti_good]
[v4] Special type:   flaming
```

The dump above is trimmed to the three flag lines it is about. Every line was
captured through the OLC test harness, not typed by hand.

## 2. The four operations

`flag obj` takes the same field words and four operations, chosen by the character
that starts the flag list:

| Line | Effect |
| --- | --- |
| `flag obj sword extra magic` | Toggles each bit named |
| `flag obj sword extra + magic` | Adds each bit named |
| `flag obj sword extra - magic` | Removes each bit named |
| `flag obj sword extra = magic` | Replaces the whole vector with the bits named |
| `flag obj sword extra =` | Clears every bit it may clear |

The words match by name prefix, case insensitive, and several fit on one line. One
unknown word aborts the whole line before anything is applied, with
`That flag doesn't exist!`. The marker may be glued (`+magic`) even though the source
requires a space. Success is silent, so `stat obj` is the check:

```text
> flag obj longsword extra + bless
> flag obj longsword extra - glowing
> flag obj longsword extra = nodrop
> flag obj longsword extra lock
> flag obj longsword extra - lock
> flag obj longsword wear torso
> flag obj longsword wear body
> flag obj longsword wear - wield
> flag obj longsword weapon two
> flag obj longsword weapon frost
> stat obj longsword
Wear bits: torso body
Extra bits: lock nodrop
Weapons flags: flaming frost two-handed
```

Two things in that dump are the subject of the traps in section 6: `torso` and `body`
are different slots, and the words `stat` prints are not always the words you typed.

`flag obj` with no flag words is silent for objects. The character half of the same
command lists the table instead, but the object half does not, so `oedit`'s
`? extra` is the way to see the vocabulary.

## 3. Extra flags

| Word | What it does | `stat` prints |
| --- | --- | --- |
| `glowing` | What `continual light` writes; the object list marks it `G` | `glow` |
| `humming` | Cosmetic; the object list marks it `H` | `hum` |
| `dark` | Carried for area authors; the object list marks it `D` | `dark` |
| `evil` | Carries an evil aura; `bless` and `curse` read it | `evil` |
| `invisible` | Hides the object from sight | `invis` |
| `magic` | Marks the object magical | `magic` |
| `bless` | Blessed; several spells refuse or strip it | `bless` |
| `nodrop` | `drop`, `give`, and `sell` refuse it | `nodrop` |
| `anti_good`, `anti_evil`, `anti_neutral` | The named alignment may not use it | `anti-good` and so on |
| `noremove` | Once worn it cannot come off, and disarm skips it | `noremove` |
| `inventory` | Shop stock that never runs out | `inventory` |
| `nopurge` | Survives `purge` and fire | `nopurge` |
| `rot_death` | Decays when the holder dies | `rot_death` |
| `vis_death` | Shows on death | `vis_death` |
| `nosacrifice` | Cannot be sacrificed | `no_sac` |
| `nonmetal` | Immune to the shatter spells | `non_metal` |
| `nolocate` | Hidden from `locate` | `no_locate` |
| `melt_drop` | Destroyed the moment it is dropped | `melt_drop` |
| `sell_extract` | A shop extracts it after the sale | `sell_extract` |
| `burn_proof` | Survives fire and explosions | `burn_proof` |
| `nouncurse` | `remove curse` refuses it | `no_uncurse` |
| `quest` | Quest item, so a mortal may not give it away | `quest` |
| `forced` | A mortal may not take or cast it | `forced` |
| `questpoint` | Pays one quest point when it is first worn | `questpoint` |

Three of them are marked unsettable in the table: `lock`, `nonmetal`, and
`had_timer`. They can be turned on, but once on they are preserved by `=`, `-`, and
any edit that does not name them, so clearing one takes a different route entirely.

## 4. Wear flags

The wear vector decides which slot the item offers. `take` is the odd one out: it has
no slot, and without it the object cannot be picked up at all.

| Word | Opens | Note |
| --- | --- | --- |
| `take` | Nothing | Required for `get`, `load obj` into inventory, and a shop sale |
| `finger` | Finger slots | The two finger slots pair |
| `neck` | Neck slots | The two neck slots pair |
| `torso` | The body slot | This is the chest piece |
| `head` | Head | |
| `legs` | Legs | |
| `feet` | Feet | |
| `hands` | Hands | |
| `arms` | Arms | |
| `shield` | Shield | Blocks a two-handed weapon |
| `body` | The about slot | This is the cloak, not the chest |
| `waist` | Waist | |
| `wrist` | Wrist slots | The two wrist slots pair |
| `wield` | Wielded | What a weapon needs |
| `hold` | Held | For a lantern or a shield in the off hand |
| `no_sac` | Nothing | Cannot be sacrificed |
| `float` | Floating | Follows the owner |
| `face` | Face | |

The two words that catch everyone are `torso` and `body`. `torso` is the area file's
`D` bit and the engine's body slot; `body` is the area file's `K` bit and the engine's
about slot. A chest piece flagged `body` will only wear as a cloak, and `WearCommand`
is where the mapping lives.

## 5. Weapon flags

Weapon flags are not a separate field. They live in `Value[4]`, which is why `v4`
sets them inside `oedit` and why `set obj <name> v4 <number>` overwrites them with a
raw mask. They have no effect on anything that is not a weapon.

| `flag obj` word | `oedit v4` word | Effect |
| --- | --- | --- |
| `flaming` | `flaming` | Fire proc and flavour |
| `frost` | `frost` | Cold proc and flavour |
| `shocking` | `shocking` | Lightning proc and flavour |
| `vampiric` | `vampiric` | Leaches hit points to the wielder |
| `sharp` | `sharp` | A landed blow can double and boost damage |
| `vorpal` | `vorpal` | Decapitation on a good roll |
| `poisoned` | `poison` | Poisons the victim |
| `two-handed` | `twohands` | Needs both hands free |

`two-handed` and `twohands` are the same bit under two spellings, one in each verb.
That is the single most common reason a builder thinks a flag did not take.

## 6. Traps

- **`torso` and `body` are different wear slots.** `torso` is the chest, `body` is the
  cloak. A chest piece flagged `body` wears as an about item.
- **`two-handed` and `twohands` are the same bit.** `flag obj` spells it with a hyphen,
  `oedit v4` without.
- **The typed word and the printed word differ.** `flag obj` and `oedit` take
  `glowing`, `invisible`, `nosacrifice`, `nonmetal`, `nolocate`, and `nouncurse`;
  `stat obj` prints `glow`, `invis`, `no_sac`, `non_metal`, `no_locate`, and
  `no_uncurse`.
- **`flag obj` matches by prefix.** `no` resolves to the first entry that starts with
  it, which is `nodrop`, not `nosacrifice`. Type enough of the word.
- **One unknown word cancels the line.** `That flag doesn't exist!` means nothing on
  that line was applied, including the words before it.
- **`=` with no flags clears the vector.** `flag obj <name> extra =` is the fast way to
  strip every settable extra bit, and an easy accident.
- **`lock`, `nonmetal`, and `had_timer` cannot be cleared once on.** They can be set,
  and then `=`, `-`, and every unnamed edit preserve them.
- **Weapon flags share `Value[4]`.** `set obj <name> v4 <number>` replaces the mask
  that `v4 flaming` and `flag obj <name> weapon` write.
- **Dropping `take` makes the object immovable.** Nothing can pick it up, including
  `load obj`, which leaves it on the floor.
- **`flag obj` is never saved.** It edits one instance and a reset discards it. Use
  `oedit` and `asave` for anything permanent.
- **`stat obj` is the only check.** Both verbs are silent on success, and `oedit show`
  prints the prototype rather than the copy in your hand.
