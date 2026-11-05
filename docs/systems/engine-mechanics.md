# Engine Mechanics

**Status:** Reference. Every rule on this page is implemented in the port.
Values come from `ROT1_4Src/src/merc.h`, `fight.c`, `update.c`, and `db.c`, and
were checked against the port on 2026-11-04.

This page is being split by subsystem, because one file for every rule got too
long to read. Start with the page you need:

| Topic | Page |
| --- | --- |
| Vitals, `update_pos`, position verbs, doors, containers, food, drink, stun | [Vitals and position](vitals-and-position.md) |
| The violence round, damage, the eleven skills, death, corpses, money | [Combat](combat.md) |
| Hit, mana, and movement regen, conditions, the light timer, the void | [Regeneration](regeneration.md) |
| Sector costs, gates, and the drifting chain | [Movement](movement.md) |
| Wearing a piece, the two affect lists, two-handed rules, item decay | [Equipment](equipment.md) |
| The affect engine, casting, every spell family, procs, shields, pets, `identify` | [Affects and spells](affects-and-spells.md) |
| Channels, tells, follow and group links, clans | [Communication](communication.md) |
| The three tiers, carry weight, shop pricing | [Economy](economy.md) |
| The entity graph, clock and weather, player clock, resets, mobiles, specials, music | [World, time, and resets](world-and-time.md) |
| The stealth grab bag and the invariants | the sections below |

The file formats that feed these rules are in
[the area specification](../formats/area-file-spec.md).

## Body and world

Vitals, `update_pos`, the position verbs, the door verbs, containers, food and
drink, `pick`, and the stun counter now have their own page,
[vitals and position](vitals-and-position.md).

## Combat

The violence round, the damage ladder, the eleven combat skills, the attack
rules, and what a death leaves behind now have their own page,
[combat](combat.md).



## Affects and spells

The affect engine, casting order, every spell family, the weapon procs, the
elemental shields, the pets a spell can make, and `identify` now have their own
page, [affects and spells](affects-and-spells.md).

















## Regeneration

The hit, mana, and movement formulas, the four condition counters, the light
timer, the idle timer, and the void now have their own page,
[regeneration](regeneration.md).


## Movement and equipment

Sector costs and the gate and chain logic are in [movement](movement.md).
Wearing a piece, the two affect lists, the two-handed rules, and item decay are in
[equipment](equipment.md).

## Communication and clans

Channel gating, the three spoken ranges, tells and their buffer, the follow and group links,
and the clan table now have their own page, [communication](communication.md).

## Currency and shops

The three tiers, the carry weight coin costs, and the buy and sell price ladder now have
their own page, [economy](economy.md).

## World and time

The entity graph, the game clock and the weather, the player clock, the tick order, area
resets, mobile movement, special procedures, and the music phase now have their own page,
[world, time, and resets](world-and-time.md). `mock` and the voodoo dolls are described in
[combat](combat.md), which is where the swings and the fight rules they lean on live.











## 12. Stealth and theft

Three bits and two affect rows describe whether anybody can see a character. They are kept in
step by hand, which is why the verbs that clear them touch all of them at once.

| State | Lives in | Cleared by |
| --- | --- | --- |
| Hidden | `AffectedBy.Hide` | `hide` (before it rolls), `visible` |
| Sneaking | `AffectedBy.Sneak` plus a `sneak` affect | `sneak` (before it rolls), `visible`, the affect tick |
| Invisible | `ShieldFlags.Invisible` plus an `invis` or `mass invis` affect | `visible`, the affect tick on the shield bit |

`hide` and `sneak` both strip their own state first and then roll the learned percentage, so a
second attempt is not a top-up: a character who fails loses what the last attempt won. `sneak`
goes through `AffectEngine`, so the tick that expires affects takes it away too; `hide` is a bit
with no affect row behind it, so nothing but `hide` itself, `visible`, or a fight clears it.

