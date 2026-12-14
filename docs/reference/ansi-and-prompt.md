# ANSI and Prompt Reference

**Status:** Reference. `src/RotMud.IO/Ansi/AnsiParser.cs` and
`src/RotMud.Server/Net/PromptWriter.cs` implement it. Behaviour is taken from
`send_to_char`, `colour`, `write_to_buffer`, and `bust_a_prompt` in
`rot14-src/src/comm.c` and the `C_*` constants in `rot14-src/src/merc.h`.
Checked against the port on 2026-11-04.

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
| `%X` | `(level + 1) * exp_per_level - exp` for a player, `none` for a mobile |
| `%p` | platinum |
| `%g` | gold |
| `%s` | silver |
| `%a` | alignment number above level 9, otherwise `good`, `evil`, or `neutral` |
| `%e` | available exits as `N E S W U D`, or `none` |
| `%c` | newline, emitted as `\n\r` |
| `%r` | room name, `darkness` when the room is dark or the character is blind, a space outside a room |
| `%o` | room vnum, immortal only, a space otherwise |
| `%O` | OLC editor name, immortal only, a space for a mortal |
| `%R` | OLC editor vnum, immortal only, a space for a mortal |
| `%z` | area name, immortal only, a space otherwise |

Source note: `.github/copilot-instructions.md` grouped `%o` and `%R` as the room
vnum. `bust_a_prompt` in `comm.c` uses `%o` for the room vnum, `%O` for the OLC
editor name, `%R` for the OLC editor vnum, and `%z` for the area name. The source
wins, and the instruction file was corrected with this port.

Source notes on the three tokens that are less obvious than they look:

- `%X` reserves `none` for a mobile. A player at or above their next level
  threshold reads a negative number, which is what the arithmetic produces.
- `%e` differs from `do_exits` in one clause. `bust_a_prompt` also accepts a
  destination `can_see_room` refuses when the viewer is far-sighted and not
  blind; `do_exits` does not. Everything else is the same six-slot walk, so both
  callers share `ExitScan`.
- `%r`, `%o`, `%O`, `%R`, and `%z` all read one `buf` that the C reuses between
  substitutions, and the guards fail open. A mortal therefore gets the space
  `%o` last wrote for `%O` and `%R`, while an immortal outside an editor gets the
  empty string `olc_ed_name` and `olc_ed_vnum` return.

Port note: `%O` and `%R` read the open editor state, so they report the editor
name and the record's vnum for a builder inside `aedit`, `redit`, `oedit`,
`medit`, or `mpedit`. Outside an editor both print the empty string, which is
exactly what the source returns.

## 5. Default prompt and gating

`load_char_obj` initializes a player's prompt to the coloured template
`<{R%hhp {M%mm {G%vmv{x>`, which is `Character.DefaultPrompt`. New characters
start with it, and a stored document without a prompt receives it on login. Its
`{R`, `{M`, and `{G` tokens colour the hit, mana, and move fields when
`PLR_COLOUR` is set, and are stripped when colour is off. It has no trailing
space, and there is no trailing `\r\n`.

If the prompt string is still empty, `bust_a_prompt` falls back to
`sprintf(buf, "<%dhp %dm %dmv> %s", hit, mana, move, prefix)`:

```text
<%dhp %dm %dmv> %s
```

That is a C format string, so its `%d` conversions are plain integers and its
`%s` is `ch->prefix`, not the silver token. The rendered text is
`<100hp 100m 100mv>`, a space, then the prefix. In prompt-template syntax this
fallback is `<%hhp %mm %vmv>` plus a space, which is what
`PromptWriter.EmptyPromptFallback` holds; the prefix is appended after expansion.
The `%s` token means silver only inside a player-configured prompt. `prompt all`
sets the plain `<%hhp %mm %vmv>` plus a space, matching `do_prompt`.

Gating, in order, following `process_output` and then `bust_a_prompt`:

1. If the player is fighting and can see the opponent, send the battle block:
   the opponent's ten-character health meter, a `is stunned.` line when the
   opponent's stun counter is nonzero, and the player's own health meter.
2. If `COMM_COMPACT` is not set, emit a newline before the prompt.
3. If `COMM_PROMPT` is not set, stop here. A player with the prompt turned off
   gets no prompt at all.
4. If the prompt string is empty, expand the default and append the prefix, then
   stop. This early return happens before the AFK check, so an AFK player with
   an empty prompt still gets the default line.
5. If `COMM_AFK` is set, emit `<AFK>` and a space, then stop, without the prefix.
6. Otherwise expand the player's prompt and append `ch->prefix` verbatim.
7. Flush immediately. The prompt must not end with a newline.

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
