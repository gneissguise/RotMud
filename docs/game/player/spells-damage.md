# Spells: Harm

**Status:** Reference. The `help` topics the server prints for a spellcaster
attacking or weakening a target. Reproduced from the loaded help data by
`tools/generate_help_docs.py` and checked against it on 2026-11-05.

Damage spells, the two conditions a caster can inflict, and the five breath
weapons a dragon or a high-level mobile uses.

Every blast here rolls a saving throw that halves the damage, so `help save`
in the combat page is the other half of the story.

## Topics

| Topic | Trust | Source |
| --- | --- | --- |
| `BLINDNESS` | 0 | `help.are:1629` |
| `ACID BLAST` | 0 | `help.are:1635` |
| `CALL LIGHTNING` | 0 | `help.are:1649` |
| `CAUSE LIGHT` | 0 | `help.are:1656` |
| `CHILL TOUCH` | 0 | `help.are:1682` |
| `CURSE` | 0 | `help.are:1748` |
| `DISPEL EVIL` | 0 | `help.are:1789` |
| `EARTHQUAKE` | 0 | `help.are:1810` |
| `ENERGY DRAIN` | 0 | `help.are:1845` |
| `FAERIE FIRE` | 0 | `help.are:1852` |
| `FAERIE FOG` | 0 | `help.are:1859` |
| `FLAMESTRIKE` | 0 | `help.are:1866` |
| `POISON` | 0 | `help.are:1922` |
| `SLEEP` | 0 | `help.are:2016` |
| `WEAKEN` | 0 | `help.are:2046` |
| `ACID BREATH` | 0 | `help.are:2060` |

## Topics in full

### `BLINDNESS`

Trust: 0. Every character sees this. Source: `help.are:1629`.

Syntax: cast blindness <victim>

This spell renders the target character blind.

### `ACID BLAST`

Trust: 0. Every character sees this. Source: `help.are:1635`.

Also answers to: `BURNING HANDS`, `COLOUR SPRAY`, `FIREBALL`, `LIGHTNING BOLT`, `MAGIC MISSILE`, `SHOCKING GRASP`.

Syntax: cast 'acid blast'     <victim>
Syntax: cast 'burning hands'  <victim>
Syntax: cast 'colour spray'   <victim>
Syntax: cast 'fireball'       <victim>
Syntax: cast 'lightning bolt' <victim>
Syntax: cast 'magic missile'  <victim>
Syntax: cast 'shocking grasp' <victim>

These spells inflict damage on the victim.  The higher-level spells do
more damage.

### `CALL LIGHTNING`

Trust: 0. Every character sees this. Source: `help.are:1649`.

Syntax: cast 'call lightning'

This spell works only out of doors, and only when the weather is bad.
It calls down lightning bolts from your god.

### `CAUSE LIGHT`

Trust: 0. Every character sees this. Source: `help.are:1656`.

Also answers to: `CAUSE SERIOUS`, `CAUSE CRITICAL`, `HARM`.

Syntax: cast 'cause light'    <victim>
Syntax: cast 'cause serious'  <victim>
Syntax: cast 'cause critical' <victim>
Syntax: cast harm             <victim>

These spells inflict damage on the victim.  The higher-level spells do
more damage.

### `CHILL TOUCH`

Trust: 0. Every character sees this. Source: `help.are:1682`.

Syntax: cast 'chill touch' <victim>

This spell inflicts damage on the victim and also reduces the victim's
strength by one.

### `CURSE`

Trust: 0. Every character sees this. Source: `help.are:1748`.

Syntax: cast 'curse' <character>

This spell reduces the character's to-hit roll and save versus spells.
It also renders the character unclean in the eyes of the gods and
unable to RECALL. Curse may be used to fill equipment with evil power,
allowing (for example) weapons to do more damage to particularly holy
opponents.

### `DISPEL EVIL`

Trust: 0. Every character sees this. Source: `help.are:1789`.

Syntax: cast 'dispel evil' <victim>

This spell invokes the wrath of Thoth on an evil victim. It can be very
dangerous for casters who are not pure of heart.

### `EARTHQUAKE`

Trust: 0. Every character sees this. Source: `help.are:1810`.

Syntax: cast 'earthquake'

This spell inflicts damage on every enemy character in the room.
Beware that other characters who are not yet fighting may attack
you as a result!

### `ENERGY DRAIN`

Trust: 0. Every character sees this. Source: `help.are:1845`.

Syntax: cast 'energy drain' <victim>

This spell saps the experience points, mana, and movement points of its
target.

### `FAERIE FIRE`

Trust: 0. Every character sees this. Source: `help.are:1852`.

Syntax: cast 'faerie fire' <victim>

This spell increases (makes worse) the armor class of its victim.  For each
level of the caster, the victim's armor class is increased by two points.

### `FAERIE FOG`

Trust: 0. Every character sees this. Source: `help.are:1859`.

Syntax: cast 'faerie fog'

This spell reveals all manner of invisible, hidden, and sneaking creatures in
the same room as you.

### `FLAMESTRIKE`

Trust: 0. Every character sees this. Source: `help.are:1866`.

Syntax: cast 'flamestrike' <victim>

This spell inflicts damage on the victim.

### `POISON`

Trust: 0. Every character sees this. Source: `help.are:1922`.

Syntax: cast poison <victim>
Syntax: cast poison <object>

This spell reduces the strength of the victim by two, as well as reducing the
victim's regeneration rate. It may also be used to poison food, drink, or
a weapon in a fashion similar to envenom ('help envenom'), but with
drastically reduced effectiveness.

### `SLEEP`

Trust: 0. Every character sees this. Source: `help.are:2016`.

Syntax: cast sleep <victim>

This spell puts its victim to sleep.

### `WEAKEN`

Trust: 0. Every character sees this. Source: `help.are:2046`.

Syntax: cast weaken <victim>

This spell reduces the strength of the victim by two points.

### `ACID BREATH`

Trust: 0. Every character sees this. Source: `help.are:2060`.

Also answers to: `FIRE BREATH`, `FROST BREATH`, `GAS BREATH`, `LIGHTNING BREATH`.

Syntax: cast 'acid breath'      <victim>
Syntax: cast 'fire breath'      <victim>
Syntax: cast 'frost breath'     <victim>
Syntax: cast 'gas breath'
Syntax: cast 'lightning breath' <victim>

These spells are for the use of dragons.  Acid, fire, frost, and lightning
damage one victim, whereas gas damages every PC in the room.  Fire and
frost can break objects, and acid can damage armor.

High level mages may learn and cast these spells as well.

## Related

- [Affects and spells](../../systems/affects-and-spells.md)
- [Combat](combat.md)
- [Spells: protection](spells-buffs.md)
