# Spells: Protection and Detection

**Status:** Reference. The `help` topics the server prints for a spellcaster
buffing themselves or a friend. Reproduced from the loaded help data by
`tools/generate_help_docs.py` and checked against it on 2026-11-05.

The spells that add a flag or a modifier for a while. Every one of them lands
as an affect with a duration, so the tick can expire it.

## Topics

| Topic | Trust | Source |
| --- | --- | --- |
| `ARMOR` | 0 | `help.are:1612` |
| `BLESS` | 0 | `help.are:1619` |
| `CONTINUAL LIGHT` | 0 | `help.are:1689` |
| `DETECT EVIL` | 0 | `help.are:1758` |
| `DETECT HIDDEN` | 0 | `help.are:1765` |
| `DETECT INVIS` | 0 | `help.are:1771` |
| `DETECT MAGIC` | 0 | `help.are:1777` |
| `DETECT POISON` | 0 | `help.are:1783` |
| `FLY` | 0 | `help.are:1872` |
| `INFRAVISION` | 0 | `help.are:1884` |
| `INVIS` | 0 | `help.are:1891` |
| `SANCTUARY` | 0 | `help.are:1984` |
| `REFRESH` | 0 | `help.are:1991` |
| `SHIELD` | 0 | `help.are:2007` |

## Topics in full

### `ARMOR`

Trust: 0. Every character sees this. Source: `help.are:1612`.

Syntax: cast armor <character>

This spell decreases (improves) the armor class of the target character
by 20 points.

### `BLESS`

Trust: 0. Every character sees this. Source: `help.are:1619`.

Syntax: cast bless <character>
Syntax: cast bless <object>

This spell improves the to-hit roll and saving throw versus spell of the
target character by 1 for every 8 levels of the caster. It may also be
cast on an object to temporarily bless it (blessed weapons, for example,
are more effective against demonic beings).

### `CONTINUAL LIGHT`

Trust: 0. Every character sees this. Source: `help.are:1689`.

Syntax: cast 'continual light'
Syntax: cast 'continual light' <object>

This spell creates a ball of light, which you can hold as a light source.
The ball of light will last indefinitely. It may also be used on an object
to give it an enchanted glow.

### `DETECT EVIL`

Trust: 0. Every character sees this. Source: `help.are:1758`.

Syntax: cast 'detect evil'

This spell enables the caster to detect evil characters, which will
reveal a characteristic red aura.

### `DETECT HIDDEN`

Trust: 0. Every character sees this. Source: `help.are:1765`.

Syntax: cast 'detect hidden'

This spell enables the caster to detect hidden creatures.

### `DETECT INVIS`

Trust: 0. Every character sees this. Source: `help.are:1771`.

Syntax: cast 'detect invis'

This spell enables the caster to detect invisible objects and characters.

### `DETECT MAGIC`

Trust: 0. Every character sees this. Source: `help.are:1777`.

Syntax: cast 'detect magic'

This spell enables the caster to detect magical objects.

### `DETECT POISON`

Trust: 0. Every character sees this. Source: `help.are:1783`.

Syntax: cast 'detect poison' <object>

This spell detects the presence of poison in food or drink.

### `FLY`

Trust: 0. Every character sees this. Source: `help.are:1872`.

Syntax: cast 'fly' <character>

This spell enables the target character to fly.

### `INFRAVISION`

Trust: 0. Every character sees this. Source: `help.are:1884`.

Syntax: cast infravision <character>

This spell enables the target character to see warm-blooded creatures even
while in the dark, and exits of a room as well.

### `INVIS`

Trust: 0. Every character sees this. Source: `help.are:1891`.

Also answers to: `MASS INVIS`, `INVISIBLITY`.

Syntax: cast 'invisibility' <character>
Syntax: cast 'invisibility' <object>
Syntax: cast 'mass invis'

The INVIS spell makes the target character invisible.  Invisible characters
will become visible when they attack. It may also be cast on an object
to render the object invisible.

The MASS INVIS spell makes all characters in the caster's group invisible,
including the caster.

### `SANCTUARY`

Trust: 0. Every character sees this. Source: `help.are:1984`.

Syntax: cast sanctuary  <character>

The SANCTUARY spell reduces the damage taken by the character from any attack
by one half.

### `REFRESH`

Trust: 0. Every character sees this. Source: `help.are:1991`.

Syntax: cast refresh <character>

This spell refreshes the movement points of a character who is out of movement
points.

### `SHIELD`

Trust: 0. Every character sees this. Source: `help.are:2007`.

Also answers to: `STONE SKIN`.

Syntax: cast shield
Syntax: cast 'stone skin'

These spells protect the caster by decreasing (improving) the caster's armor
class.  SHIELD provides 20 points of armor.  STONE SKIN provides 40 points of
armor.

## Related

- [Affects and spells](../../systems/affects-and-spells.md)
- [Spells: healing](spells-healing.md)
- [Spells: harm](spells-damage.md)
