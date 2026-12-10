# Play and Display

**Status:** Reference. How a typed line is rewritten, what colour a message gets,
how an emote reads differently to each observer, what the six boards store, and
the three routines that describe a character or an object. Values come from
`rot14-src/src/act_comm.c`, `act_info.c`, `note.c`, and `comm.c`, and were
checked against the port on 2026-11-04.

## Reading a command line

A line is rewritten before it is interpreted, and the rewrite happens once:

1. A character with a prefix gets it prepended, unless the line starts with `prefix`.
2. A player with aliases gets the first word replaced by its substitution, unless the line
   starts with `alias`, `una`, or `prefix`.
3. The rewritten line is trimmed, `AFF_HIDE` is cleared, and the command table is scanned.

Neither step recurses, so an alias that expands to another alias stops after one replacement.
The prefix is also written after every prompt, which is why one string serves both jobs: a player
who sets `tell thoth` is reminded what they were doing and saves the typing.

`forget` is the other half of a line: it keeps up to five names, and the channel broadcast
delivers nothing from a speaker a recipient has forgotten. The source spells that check out in
each of `do_ooc`, `do_gossip`, `do_qgossip`, `do_grats`, `do_quote`, and `do_ask`; the port puts
it in the one shared channel loop.

## Colour

Three things decide what a player sees. `PLR_COLOUR` turns the brace transform on at all. The
stored `Color` selection is applied after every reset, so a player can pick a terminal colour
without a colour code in every string. The twenty-two per-channel overrides then win over a
channel token's built-in colour, with zero meaning "use the channel's own colour". The overrides
live on the character rather than in the writer, because the writer runs per message and a
palette rebuilt per message would be twenty-two bytes of garbage each time.

See [ANSI and prompt](../reference/ansi-and-prompt.md) for the token table itself.

## Emotes

An emote is a line one player writes and everybody in the room reads slightly differently. Two
courtesies apply, and both live in the per-observer rewrite:

- A name in the text becomes `you` for the person it names.
- A name followed by `'` becomes `your`, and a name followed by `s` swallows the `s`, so a plural
  reads as one.

`pmote` expands the line through `act`, which is what turns `$n` into the speaker's name for
each reader; `smote` sends it verbatim, which is why it insists the speaker's own name appears.
Neither reaches a mobile, because the source skips every occupant without a descriptor and a
mobile in this engine has none.

`pose` is the other kind of emote: a fixed line from `pose_table`, chosen by a band no higher
than the character's level so a low-level character cannot show off a high-level pose, and a
class slot that folds the second half of the class list onto the first.

## The boards

Six boards share one routine: `note`, `idea`, `penalty`, `news`, `changes`, and `weddings`. Each
is an ordered list on the world, appended to on post and numbered from the head, which is what the
source's linked lists did.

Read state is one stamp per board, not a flag per note. A note is unread when its posting stamp is
newer than the reader's stamp for that board, so `catchup` is a single assignment and the store
never has to remember who read what. The six stamps travel in the character document. A note also
counts as read when the reader wrote it, and it is invisible entirely when it is not addressed to
them:

- `all` in the recipient list addresses everybody.
- `immortal` addresses anyone at immortal trust or above.
- A clan name addresses that clan's members.
- An exact name match addresses that player.

A draft in progress lives on the character and is not saved, so an unfinished note is lost on
logout, exactly as the source leaves it.

Writing is gated: `news` needs knight trust, `changes` needs creator trust, `weddings` needs the
`wedpost` flag or immortality, and the `penalty` row is immortal at the table. `bug` and `typo` are
not boards at all: they append a timestamped row to the report table.

The store holds one row per note in the `notes` table, in board order, which is the same record the
source kept, one file per board named as `merc.h` names them (`notes.not`, `ideas.not`,
`penal.not`, `news.not`, `chang.not`, `wedds.not`) with `Sender`, `Date`, `Stamp`, `To`, `Subject`,
and `Text` fields and tilde terminated strings. Those files are still readable: when the table is
empty, boot imports them once and never touches them again. Commands run on the pulse loop, so a
post or a removal snapshots the boards and queues the write; a background worker performs it. The
queued item carries the snapshot, so the rows match what the command saw rather than whatever the
loop has done since.

The ten day expiry sweep runs from `count`, which is the only thing in ROT 1.4 that watches the host
clock cross noon. The sweep covers the `note` and `idea` boards only; the four staff and
announcement boards are kept for ever. It also keeps the source's bug: it counts the notes older
than 864000 seconds and then removes that many from the **head** of the board, so a board only
loses its true oldest entries when the posting order happens to agree with the age order. A board
with mixed ages therefore loses some young notes and keeps some old ones, which is what a running
ROT 1.4 server has always done.

## The display layer

Everything a player reads about a character or an object goes through three routines in
`act_info.c`, and all three come in two forms. A viewer without `COMM_LONG` sees a bracket whose
dots the set flags overwrite, and a viewer who set `long` sees the same facts spelled out as
parenthesised words.

The character block (`show_char_to_char_0`) fills twelve slots: invisible, hide, charm, pass door,
faerie fire, the ice, fire, and shock shields, the evil and good auras, sanctuary, and the quest
marker. The auras are the odd pair: they need the viewer to carry the matching detection, so two
people looking at the same character see different letters. `CharacterAffixes.Status` copies the
template, overwrites the slots, and drops the whole bracket when nothing was written, which is how
the source tests the string against its own template. `AFK` and `Wizi` follow the bracket in both
forms and sit outside it, and `TWIT` follows both branches.

The position clause is the part that does not generalise. A standing character with no furniture
says `is here.` with a leading space, not `is standing here.` with one, so each position carries a verb for the furniture case and
a whole tail for the floor case. Furniture is named with the preposition its `value[2]` flags select:
`at`, `on`, or `in`.

The character view (`show_char_to_char_1`) ends with the elemental shield lines, the worn sheet, and
the automatic peek. The sheet walks `where_order` rather than slot order and skips anything the
viewer cannot see. The peek is free: an observer who set `autopeek` and makes the skill roll reads
the target's inventory, and that is the only way this half of the skill ever trains, because the
`peek` command itself is a different code path.

The object form (`format_obj_to_char`) has its own bracket of seven slots: invisible, evil with
detect evil, blessed with detect good, magical with detect magic, glow, hum, and quest. It rejects an
object with no long description even when only the short one was asked for, so a listing can only
show objects an area file actually described. `show_list_to_char` then drops worn and invisible
objects, merges identical lines for a mobile or combining viewer, and puts a two column count where
an unmerged line carries five spaces. `inventory`, `look in`, `peek`, and the `is using:` sheet all
share it.

Two of the sheets carry columns of their own. `who` writes the clan column between the quest marker
and the status flags, and only for a character who has a clan, because row zero of the clan table
holds blanks. `score` builds its remaining lines straight from `do_score`, including the alignment
band, which shares a line with the alignment number from level ten.

## Related

- [Command dispatch](../reference/commands.md): the table the rewritten line is scanned against.
- [ANSI and prompt](../reference/ansi-and-prompt.md): the tokens behind the colour section.
- [Communication](communication.md): the channel loop that honours `forget`.
- [Staff tools](../operations/staff-tools.md): the pager and the log that carry these lines.
- [The game help manual](../game/README.md): the text `help` pages out, which is what the pager
  in this file is usually carrying.
