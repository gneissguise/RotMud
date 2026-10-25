# ANSI and Prompt Reference

**Status:** reference manual for `src/RotMud.IO/Ansi/AnsiParser.cs` (milestone
4.3) and `src/RotMud.Server/Net/PromptWriter.cs` (milestone 3.3). Behavior is
taken from `send_to_char` and `colour` in `ROT1_4Src/src/comm.c` and the `C_*`
constants in `ROT1_4Src/src/merc.h`.

## 1. When the transform runs

Every outbound string passes through one transform:

1. If the recipient is a non-player character (NPC), output is not transformed
   at all (`colour` returns an empty string for NPCs).
2. If the recipient does not have `PLR_COLOUR`, the string is sent with braces
   intact.
3. Otherwise each `{` introduces a token, the token is replaced by an SGR
   sequence, and the rest of the text is copied unchanged.

The port must perform this in one pass, writing UTF-8 directly to the outbound
buffer. No intermediate `string` allocation.

## 2. Token table

### Base colors

| Token | Alias | Color | SGR |
| --- | --- | --- | --- |
| `{r` | `{1` | red | `ESC[0;31m` |
| `{g` | `{2` | green | `ESC[0;32m` |
| `{y` | `{3` | yellow | `ESC[0;33m` |
| `{b` | `{4` | blue | `ESC[0;34m` |
| `{m` | `{5` | magenta | `ESC[0;35m` |
| `{c` | `{6` | cyan | `ESC[0;36m` |
| `{w` | `{7` | white | `ESC[0;37m` |

### Bright colors

| Token | Alias | Color | SGR |
| --- | --- | --- | --- |
| `{R` | `{!` | bright red | `ESC[1;31m` |
| `{G` | `{@` | bright green | `ESC[1;32m` |
| `{Y` | `{#` | bright yellow | `ESC[1;33m` |
| `{B` | `{$` | bright blue | `ESC[1;34m` |
| `{M` | `{%` | bright magenta | `ESC[1;35m` |
| `{C` | `{^` | bright cyan | `ESC[1;36m` |
| `{W` | `{&` | bright white | `ESC[1;37m` |
| `{D` | `{8`, `{*` | dark grey | `ESC[1;30m` |

### Control tokens

| Token | Effect | SGR |
| --- | --- | --- |
| `{x` | reset | `ESC[0m` |
| `{0` | reset | `ESC[0m` |
| `{z` | blink | `ESC[5m` |
| `{{` | literal `{` | `{` |

Any other token falls through to `colour_clear`, which resets and then applies
the player's configured default foreground. `ch->color` values 1 to 16 map to
the reset-prefixed forms (`ESC[0m` followed by the color), 0 or unset maps to
`ESC[0m`.

## 3. Channel tokens

These tokens are user-overridable per channel. An override is an integer 1 to
16; 0 means use the default shown here.

| Token | Channel | Default SGR |
| --- | --- | --- |
| `{A` | auction | `ESC[1;32m` |
| `{E` | clan gossip | `ESC[1;31m` |
| `{F` | clan talk | `ESC[1;35m` |
| `{H` | gossip | `ESC[1;34m` |
| `{J` | grats | `ESC[0;33m` |
| `{K` | group tell | `ESC[0;36m` |
| `{L` | immortal talk | `ESC[1;37m` |
| `{N` | music | `ESC[1;36m` |
| `{P` | question and answer | `ESC[1;33m` |
| `{Q` | quote | `ESC[0;32m` |
| `{S` | say | `ESC[0;35m` |
| `{T` | shout and yell | `ESC[0;31m` |
| `{U` | tell and reply | `ESC[0;36m` |
| `{V` | wiznet | `ESC[0;37m` |
| `{a` | mobile talk | `ESC[0;35m` |
| `{e` | room title | `ESC[1;34m` |
| `{f` | opponent condition | `ESC[1;31m` |
| `{h` | fight actions | `ESC[1;34m` |
| `{i` | opponent fight actions | `ESC[0;36m` |
| `{j` | disarm | `ESC[1;33m` |
| `{k` | witness | default reset color |
| `{l` | quest gossip | `ESC[1;36m` |

