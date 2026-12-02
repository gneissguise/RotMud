# Help Sources

**Status:** Reference. Where every help record comes from, what the generator
changed, and what is still unreachable. Checked against the shipped files on
2026-11-05.

The manual under `docs/game` is only as trustworthy as its provenance, so this
page records the files behind it. The boot reads them in this order and the
first record to match a keyword wins.

| Order | File | Records | How it is read |
| --- | --- | --- | --- |
| 1 | `rot14-src/area/help.are` | 166 | First entry in `area.lst`. |
| 2 | `rot14-src/area/group.are` | 120 | Fourth entry in `area.lst`. |
| 3 | `rot14-src/area/rot.are` | 36 | Third entry in `area.lst`. |
| 4 | `rot14-src/area/olc.hlp` | 22 | Fifth entry in `area.lst`, loaded as an area file. |
| 5 | `content/licensing.are` | 3 | Licence overlay, appended after assembly. |
| 6 | `content/game-help.are` | 5 | The port's extra file, appended last. |

The 57 playable areas that follow `olc.hlp` in the listing carry no `#HELPS`
section, so they contribute no topics.

## Why the port carries an extra help file

Three upstream files hold help text that the server never loaded, and two of
them cannot be loaded as they sit.

`rot14-src/area/helpclan.are` is not in `area.lst`, so its three clan pages were
dead. Its third record is also malformed: the keyword line `-1 Justice Just ice`
has no trailing tilde, so a loader would swallow the body into the keyword and
then read the `#` of the next section as a level number.

`rot14-src/doc/surrender.hlp` holds one well-formed record but has neither a `$`
help terminator nor a `#$` section terminator, so the help loop would read past
the end of the file looking for one.

`rot14-src/` is read-only, and its recorded copyright notices have to keep
shipping with the build, so neither file may be repaired in place. Instead
`content/game-help.are` holds one copy of each record, in this order:

| Topic | Origin |
| --- | --- |
| `story` | Written for this port. `summary` has always advertised it and the source ships no record, so `help story` answered "No help on that word." |
| `surrender` | Copied from `rot14-src/doc/surrender.hlp` with the section terminators added. |
| `Predators`, `Darkness`, `Justice` | Copied from `rot14-src/area/helpclan.are`, with the missing tilde after the Justice keyword line restored. |

The file is appended after the corpus, so an extra topic can never shadow a
topic the corpus already owns. `ExtraHelpTests` pins both halves of that: the
five records load, and a corpus record with the same keyword still wins.

## The clan pages describe clans you cannot join

`ClanTable` ships with fifteen rows and none of them is live: every row points
its entrance at the clan altar and eleven are named `empty_*`. The twelve clan
pages in [Clans](../player/clans.md) are therefore background reading. The
verbs work, and a character may hold a clan number, but a stock install has no
joinable clan behind any of the twelve.

## Shadowed records

Two keywords are defined twice, and the manual shows both records because both
exist in the data.

- `steal` at level 0 in `help.are` is the command, and `steal` at level -1 in
  `group.are` is the skill. `help steal` answers from the command record, so the
  skill page is the one marked shadowed.
- `rot`, `rom`, and `merc` are defined in `rot.are` and again in
  `content/licensing.are`. The corpus loads first, so `help rot` prints the
  `rot.are` text and the overlay copies are unreachable through `help`. Both
  are reproduced on [Licences and credits](../legal/credits.md), because the
  overlay is the text the port is actually relying on to meet its terms.

## What stays unreachable

These are recorded rather than fixed, so nobody hunts them twice:

- `rot14-src/area/helpclan.are` and `rot14-src/area/proto.are` are still not in
  `area.lst`. The first is copied into `content/game-help.are`; the second holds
  only a terminator and no topics.
- `help wizlist` has no record. The source commented the help lookup out and
  replaced it with a banner generated from `wizlist.txt` at runtime.
- `commands`, `wizhelp`, `socials`, and `areas` print tables the server builds
  from its own command, social, and area indexes rather than from a `#HELPS`
  record. They are documented in [Command dispatch](../../reference/commands.md)
  instead.

## What the generator changes

Only presentation, and only two things: ROT brace colour tokens are removed and
tabs are expanded to eight-column stops. [The manual index](../README.md)
records the rest of the rules, including why a leading period disappears and why
a leading asterisk is escaped.

## Related

- [The game help manual](../README.md): what the pages are and how to
  regenerate them.
- [Keyword index](topic-index.md): every record in lookup order.
- [Area file specification](../../formats/area-file-spec.md): the `#HELPS`
  grammar.
- [Third-party notices](../../../THIRD-PARTY-NOTICES.md): the obligations that
  keep the licence records readable.
