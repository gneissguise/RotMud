# Currency and Shops

**Status:** Reference. The three currency tiers, the carry weight they cost, and
how a shop prices a buy and a sell. Values come from `ROT1_4Src/src/handler.c`,
`act_obj.c`, and `shop.c`, and were checked against the port on 2026-11-04.

## Currency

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

## Shops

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

## Related

- [Combat](combat.md): the safe mobiles a shopkeeper belongs to.
- [Equipment](equipment.md): the decay timer unsold stock carries.
- [Area file specification](../formats/area-file-spec.md): the `#SHOPS` record layout.
