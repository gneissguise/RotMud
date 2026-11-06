# Objects and Equipment

**Status:** Reference. The `help` topics the server prints for a player
handling and wearing things. Reproduced from the loaded help data by
`tools/generate_help_docs.py` and checked against it on 2026-11-05.

Picking things up, wearing them, opening containers, and eating. The wear
ladder is the part that surprises people: `wear` picks a slot for you, and
some items refuse the slot you have free.

`help brandish`, `help quaff`, `help recite`, and `help zap` are the four
item-casting verbs, which is how a player uses a staff, a potion, a scroll, or
a wand.

## Topics

| Topic | Trust | Source |
| --- | --- | --- |
| `PET` | 0 | `help.are:347` |
| `DROP` | 0 | `help.are:455` |
| `EQUIPMENT` | 0 | `help.are:477` |
| `COMPARE` | 0 | `help.are:485` |
| `EXAMINE` | 0 | `help.are:531` |
| `HOLD` | 0 | `help.are:694` |
| `OPEN` | 0 | `help.are:854` |
| `DRINK` | 0 | `help.are:870` |
| `SACRIFICE` | 0 | `help.are:909` |
| `BRANDISH` | 0 | `help.are:925` |

## Topics in full

### `PET`

Trust: 0. Every character sees this. Source: `help.are:347`.

Also answers to: `PETS`.

You can buy pets in the pet shop.  You may own only one pet at a time, after
the old one dies you may purchase a replacement.

### `DROP`

Trust: 0. Every character sees this. Source: `help.are:455`.

Also answers to: `GET`, `GIVE`, `PUT`, `TAKE`.

Syntax: drop <object>
Syntax: drop <amount> coins
Syntax: get  <object>
Syntax: get  <object> <container>
Syntax: give <object> <character>
Syntax: give <amount> coins <character>
Syntax: put  <object> <container>

DROP drops an object, or some coins, on the ground.

GET gets an object, either lying on the ground, or from a container, or even
from a corpse.  TAKE is a synonym for get.

GIVE gives an object, or some coins, to another character.

PUT puts an object into a container.

DROP, GET and PUT understand the object names 'ALL' for all objects and
'ALL.object' for all objects with the same name.

### `EQUIPMENT`

Trust: 0. Every character sees this. Source: `help.are:477`.

Also answers to: `INVENTORY`.

Syntax: equipment
Syntax: inventory

EQUIPMENT lists your equipment (armor, weapons, and held items).
INVENTORY lists your inventory.

### `COMPARE`

Trust: 0. Every character sees this. Source: `help.are:485`.

Syntax: compare <object-1> <object-2>
Syntax: compare <object>

COMPARE compares two objects in your inventory.  If both objects are weapons,
it will report the one with the better average damage.  If both objects are
armor, it will report the one with the better armor class.

COMPARE with one argument compares an object in your inventory to the object
you are currently wearing or wielding of the same type.

COMPARE doesn't consider any special modifiers of the objects.

### `EXAMINE`

Trust: 0. Every character sees this. Source: `help.are:531`.

Also answers to: `LOOK`.

Syntax: look
Syntax: look    <object>
Syntax: look    <character>
Syntax: look    <direction>
Syntax: look    <keyword>
Syntax: look in <container>
Syntax: look in <corpse>
Syntax: examine <container>
Syntax: examine <corpse>

LOOK looks at something and sees what you can see.

EXAMINE is short for 'LOOK container' followed by 'LOOK IN container'.

### `HOLD`

Trust: 0. Every character sees this. Source: `help.are:694`.

Also answers to: `REMOVE`, `WEAR`, `WIELD`.

Syntax: hold   <object>
Syntax: remove <object>
Syntax: wear   <object>
Syntax: wear   all
Syntax: wield  <object>
Syntax: second <object>

Four of these commands will take an object from your inventory and start using
it as equipment.  HOLD is for light sources, wands, and staves.  WEAR is for
armor.  WIELD and SECOND are for weapons.

WEAR ALL will attempt to HOLD, WEAR, or WIELD each suitable item in your
inventory.

You may not be able to HOLD, WEAR, or WIELD an item if its alignment does not
match yours, if it is too heavy for you, or if you are not experienced enough
to use it properly.

REMOVE will take any object from your equipment and put it back into your
inventory.

### `OPEN`

Trust: 0. Every character sees this. Source: `help.are:854`.

Also answers to: `CLOSE`, `LOCK`, `UNLOCK`, `PICK`.

Syntax: open   <object|direction>
Syntax: close  <object|direction>
Syntax: lock   <object|direction>
Syntax: unlock <object|direction>
Syntax: pick   <object|direction>

OPEN and CLOSE open and close an object or a door.

LOCK and UNLOCK lock and unlock a closed object or door.  You must have
the requisite key to LOCK or UNLOCK.

PICK can open a lock without having the key.  In order to PICK successfully,
you must practice the appropriate skill.

### `DRINK`

Trust: 0. Every character sees this. Source: `help.are:870`.

Also answers to: `EAT`, `FILL`, `POUR`.

Syntax: drink <object>
Syntax: eat   <object>
Syntax: fill  <object>
Syntax: pour  <object> out
Syntax: pour  <object> <object>
Syntax: pour  <object> <character>

When you are thirsty, DRINK something.

When you are hungry, EAT something.

FILL fills a drink container with water.

POUR transfers a liquid to a container, or empties one.
You can also pour from an object into something a character is holding.

### `SACRIFICE`

Trust: 0. Every character sees this. Source: `help.are:909`.

Syntax: sacrifice <object>

SACRIFICE offers an object to your god, who may reward you.
The nature of the reward depends upon the type of object.

### `BRANDISH`

Trust: 0. Every character sees this. Source: `help.are:925`.

Also answers to: `QUAFF`, `RECITE`, `ZAP`.

Syntax: brandish
Syntax: quaff    <potion>
Syntax: recite   <scroll> <target>
Syntax: zap      <target>
Syntax: zap

BRANDISH brandishes a magical staff.  QUAFF quaffs a magical potion (as opposed
to DRINK, which drinks mundane liquids).  RECITE recites a magical scroll; the
<target> is optional, depending on the nature of the scroll.  ZAP zaps a
magical wand at a target.  If the target is not specified, and you are fighting
someone, then that character is used for a target.

You must HOLD a wand or a staff before using BRANDISH or ZAP.

All of these commands use up their objects.  Potions and scrolls have a single
charge.  Wands and staves have multiple charges.  When a magical object has no
more charges, it will be consumed.

These commands may require an item skill to be succesful, see the help entries
on the skills scrolls, staves, and wands for more information.

## Related

- [Equipment systems](../../systems/equipment.md)
- [Economy](economy.md)
- [Combat](combat.md)
