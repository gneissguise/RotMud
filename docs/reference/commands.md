# Command Dispatch Reference

**Status:** Reference. All 306 active `cmd_table` rows are bound, in source
order. Behaviour is taken from `rot14-src/src/interp.c`, `handler.c`, and
`merc.h`, and was checked against the port on 2026-11-04.

For what a given verb needs and what it says when it refuses, with a worked
session, see [the command catalogue](command-catalogue.md). For what the handler
behind a word actually does, see [command implementations](command-implementations.md).
This page is the machinery they share. The code lives in
`src/RotMud.Commands/Interp/` (`CommandTable`, `Interpreter`, `CommandDef`,
`TrustResolver`, `ICommandSink`), `src/RotMud.Commands/Lookup/`
(`ArgumentReader`, `KeywordResolver`, `Visibility`), and
`src/RotMud.Commands/Verbs/` (`SendToCharacter`, `LookCommand`,
`MovementCommands`, `SayCommand`).

## 1. Dispatch pipeline

`interpret` runs on the pulse loop for every input line. In order:

1. Replace every `~` with `-` (`smash_tilde`), so player text cannot corrupt
   the tilde-delimited save format.
2. Strip leading whitespace. An empty line returns immediately.
3. Clear `AFF_HIDE`.
4. Reject a frozen player (`PLR_FREEZE`) with a message.
5. Extract the command word.
6. Scan the ordered command table.
7. Log and snoop if required.
8. If no command matched, try the social table, then reply `Huh?`.
9. Check position. Dispatch the handler. Call `tail_chain`.

## 2. Command word extraction

Two paths, matching the C code:

- If the first character is not a letter or digit, the command is that single
  character and the rest of the line becomes the argument. This is how `'`
  works as a command.
- Otherwise `one_argument` copies the first whitespace-delimited token and
  skips the spaces that follow it.

`one_argument` truncates a token at `MAX_INPUT_LENGTH` (256). The input line
itself is capped earlier: `read_from_buffer` drops a line longer than 254
characters with "Line too long." before any command lookup happens.

## 3. Table entry

```c
struct cmd_type
{
    char * const name;
    DO_FUN     *do_fun;
    sh_int      position;
    sh_int      level;
    sh_int      tier;
    sh_int      log;
    sh_int      show;
};
```

| Field | Meaning |
| --- | --- |
| `name` | Lowercase command word. Table order is significant. |
| `do_fun` | Handler delegate |
| `position` | Minimum `POS_*` value required to run |
| `level` | Minimum trust required to see and run |
| `tier` | `1` for everyone, otherwise class or hero gated |
| `log` | `LOG_NORMAL` (0), `LOG_ALWAYS` (1), `LOG_NEVER` (2) |
| `show` | Include in `commands` and `wizhelp` listings |

## 4. Matching algorithm

The scan is linear and first match wins:

```c
for (cmd = 0; cmd_table[cmd].name[0] != '\0'; cmd++)
{
    if (command[0] == cmd_table[cmd].name[0]
    &&  !str_prefix(command, cmd_table[cmd].name)
    &&  cmd_table[cmd].level <= trust)
    {
        if (cmd_table[cmd].tier == 1)        { found = TRUE; break; }
        else if (ch->class >= MAX_CLASS / 2) { found = TRUE; break; }
        else if (ch->level >= LEVEL_HERO)    { found = TRUE; break; }
    }
}
```

Consequences:

- The first character must match exactly. `str_prefix` is a case-insensitive
  prefix test: the input must be a prefix of the table name.
- A short input resolves to the first table entry that starts with it. Because
  `kill` appears before `kick`, `k` is `kill`; `kic` is not a prefix of `kill`,
  so the scan continues and matches `kick`.
- Level gating is part of matching. A high-level command that matches the
  prefix but is above the player's trust is skipped, and the scan continues. A
  lower-level command later in the table can therefore win.
- Tier gating is applied after the level check. A `tier != 1` command requires
  either `class >= MAX_CLASS / 2` (7) or `level >= LEVEL_HERO` (101).
- Never sort the table alphabetically. Sorting changes abbreviations.

`trust` comes from `get_trust`:

- An impersonating immortal is evaluated as the original character.
- If `trust` is nonzero and `COMM_TRUE_TRUST` is set, `trust` is used.
- A non-player character (NPC) at or above `LEVEL_HERO` is capped at
  `LEVEL_HERO - 1`.
- Otherwise the character level is used.

Constants: `MAX_CLASS` 14, `LEVEL_HERO` 101, `LEVEL_IMMORTAL` 102,
`MAX_LEVEL` 110.

## 5. Position gating

After a command is found, `ch->position < cmd->position` blocks it and produces
a state-specific message:

| Position | Value | Message |
| --- | --- | --- |
| `POS_DEAD` | 0 | `Lie still; you are DEAD.` |
| `POS_MORTAL` | 1 | `You are hurt far too bad for that.` |
| `POS_INCAP` | 2 | `You are hurt far too bad for that.` |
| `POS_STUNNED` | 3 | `You are too stunned to do that.` |
| `POS_SLEEPING` | 4 | `In your dreams, or what?` |
| `POS_RESTING` | 5 | `Nah... You feel too relaxed...` |
| `POS_SITTING` | 6 | `Better stand up first.` |
| `POS_FIGHTING` | 7 | `No way!  You are still fighting!` |
| `POS_STANDING` | 8 | (allowed) |

Note the two different uses of "stunned": `POS_STUNNED` means negative hit
points, while `Character.Stun > 0` is the round counter described in
[engine mechanics](../systems/engine-mechanics.md).

## 6. Social fallback

If no command matches, `check_social` scans the social table with the same
first-character plus prefix rule. A social with no target uses the room, and a
social with a target resolves it with keyword matching. If neither table
matches, the player sees `Huh?`.

The table comes from `#SOCIALS`, which only `social.are` supplies: 244 records,
loaded in file order so `smile` resolves before any later entry that shares the
prefix. `SocialCheck` reproduces the C guards in order: `COMM_NOEMOTE` answers
`You are anti-social!`, then the position ladder refuses with `Lie still; you
are DEAD.`, `You are hurt far too bad for that.`, `You are too stunned to do
that.`, or `In your dreams, or what?` (only `snore` is allowed while asleep).

With no argument the room hears `others_no_arg` and the actor sees
`char_no_arg`. With a target the room hears `others_found`, the actor sees
`char_found`, and the target sees `vict_found`. Targeting yourself uses the
`*_auto` pair, and a keyword that matches nobody answers `They aren't here.`

A mobile in the room answers a social on a sixteen part roll: nine times it
mirrors the action, four times it slaps the speaker, and three times it ignores
them. A charmed or sleeping mobile never answers. `char_not_found` is parsed but
unused, because ROT's `check_social` answers `They aren't here.` instead.

## 7. Logging and snooping

- `LOG_NEVER` clears the log line before logging.
- A line is logged when the player has `PLR_LOG`, when `fLogAll` is set, or when
  the entry is `LOG_ALWAYS` and the player is not `MAX_LEVEL`.
- Logging goes to wiznet (`WIZ_SECURE`) and the server log.
- Snoop copies the log line to the snooping descriptor, prefixed with `%` and a space.

Logging and snooping are live. `ICommandSink` copies the line to any snooper
and to the server log, and a line that misses the command table is logged as
`LOG_NORMAL`, because that is the policy ROT's scan ends on.

## 8. Ordering examples from the shipped table

`CommandTable` carries all 306 active rows of `cmd_table` in source order. The
first six are the movement verbs, so one-letter direction words work before
anything else:

| Index | Name | Position | Level | Tier | Log | Show |
| --- | --- | --- | --- | --- | --- | --- |
| 0 | `north` | standing | 0 | 1 | never | no |
| 1 | `east` | standing | 0 | 1 | never | no |
| 2 | `south` | standing | 0 | 1 | never | no |
| 3 | `west` | standing | 0 | 1 | never | no |
| 4 | `up` | standing | 0 | 1 | never | no |
| 5 | `down` | standing | 0 | 1 | never | no |
| 6 | `at` | dead | 104 | 1 | normal | yes |
| 7 | `cast` | fighting | 0 | 1 | normal | yes |

Order decides several abbreviations that are easy to get wrong:

| Typed | Resolves to | Why |
| --- | --- | --- |
| `k` | `kill` | `kill` precedes `kick` |
| `kic` | `kick` | `kill` does not start with `kic` |
| `a` | `at` | `at` is the first `a` row in the table |
| `af` | `affects` | `affects` precedes `afk` |
| `go` | `goto` | `goto` precedes the `go` row, which is therefore unreachable |
| `no` | `north` | `north` starts with `no` and sits at index 0 |
| `pa` | `password` | `password` precedes `pack` |
| `po` | `pose` | `pose` precedes `pour` |
| `q` | `qgossip` | `qgossip` precedes `quote` |
| `qui` | `quiet` | `quiet` precedes the `qui` row, which is unreachable |
| `rec` | `recite` | `recite` precedes `recall` |
| `rep` | `report` | `report` precedes `reply` |
| `soc` | `sockets` | `sockets` precedes `socials` |
| `v` | `value` | `value` precedes `visible` |

The `?`, `.`, `=`, `-`, `,`, `;`, `/`, `:`, and `'` rows are one-character
commands in their own right, so a punctuation word resolves to that row, not to
the verb it points at.