The bits matter because `can_see` reads them. A sneaking character vanishes from a viewer without
`detect hidden` when a percentage roll lands under
`skill + dexterity * 3/2 - viewer intelligence * 2 - (viewer level - sneaker level * 3/2)`, and a
hidden one is simply hidden; both stop applying once the character is fighting. The other three
predicates carry one clause each that a reader can feel: `can_see_room` refuses a mortal whose
clan is not the room's clan, `room_is_private` refuses an owned room to everybody including its
owner, and `can_see_obj` hides an exit object from everyone (holylight included), spares a potion
for a blind reader, shows a lit torch or a glowing object in the dark, and hides everything else
in an unlit room from a reader without infravision.

`steal` is the only verb that reads somebody else's purse. Its refusals run in this order, and
each one is a separate early return in `act_obj.c`:

1. No `what` or `whom`: `Steal what from whom?`
2. The mark is not in the room: `They aren't here.`
3. The mark is the actor: `That's pointless.`
4. `Fight.IsSafe`, which covers the safe room, the shopkeeper, the pet, and the level spread.
5. The mark is a mobile that is already fighting: `Kill stealing is not permitted.` twice.

The lag from the `steal` skill is charged after those, so a refused attempt is free and a rolled
one is not. The percentage takes `+10` when the mark is awake and `-50` when it is asleep, and
the attempt fails outright for a player in no clan, whatever the roll says. That clause is a
ROT 1.4 rule rather than a port accident: the source refuses a clanless thief so that a mark
cannot be farmed by somebody with nothing to lose.

A failed attempt writes `Oops.` to the thief, `$n tried to steal from $N.` to the room, and
`$n tried to steal from you.` to the mark, then has the mark yell one of four coloured insults
and, when the mark is a mobile, swing back through the combat round at whatever position the
thief is in. A failed attempt against a player also reaches the staff on the flags channel,
which is the only report the source makes of it.

### Reading a command line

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

### Colour

Three things decide what a player sees. `PLR_COLOUR` turns the brace transform on at all. The
stored `Color` selection is applied after every reset, so a player can pick a terminal colour
without a colour code in every string. The twenty-two per-channel overrides then win over a
channel token's built-in colour, with zero meaning "use the channel's own colour". The overrides
live on the character rather than in the writer, because the writer runs per message and a
palette rebuilt per message would be twenty-two bytes of garbage each time.

### Emotes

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

### Tracking

Every step a character takes is written into a twenty-entry ring on the character, replacing
the oldest entry. Movement writes it on the way out of a room; a recall writes the room it left
with a zero destination, because a recall is not a step through an exit. That zero is load
bearing: `track` walks the ring for an entry whose source room is the tracker's room, matches
the destination against each exit, and reports a direction. An entry with no matching exit is
the source's `$N seems to have vanished here.`, which is what a recall leaves behind and what
makes a recall untraceable.

The search is two passes: every player in the world first, then mobiles in the same area only,
because a mobile is worth reporting from inside its own area. Both passes cost movement. A
failed roll costs half a step and reports no tracks, so a hunt is never free.

`peek` is the other awareness skill and is deliberately loud: a victim who can see the peeker
is told `$n peers intently at you.` before the roll resolves. The roll only decides whether the
inventory is listed.

### Recall

`recall` picks a destination in this order: a clan hall, unless the clan's hall is the altar;
the evil temple for an evil-aligned character, the ordinary temple otherwise. A character with
no destination, a room flagged `ROOM_NORECALL`, or the curse affect at or below hero level is
refused. Recalling out of a fight costs experience and, for a player who was the aggressor
against another player, a quarter of their hit points. The pet recall is a recursive call with
the pet as the actor, which is how a pet inherits its master's hall and temple.

### Off-hand weapons

`second` wields a second weapon in `WEAR_WIELD_SECONDARY`. The refusals, in source order: the
object is not carried, it is not a weapon with the wield flag, a shield is worn, an item is
held, the level is past the class ceiling, no primary weapon is wielded, either weapon is
two-handed, the off-hand is heavier than the primary, or the character cannot carry the extra
weight. A successful wield prints a confidence line drawn from the product of the weapon skill
and dual wield, halved.

`envenom` covers food, drink, and edged weapons. Food takes a poison marker and cannot be
blessed or fireproof; a weapon takes a `TO_WEAPON` affect carrying `WEAPON_POISON` and must not
be blunt, already special, or already envenomed.

### The command table dumps

`commands` and `wizhelp` are one walk over the ordered table with two gates, and both read the
`show` column that every row carries:

- `commands` keeps a row whose level is under hero, at or under the reader's trust, marked shown,
  and either first tier or available to a classed or heroic character.
- `wizhelp` keeps a row marked shown and at or under the reader's trust, when it is either
  immortal-only or second tier.

Names print twelve wide, six to a row. Because a row's `show` column is what decides presence,
`recall` appears in `commands` while its `/` alias does not, and the immortal rows stay out of
the mortal dump no matter how the reader's trust compares.

`areas` is a different shape: it halves the loaded area list and prints index `i` beside index
`i + half`, so reading order runs down each column. The half is a floor division, which means an
odd count silently drops the final area, and every brace in the assembled row becomes a bracket,
so a credit string carrying colour tokens prints them literally.

### Staff travel

`at` and `goto` share a location search: a room vnum, then a visible character anywhere in the
world, then a visible object anywhere in the world. `at` runs a level 104 row, so a builder who
is not an immortal can still try a line against a room they are not in; it moves the character,
dispatches the rest of the line through the interpreter, and moves them home only when the
character is still in the world, because `at <room> quit` removes them. `goto` is immortal only,
stops any fight on the way out, refuses a private room that already has more than one occupant,
and prints the arrival line to the room it lands in before looking.

Both print the plain swirling mist lines. The customised pair comes from `poofin` and `poofout`,
which are not ported, so the port leaves the hook where the source has it.

### Service counters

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

### Training and the group table

Three currencies buy knowledge, and they are not interchangeable without a trainer:

- A practice buys a percentage of a skill the character already knows, through `practice`.
- A training session buys a vital, through `train`.
- A training session also buys a whole group or a single skill, through `gain`.

`gain` needs a mobile carrying `ACT_GAIN` in the room. Its four fixed words move value between the
currencies: `convert` spends six practices for a session, `study` spends a session for six
practices, and `points` spends two sessions to buy one creation point back and then recomputes
the experience total from the cheaper level cost. Everything else is a group name first and a
skill name second, in that order, because a name can be both.

The price of a group is its `rating` column for the character's class, and zero or negative means
the class cannot buy it at all. That column is fourteen entries wide, one per class, and it lives
in the generated table beside the member list. A skill is priced the same way from the skill
table's own `rating` column, and a spell cannot be bought singly at all: `gain` answers that the
whole group is needed, which is why the listing skips every spell row.

Holding a group is tracked separately from knowing its skills. `group_known` is its own ledger on
the character, because a group can be held while one of its member skills is still at one
percent, and buying the same group twice is refused on the ledger rather than on the skills.
Creation and training both write that ledger, so the two paths cannot disagree.

`groups` and `class` are three views of the same table over the same ledger: what the character
holds, the whole table, and one group's members. `class` prices each member by the level the
character's class learns it, so a member the class never learns is simply absent.

### The boards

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

### The connection directory

Every staff verb that reaches across sessions needs the same answer: who is connected, and with
what? The transport already keeps a registry of descriptors, but the command layer cannot see it and
should not learn what a socket is. `IConnectionDirectory` is that seam. It exposes one method,
`Snapshot()`, returning `SessionInfo` records of an id, the character once the descriptor is past
login, the state number, and the host. The interface lives in `RotMud.Commands/Interp` and the
implementation, `SessionDirectory`, in `RotMud.Server/Net`, over the registry the server already
had.

`CommandContext.Connections` carries it and is optional. A handler that needs the view refuses
politely when it is absent, which is the REPL and unit-test case; `GameCommandExecutor` supplies the
real one, and `CommandContext.For` propagates it so a nested dispatch keeps the same picture. Two
session semantics matter once more than one verb starts reading the directory:

- A descriptor that is connected but still in the login state is a session. It counts toward the on
  total and prints `(none)` where a name would go, exactly as the source's name field is empty.
- The listing hides what the reader could not see in game: mobiles never appear, and neither does
  anybody above the reader's level or invisible to them, so an immortal's listing is not a
  privilege escalation.

The directory has grown past that first snapshot. Besides `sockets`, it now answers `snoop` (is
there a session to read, and can the watcher be pointed at it), `switch` and `return` (move a
connection between bodies), and `mstat` (which host is behind this character). `disconnect`,
`wizlock`, and the cross-session cases of `teleport` are the remaining callers, and none of them
are blocked on missing mechanics any more.

