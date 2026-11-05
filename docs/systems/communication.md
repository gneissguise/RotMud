# Communication, Groups, and Clans

**Status:** Reference. Channel gating, the three spoken ranges, tells and their
buffer, the follow and group links, and what a clan index means. Values come from
`ROT1_4Src/src/act_comm.c`, `clans.c`, `handler.c`, and `act_move.c`, and were
checked against the port on 2026-11-04.

## Channels

Five checks decide whether a channel message goes out, and they run in this order, because
that is the order the player experiences:

1. Quiet mode refuses the speaker: `You must turn off quiet mode first.`
2. A revoked channel refuses the speaker: `The gods have revoked your channel priviliges.`
3. A mortal sending one of the two screened words is refused.
4. A mortal in the corner room is refused, whatever they say.
5. Speaking a channel clears the speaker's own off bit, so talking turns it back on.

An empty argument toggles the listener bit instead and still costs the channel's lag,
`max(2, 9 - level)` pulses. A shout is the exception: it costs a combat round and its toggle
is free.

Delivery is a walk of the world list. Every row skips mobiles, skips the speaker, and skips
anyone carrying that channel's `COMM_NO*` bit or `COMM_QUIET`. A tell is the only message with
a private address, so it alone can be held: an away or fighting recipient stores the line in
`Character.BufferedTells` and `replay` drains it, which is what `afk` counts.

The ranges are the reason the three spoken verbs stay apart:

| Verb | Reaches | Lag | Refusals |
| --- | --- | --- | --- |
| `emote` | the room | none | emotions off |
| `yell` | the area | none | shouts off, corner |
| `shout` | the world | one combat round | shouts off, corner |

A tell also sets the recipient's reply address, which is the only thing `reply` reads.

## Groups and followers

Following and grouping are two different links, and the source keeps them apart:

| Link | Field | Set by | Meaning |
| --- | --- | --- | --- |
| follow | `Character.Master` | `follow`, `charm person` | this character obeys that one |
| group | `Character.Leader` | `group` | this character shares that one's rewards |

A group is a star. Every member points at the leader and the leader points at itself or at
nothing, so `is_same_group` resolves both sides and compares the two. That single rule is what
the kill reward, `gtell`, `mass invis`, coin splitting, and the loot rights in `get` already
read.

Following is what makes a mobile obedient: `order` only reaches a follower that is charmed and
only from its own master, and it re-runs the line as that follower, so the follower's own
permissions decide whether anything happens. A charmed follower that stops following loses the
charm, which is why `stop_follower` strips the affect rather than only clearing the link.

Following is also what makes a mobile move. The tail of `move_char` walks the room the mover just
left and drags every occupant whose `master` is the mover, in this order:

1. A charmed follower below `POS_STANDING` runs `do_stand` first, so a sleeping companion is on
   its feet before the door closes behind it. An uncharmed follower gets no such help and is left
   where it lies.
2. A follower that is still not standing, or that cannot see the destination, stays behind.
3. An `ACT_AGGRESSIVE` mobile is refused a `ROOM_LAW` destination: the mover reads
   `You can't bring <follower> into the city.` and the mobile reads
   `You aren't allowed in the city.`, and it stays where it is.
4. Anyone left says `You follow $N.` and runs the same `move_char` with the follow flag set and
   quiet clear, so its own arrival echoes and its own followers resolve in turn.

The whole loop is skipped when the move finished in the room it started from, which is the
source's "no circular follows" guard: without it, two rooms joined in both directions would
bounce a follower back and forth for ever. `enter_exit` carries the same loop with itself in place
of the recursive move, so a gate drags followers the way a door does.

Three events break the web, and all three go through `Followers`:

- `follow` on a new master stops the old follow first.
- `nofollow` sets `PLR_NOFOLLOW` and releases everyone attached, so the flag protects the
  player from the next asker and the release takes effect at once.
- Death, in `raw_kill`, releases the dying character's own master, its followers, and its
  group, whose members each become their own leader rather than being dissolved.

## Clans

A clan is an index into `clan_table`, held on the character as `Character.Clan`. Row 0 is the
clanless entry, row 1 is `loner` (the only independent clan a player can be put in), row 2 is
`example`, rows 3 to 13 are placeholders, and row 14 is `rot` itself. A row carries the death
room, the hall entrance, the pit vnum, and two flags: `independent`, which excludes a character
from the clan channels, and `pkill`, which decides whether the clan may fight other players.

Three fields describe a character's place in a clan, and they are set independently:

| Field | Set by | Meaning |
| --- | --- | --- |
| `Character.Clan` | `guild`, `member`, a login document | the clan they belong to |
| `Character.Clead` | `clead`, and `member` for the leader | the clan they lead |
| `Character.Invited` | `member`, an invitation from a leader | the clan awaiting their answer |

`is_clan` is a zero test on the first, `is_clead` a zero test on the second, so a character can
lead a clan they are not in and nothing in the source prevents it.

Two channels hang off the clan table. `clan` is the `{F` channel and reaches the members of the
speaker's own clan; it is the only channel with no lag and no profanity screen. `cgossip` is the
`{E` channel and reaches every clan at once plus the immortals, and it does screen the two words
the public channels screen. Both refuse a clanless mortal, and both are toggled by an empty
argument, which sets `COMM_NOCLAN` or `COMM_NOCGOSSIP` and silences the listener.

Equipping also reads the clan. An object whose prototype carries a clan index can only be worn
by a member of that clan, and one carrying a class index only by that class; an immortal passes
both, and a mobile has neither to compare. A piece the wearer may not use is zapped off and
dropped rather than equipped, which is the source's `equip_char` behaviour.

The runtime roster of `clans.c` does not exist in practice. `load_clanlist`, `save_clanlist`,
and `update_clanlist` all skip a clan whose extended name reads `Unused`, and every row of
`clan_table` carries exactly that, so no roster is ever loaded, no `<clan>.cln` file is ever
written, and `do_clanlist` prints its frame with no clan rows, no member counts, and no leader
names. The port keeps no roster either, and `clan list` prints the frame.

## Related

- [Command dispatch](../reference/commands.md): the channel rows and their lag columns.
- [ANSI and prompt](../reference/ansi-and-prompt.md): the per-channel colour overrides.
- [Combat](combat.md): the clan, tier, and level rules a fight is refused by.
