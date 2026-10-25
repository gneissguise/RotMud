# Command Dispatch Reference

**Status:** reference manual for `src/RotMud.Commands/Interp/` (milestones
4.1 and 4.2). Behavior is taken from `ROT1_4Src/src/interp.c`, `handler.c`, and
`merc.h`.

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

If no command matches, `check_social` scans `social_table` with the same
first-character plus prefix rule. A social with no target uses the room, and a
social with a target resolves it with keyword matching. If neither table
matches, the player sees `Huh?`.

## 7. Logging and snooping

- `LOG_NEVER` clears the log line before logging.
- A line is logged when the player has `PLR_LOG`, when `fLogAll` is set, or when
  the entry is `LOG_ALWAYS` and the player is not `MAX_LEVEL`.
- Logging goes to wiznet (`WIZ_SECURE`) and the server log.
- Snoop copies the log line to the snooping descriptor with a `% ` prefix.

## 8. Ordering examples from the shipped table

The first entries establish movement abbreviations before anything else:

| Index | Name | Position | Level | Tier |
| --- | --- | --- | --- | --- |
| 0 | `north` | standing | 0 | 1 |
| 1 | `east` | standing | 0 | 1 |
| 2 | `south` | standing | 0 | 1 |
| 3 | `west` | standing | 0 | 1 |
| 4 | `up` | standing | 0 | 1 |
| 5 | `down` | standing | 0 | 1 |
| 6 | `at` | dead | 104 | 1 |
| 7 | `cast` | fighting | 0 | 1 |
| ... | ... | | | |
| ... | `kill` | fighting | 0 | 1 |
| ... | ... | | | |
| ... | `kick` | fighting | 0 | 1 |

`at` is deliberately early so `a` reaches it before other `a` commands. `kill`
is deliberately before `kick` so `k` means kill.

## 9. Arguments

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

## 10. Adding a command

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