Override mapping in `colour_channel`: 1 red, 2 green, 3 yellow, 4 blue,
5 magenta, 6 cyan, 7 white, 8 dark grey, 9 bright red, 10 bright green,
11 bright yellow, 12 bright blue, 13 bright magenta, 14 bright cyan,
15 bright white, 16 black. Channel overrides use the non-reset `C_*` forms; the
default foreground only applies when there is no override.

## 4. Prompt tokens

The prompt is a player string configured by `prompt`. Tokens are replaced in
this order: `%e`, `%c`, then the numeric and single-character tokens.

| Token | Meaning |
| --- | --- |
| `%h` | current hit points |
| `%H` | maximum hit points |
| `%m` | current mana |
| `%M` | maximum mana |
| `%v` | current movement |
| `%V` | maximum movement |
| `%x` | experience |
| `%X` | experience to next level (PC), `none` for NPC |
| `%p` | platinum |
| `%g` | gold |
| `%s` | silver |
| `%a` | alignment number above level 9, otherwise `good`, `evil`, or `neutral` |
| `%e` | available exits as `N E S W U D`, or `none` |
| `%c` | newline, emitted as `\n\r` |
| `%r` | room name, or `darkness` when the room is dark and the player lacks light |
| `%o` | room vnum, immortal only |
| `%O` | OLC editor name, immortal only |
| `%R` | OLC editor vnum, immortal only |
| `%z` | area name, immortal only |

Source note: `.github/copilot-instructions.md` groups `%o` and `%R` as room
vnum. `bust_a_prompt` in `comm.c` uses `%o` for the room vnum and `%R` for the
OLC editor vnum. The source wins.

## 5. Default prompt and gating

If the player's prompt string is empty, the default is:

```
<%dhp %dm %dmv> %s
```

which renders hit points, mana, movement, and silver. The string has no
trailing `\r\n`.

Gating, in order:

1. If the player is AFK (`COMM_AFK`), send `<AFK> ` and skip the rest.
2. If the player is fighting and can see the opponent, send the battle block:
   the opponent's ten-character health meter, a `is stunned.` line when the
   opponent's stun counter is nonzero, and the player's own health meter.
3. If `COMM_COMPACT` is not set, emit a newline before the prompt.
4. If `COMM_PROMPT` is set, emit the expanded prompt.
5. Append `ch->prefix` verbatim after the prompt.
6. Flush immediately. The prompt must not end with a newline.

`COMM_TELNET_GA` appends a Telnet go-ahead in the C server. The WebSocket port
does not replace it with a Telnet sequence; the browser client needs no
equivalent.

## 6. Line endings

ROT stores and emits `\n\r` (newline then carriage return). The transform does
not reorder them. The WebSocket writer should normalize outbound line endings
to `\r\n` for the browser, while leaving prompt text untouched. See
[the WebSocket protocol](../protocol/websocket.md).

## 7. Zero-allocation requirements

- Resolve the player's color state once per message: `PLR_COLOUR`, `ch->color`,
  and the 22 channel overrides.
- Precompute each SGR sequence as a static UTF-8 byte array. Append bytes, do
  not format strings.
- Iterate the source span once. On `{`, inspect the next character only.
- On `{{`, append a single `{` and advance two characters.
- On an unknown token, append the reset sequence and advance two characters.
- When color is disabled or the recipient is an NPC, copy the span unchanged.

Do not use `Regex`, `StringBuilder`, or `string.Replace` on this path.

## 8. Tests

- Byte-exact output for every token in the three tables.
- `{{` produces one literal brace.
- An unknown token produces the default reset behavior and consumes both
  characters.
- `PLR_COLOUR` off leaves braces intact.
- NPC recipients receive no SGR bytes.
- Each channel override 1 to 16 produces the expected `C_*` sequence.
- Prompt expansion covers every token, including `%c`, `%e`, and the immortal
  tokens.
- The prompt contains no trailing `\r\n`.

## Related

- [Command dispatch](commands.md)
- [WebSocket protocol](../protocol/websocket.md)