## 9. Implementation shape

- `CommandTable.TryResolve` runs the same three gates as `interpret`: level
  against `get_trust`, case-insensitive prefix, then the tier gate. It scans a
  precomputed first-character bucket index instead of all rows; a test asserts
  the index returns the same row as a full linear scan for every prefix of every
  command name.
- `TrustResolver` is the `get_trust` port: `COMM_TRUE_TRUST` with a non-zero
  `trust` wins, mobiles clamp at `LEVEL_HERO - 1`, otherwise the level is used.
- `Interpreter` owns tilde smashing, the leading-whitespace trim, `AFF_HIDE`
  clearing, the frozen check, word extraction, dispatch, the position refusal
  table, and the argument hand-off. It allocates only when the line contains a
  tilde.
- `ICommandSink` is the `send_to_char` seam. `SendToCharacter` is the single
  funnel verbs use; the server implementation reaches `PromptWriter`, which
  still resolves `PLR_COLOUR`, `ch->color`, and the brace tokens per recipient.
- `KeywordResolver.IsName` implements `is_name` including the whole-input
  shortcut. `ArgumentReader` implements `one_argument` and `number_argument`
  over spans.
- `Visibility` holds `can_see`, `can_see_room`, `room_is_dark`, and
  `room_is_private`, which `look` and movement both need.
- The `diku`, `merc`, `rom`, and `rot` help entries are licence material rather
  than game content: see `THIRD-PARTY-NOTICES.md`, and keep them readable by every
  player. `credits` is defined as `help diku`, so the licence text is reachable
  from the command word a player is most likely to try.
- `Act.Write` is the `act()` engine ported from `act_new` (`comm.c:3108`): it
  expands `$n`, `$N`, `$e`, `$E`, `$m`, `$M`, `$s`, `$S`, `$p`, `$P`, `$G`,
  `$t`, `$T`, `$d`, and `$$` once per recipient into a stack buffer, terminates
  each message itself, and honours the `POS_RESTING` floor that the `act`
  wrapper passes as `min_pos`. The four targets are `ActTarget.ToChar`,
  `ToRoom`, `ToVictim`, and `ToNotVictim`. An unknown token emits `" <@@@> "`,
  exactly as the C scan does. `Directions.Name` supplies the `dir_name` table
  that movement and `look <direction>` share.

Handlers themselves are documented verb by verb in
[command implementations](command-implementations.md), grouped by what a player is
doing rather than by table position.

### Deliberate deviations

- A known row whose handler is not ported yet answers
  `That command is not available yet.` The C engine has no such case, because
  every row carries a function pointer. Tests rely on the distinction.
- `act()` covers the name, pronoun, object, and text tokens: `$n` and `$N`, the
  pronouns, `$p` and `$P` named through `can_see_obj`, the aligned deity token `$G`,
  and `$t`, `$T`, and `$d`, which all read the same sentence slot because that is
  what the C scan does with them. The commands that use `$d` pass the door's
  keywords in that slot.
- A recipient who cannot see the actor is skipped rather than shown as
  `someone`, and a character below `POS_RESTING` sees no room message, matching
  the C `min_pos` filter.

## 10. Arguments

- The argument span starts after the command token and its following spaces.
- Handlers receive the remainder of the line, not tokenized input. Each handler
  calls `one_argument` as needed.
- `one_argument` skips leading spaces, copies until the next space, and advances
  past trailing spaces.
- Keyword lookup (`is_name`) tests whether each input word is a prefix of a
  keyword in the space-delimited name list, case-insensitively. Every input
  word must match some keyword. `is_name("gua", "city guard")` matches because
  `gua` is a prefix of `guard`. `is_name("city gua", "city guard")` also
  matches. `is_name("guard city", "city guard")` matches order-independently.
  `is_name("guardian", "city guard")` does not match, because the input is
  longer than the keyword.

Correct `is_name` implementation: for each input word, test whether some
keyword in the list starts with that word. Do not test the reverse.

## 11. Adding a command

1. Add the entry to the table at the correct collision position. Check every
   shorter prefix that could now resolve differently.
2. Set `position`, `level`, `tier`, `log`, and `show` explicitly.
3. Implement the handler with `ReadOnlySpan<char>` argument parsing.
4. Add interpreter tests for the full name, the shortest prefix, a conflicting
   prefix, and a blocked position.
5. Add a table-order test that fails if the new entry changes an existing
   abbreviation.

## Related

- [ANSI and prompt](ansi-and-prompt.md)
- [Engine mechanics](../systems/engine-mechanics.md)
- [The game help manual](../game/README.md): the text behind the `help` and `?`
  rows, reproduced by keyword.