### The wiznet channel

`wiznet` is one preference vector and one broadcast. The vector is `Character.Wiznet`, saved with the
character, and its twenty options come from `wiznet_table` in `WiznetTable`: a word, a bit, and the
trust floor that may toggle it. A bare `wiznet` flips the `on` bit, `status` prints what is set,
`show` prints what the reader's trust reaches, and any other word flips one option.

`WiznetBroadcast` is the helper every staff command announces through, and it applies the source's
eligibility test in one place: a playing player who is a hero or has a class at or above half the
class count, who holds `WIZ_ON`, whose vector holds the requested bit and not the skip bit, whose
trust reaches the floor, and who is not the speaker. The line is expanded per reader with the
speaker in the `$N` slot, because the source passes the speaker as `act`'s second party and every
wiznet string names them that way.

Trust floors matter twice over: they decide who may toggle an option and, through the caller's
`min_level`, who receives the line. Most calls pass the speaker's own trust, so a line is whispered
to equals and above rather than down the ladder, and `WIZ_SECURE` exists to keep the sensitive ones
away from a reader who asked for everything else.

The five echoes are a smaller thing with the same shape: pick an audience, then send an optional
bracket and the line as typed. The bracket appears only for a reader at or above the speaker's
level, which is how a staff member can see where an echo came from while the players cannot.

Five lines run without a command behind them, which is why they were the last piece of the channel
to land: the area reset (`<name> has just been reset.` on `WIZ_RESETS`, sent by the area pass
through a callback the core hands it), the level gain (`$N has attained level <n>!` on `WIZ_LEVELS`,
once per level of a batch), the two clan penalties `noclan` sends (`allows` and `forbids` on
`WIZ_PENALTIES`, skipped by anybody who hides penalties behind `WIZ_SECURE`), the failed theft
against another player (`tried to steal from <victim>.` on `WIZ_FLAGS`), and the burnt offering
`sacrifice` sends up (`$N sends up $p as a burnt offering.` on `WIZ_SACCING`).

### The log and snoop block

`interpret` writes each accepted line twice before dispatching it: to the server log when the
character carries `PLR_LOG`, when the global log-all switch is on, or when the row is `LOG_ALWAYS`
and the speaker is not the implementor; and to whoever holds the snoop, as typed. `StaffLog` is that
block, and it runs after the table scan, so a line that misses the table is still logged and
snooped, which is what the source's terminating row policy produces.

Both writes go through the sink rather than the world, because both need a descriptor: `LogCommand`
hands the line to the server log and `SnoopLine` copies it to the reader's connection. That keeps
the command and interpreter layers free of transport types, and it lets a test assert on a snoop
without a socket.

Two details are worth knowing because they surprise:

- A `LOG_NEVER` row blanks the line before either consumer sees it, so a password typed at a command
  prompt reaches neither the log nor a snooper.
- The secret announcement rebuilds the line into a `wiznet` message, which runs it through the `$`
  expansion a second time. A typed `$` therefore expands in the announcement, exactly as it does in
  the C server, and that is kept rather than fixed.

### Switching bodies

`switch` moves a connection into a mobile; `return` moves it back. The descriptors belong to the
transport, so the swap is asked of the connection directory and the commands keep only the
refusals and the announcement. What the model adds is `Character.Original`: the body records the
player puppeting it, which is what `mwhere` prints as `(in the body of ...)`, what `switch` tests to
refuse a second body, and what `TrustResolver` reads before anything else.

That last point is the one that matters. The source reads `desc->original` at the top of `get_trust`,
so a switched body answers with its puppeteer's trust. Without it, `return` (immortal at the table)
is unreachable from inside the body it is meant to leave, and every gated verb a staff member tries
from a puppet refuses.

`switch` copies the prompt and the comm word into the body, and `return` frees the prompt again; the
comm word is left behind on the mobile because that is what the C does.

### The staff dumps

