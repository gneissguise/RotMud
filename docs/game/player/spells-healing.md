# Spells: Healing and Creation

**Status:** Reference. The `help` topics the server prints for a spellcaster
restoring a character or making something to eat. Reproduced from the loaded
help data by `tools/generate_help_docs.py` and checked against it on
2026-11-05.

The cure ladder, the food and water spells, and `remove curse`. The `cure`
rows share one topic with `heal`, so `help heal` and `help cure light` print
the same page.

## Topics

| Topic | Trust | Source |
| --- | --- | --- |
| `CREATE FOOD` | 0 | `help.are:1705` |
| `CREATE SPRING` | 0 | `help.are:1711` |
| `CREATE WATER` | 0 | `help.are:1718` |
| `CURE BLINDNESS` | 0 | `help.are:1724` |
| `CURE POISON` | 0 | `help.are:1730` |
| `CURE LIGHT` | 0 | `help.are:1736` |
| `REMOVE CURSE` | 0 | `help.are:1998` |

## Topics in full

### `CREATE FOOD`

Trust: 0. Every character sees this. Source: `help.are:1705`.

Syntax: cast 'create food'

This spell creates a Magic Mushroom, which you or anyone else can eat.

### `CREATE SPRING`

Trust: 0. Every character sees this. Source: `help.are:1711`.

Syntax: cast 'create spring'

This spell brings forth a magical spring from the ground, which has the
same properties as a fountain.

### `CREATE WATER`

Trust: 0. Every character sees this. Source: `help.are:1718`.

Syntax: cast 'create water' <drink-container>

This spell replenishes a drink container with water.

### `CURE BLINDNESS`

Trust: 0. Every character sees this. Source: `help.are:1724`.

Syntax: cast 'cure blindness' <character>

This spell cures blindness in one so unfortunate.

### `CURE POISON`

Trust: 0. Every character sees this. Source: `help.are:1730`.

Syntax: cast 'cure poison' <character>

This spell cures poison in one so unfortunate.

### `CURE LIGHT`

Trust: 0. Every character sees this. Source: `help.are:1736`.

Also answers to: `CURE SERIOUS`, `CURE CRITICAL`, `HEAL`.

Syntax: cast 'cure light'    <character>
Syntax: cast 'cure serious'  <character>
Syntax: cast 'cure critical' <character>
Syntax: cast 'heal'          <character>

These spells cure damage on the target character.  The higher-level spells
heal more damage.

(see 'help healer' for details on the heal command)

### `REMOVE CURSE`

Trust: 0. Every character sees this. Source: `help.are:1998`.

Syntax: cast 'remove curse' <character>
Syntax: cast 'remove curse' <object>

This spell removes a curse from a character, and might possibly uncurse
a cursed object.  It may also be targeted on an object in the caster's
inventory, in which case it's chance of success is significantly higher.

## Related

- [Affects and spells](../../systems/affects-and-spells.md)
- [Spells: protection](spells-buffs.md)
- [Progression and training](progression.md)
