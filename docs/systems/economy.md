# Currency and Shops

**Status:** Reference. The three currency tiers, the carry weight they cost, and
how a shop prices a buy and a sell. Values come from `rot14-src/src/handler.c`,
`act_obj.c`, and `shop.c`, and were checked against the port on 2026-11-04.

## Currency

Three tiers, no copper:

```text
1 platinum = 100 gold = 10,000 silver
1 gold     = 100 silver
```

`Normalize` carries silver into gold and gold into platinum so each field stays
below its base. Carried weight includes coin:

```text
carry_weight = object_weight
             + silver / 10
             + gold * 2 / 5
             + platinum / 100
```

MobProgs see money as `gold + silver * 100`. Shop and trainer costs are
deducted through the currency helpers, never by editing fields directly.

## Shops

A shop is a row in the area's `#SHOPS` block, keyed by the keeper's mobile vnum, and the world
indexes those rows so any mobile can be asked whether it trades. Price is a chain of
multipliers and nothing else:

```text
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

## Service counters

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

## Related

- [Combat](combat.md): the safe mobiles a shopkeeper belongs to.
- [Equipment](equipment.md): the decay timer unsold stock carries.
- [Area file specification](../formats/area-file-spec.md): the `#SHOPS` record layout.