`stat` is a dispatcher with a fallback: `room`, `obj`, `char`, and `mob` choose a dump, and a bare
word is tried as an object, then a character, then a room. Each dump prints one field per line,
which is what a builder reads on a narrow terminal, and the flag vectors go through the `FlagNames`
family so `act`, `comm`, `off`, `form`, `parts`, `wear`, and `room` all name their bits the way the
source names them.

`memory` reports the loaded table counts. Four of the source's counters have no managed meaning, so
they are replaced rather than faked: the affect total is the live count on characters and objects
instead of an allocator high-water mark, and the string, permit, and block counters are one managed
heap figure. `dump` reports the same numbers to `mem.txt` through the queued report channel and says
nothing on screen, because the pulse loop may not write to the disk; the C writes `mem.dmp`
synchronously and the port cannot.

`mwhere` and `owhere` are the two world searches, and both look where the character is standing
before sweeping the world, with the `2.keyword` form picking the second match. `mwhere` with no
argument lists the players on, which is a descriptor scan in the source and therefore shows a
switched body as its puppeteer; an ordinary mobile has no connection and never appears.

### The pager

`page_to_char` translates a listing's brace tokens and then hands it to `show_string`, which copies
out at most `ch->lines` lines, writes them, and leaves the rest staged on the descriptor. The port
splits it the same way: `Pager` holds the text and the offset on `DescriptorData`, and each call
writes one page through `PromptWriter`, so colour and the leading break are the writer's business
rather than the pager's.

Two consequences follow, and both matter more than the paging itself.

- A waiting page consumes the next line. `read_from_buffer` checks `d->showstr_point` before it
  looks at the connection state, so the pager outranks the string editor, the OLC editors, and the
  command table. The port asks the pager first in `DescriptorRouter`, for the same reason: an empty
  line asks for the next page and any word throws the rest of the listing away, and neither reaches
  the interpreter.
- A page length of zero sends everything at once. `scroll 0` sets it, and a browser terminal with
  scrollback is the case the pager was never written for, which is why the row is last in the family.

`Character.Lines` holds the value and is saved under `Scro`. `PageLengths` records the source's own
arithmetic, including the inconsistency it inherits: `PAGELEN` is 22, `do_scroll` stores the count it
reports minus two, and a new character boots at the unreduced 22, so `scroll` on a fresh character
reports 24 lines per page. Page breaking differs in one detail. The source breaks between the two
characters of a `\n\r` pair and carries the second into the next page; the port ends each page on the
whole break, which is the same bytes in the same order.

### The password prompt

`do_password` reads `password <old> <new>` and compares the old value with `crypt` inline. That
cannot survive the move to Argon2id: a verification at the project floor costs sixty four mebibytes
and three passes, which is far too long to spend on the pulse thread. `PasswordFlow` therefore keeps
the exchange on the descriptor, the way the `nanny` states keep login on it: `password` turns on the
mask and asks for the current value, the verify runs on the thread pool, and the answer comes back
through `MudWorld.EnqueueAction`. A second prompt collects the replacement, which is hashed on the
pool and written by `CharacterRepository.SetPasswordHashAsync`, a statement that touches only the
hash and the timestamp so it cannot race an autosave.

The refusals are the source's. A wrong password costs `WAIT_STATE(ch, 40)`, which is the ten seconds
the message promises, and ends the exchange rather than re-prompting. A replacement shorter than five
characters is refused. A mobile is ignored in silence. The one dropped check is the tilde, which
guards the player file format the port does not have.

`wedpost` belongs to the same group and shares none of the machinery: it toggles one flag at the
`ML` gate, which is `MAX_LEVEL`, and neither `fwrite_char` nor `fread_char` mentions the flag, so the
right lapses on the next login exactly as it does in the source.

### The display layer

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
says ` is here.`, not ` is standing here.`, so each position carries a verb for the furniture case and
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


## 13. Invariants

- Do not introduce copper or a 4-tier currency.
- Do not add a second copy of a rule that now lives on a split page. The vitals and position
  invariants are in [vitals and position](vitals-and-position.md), and the combat ones are in
  [combat](combat.md).

## Related

- [Vitals and position](vitals-and-position.md)
- [Combat](combat.md)
- [Classes, races, and progression](progression.md)
- [Area file specification](../formats/area-file-spec.md)
- [Command dispatch](../reference/commands.md)
