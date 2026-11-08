# Staff Tools

**Status:** Reference. Everything a staff member runs that reaches past their own
character: the command dumps, travel, the connection directory, wiznet, logging
and snooping, switching bodies, the dumps, the pager, and the password exchange.
Values come from `ROT1_4Src/src/act_wiz.c`, `act_info.c`, `comm.c`, and `interp.c`,
and were checked against the port on 2026-11-04.

## The command table dumps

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

## Staff travel

`at` and `goto` share a location search: a room vnum, then a visible character anywhere in the
world, then a visible object anywhere in the world. `at` runs a level 104 row, so a builder who
is not an immortal can still try a line against a room they are not in; it moves the character,
dispatches the rest of the line through the interpreter, and moves them home only when the
character is still in the world, because `at <room> quit` removes them. `goto` is immortal only,
stops any fight on the way out, refuses a private room that already has more than one occupant,
and prints the arrival line to the room it lands in before looking.

Both print the plain swirling mist lines. The customised pair comes from `poofin` and `poofout`,
which are not ported, so the port leaves the hook where the source has it.

## The connection directory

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

## The wiznet channel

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

## The log and snoop block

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

## Switching bodies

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

## The staff dumps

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

## The pager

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

## The password prompt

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

## Building items

The verbs above move staff around and expose state. The verbs that make and change objects are a
separate workflow with its own traps, because each one edits either a prototype or a single live
instance and only one of the two is saved:

- [Item authoring](item-authoring.md): `oedit` for a new prototype, `clone` and `load obj` to spawn
  it, the item value slots, and the `asave` forms that store the result.
- [Item editing](item-editing.md): affects and applies on an existing weapon or armor, the full
  `set obj` field set with its level ladder, and `string obj` for one live copy.
- [Item flags](item-flags.md): the extra, wear, and weapon vectors through `oedit` and
  `flag obj`, with the word tables and the slot and spelling traps.
- [Item cookbook](item-cookbook.md): the four common jobs as worked transcripts, finding an item,
  cloning one, building a prototype from an old one, and retuning its stats.

## Related

- [Security model](../architecture/security.md): the trust ladder these verbs gate on.
- [WebSocket protocol](../protocol/websocket.md): the descriptor a session stands for.
- [Command dispatch](../reference/commands.md): the ordered table the dumps walk.
- [Play and display](../systems/play-and-display.md): what the player sees of all this.
