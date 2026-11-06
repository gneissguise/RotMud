# Money and Shops

**Status:** Reference. The `help` topics the server prints for a player
holding coin or standing in a shop. Reproduced from the loaded help data by
`tools/generate_help_docs.py` and checked against it on 2026-11-05.

Three coin tiers, four shop verbs, and the ways money leaves a character:
`donate`, `split`, and the healer's price list.

`help prices` is the shopkeeper's own explanation of why the price went up.

## Topics

| Topic | Trust | Source |
| --- | --- | --- |
| `PLATINUM` | -1 | `help.are:19` |
| `DONATE` | -1 | `help.are:520` |
| `BUY` | 0 | `help.are:888` |
| `SPLIT` | -1 | `help.are:1026` |
| `HEALER` | 0 | `rot.are:443` |
| `PRICES` | -1 | `rot.are:566` |

## Topics in full

### `PLATINUM`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `help.are:19`.

Also answers to: `GOLD`, `SILVER`, `MONEY`.

Midgaard's economy is based on platinum, gold and silver coinage (and the
lowly copper, which you as an adventurer are far too proud to carry).
Platinum coins are worth 100 gold coins.  Gold coins are worth 100 silver
coins.  Gems can be bought to alleviate weight problems from the
Midgaard jeweller, he charges a mere 10% more than they are worth.

### `DONATE`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `help.are:520`.

Also answers to: `CDONATE`.

Syntax: donate  <object>
        cdonate <object>

The donate command will transfer an object from your inventory to the
donation pit.  If you are a clan member, the cdonate command will donate
the object to your clans donation pit, otherwise, it will work the same
as a normal donate.  Some objects may not be donated, such as quest items,
cursed items, and sub-issue gear.

### `BUY`

Trust: 0. Every character sees this. Source: `help.are:888`.

Also answers to: `LIST`, `SELL`, `VALUE`.

Syntax: buy   <object>
Syntax: list
Syntax: sell  <object>
Syntax: value <object>

BUY buys an object from a shop keeper.
When multiple items of the same name are listed, type 'buy n.item', where n
is the position of the item in a list of that name.  So if there are two
swords, buy 2.sword will buy the second. If you want to buy multiples of
an item, use an * (buy 5*pie will buy 5 pies).  These can be combined into
(for example) buy 2*2.shield, as long as the * is first.

LIST lists the objects the shop keeper will sell you.
List <name> shows you only objects of that name.

SELL sells an object to a shop keeper.

VALUE asks the shop keeper how much he, she, or it will buy the item for.

### `SPLIT`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `help.are:1026`.

Syntax: SPLIT <silver> <gold> <platinum>

SPLIT splits some coins  between you and all the members of your
group who are in the same room as you.  It's customary to SPLIT
the loot after a kill.  The first argument is the amount of silver
the split (0 is acceptable), the second gold (optional), and the
third platinum (optional).
Examples:
split 30        --> split 30 silver
split 20 50     --> split 20 silver, 50 gold
split  0 10     --> split 10 gold
split  5  0  10 --> split 5 silver, 10 platinum

### `HEALER`

Trust: 0. Every character sees this. Source: `rot.are:443`.

The healer decided to grab a quick buck, and now charges for his heals.  Some
services are still free to players of level 30 or below, however.  To see
a full listing of the healer's services, type 'heal' at his residence. To
receive healing, bring plenty of money, and type 'heal <spell>'.

### `PRICES`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `rot.are:566`.

Also answers to: `PRICE`.

New Clan Hall Rooms cost 20 cubic zirconiums.
Boosting the mana and healing gains for a room costs 30 cubic zirconiums.
Making a Healer costs 200 cubic zirconiums.
Extra Mobiles cost 40 cubic zirconiums apiece.

Only cubic zirconiums bought from the jeweler in Midgaard may be used as
payment.

See 'help rooms' for information on ordering extra clan rooms/mobiles.

## Related

- [Currency and shops](../../systems/economy.md)
- [Objects and equipment](objects.md)
- [Information and status](information.md)
