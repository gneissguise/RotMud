# Equipment

**Status:** Reference. What wearing a piece does to the wearer, the two affect
lists, the two-handed rules, and how an object decays. Values come from
`rot14-src/src/handler.c` and `update.c`, and were checked against the port on
2026-11-04.

## Wearing an object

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

A worn piece is also checked against its clan, class, and alignment requirement when it goes on,
which zaps and drops anything the wearer may not use.

## Item decay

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

## Related

- [Vitals and position](vitals-and-position.md): what is worn while standing there, and the
  objects a character carries.
- [Regeneration](regeneration.md): the tick that ages an affect and a timer.
- [Command dispatch](../reference/commands.md): the `wear`, `wield`, `hold`, and `remove` rows.
