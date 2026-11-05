# Command Dispatch Reference

**Status:** Reference. All 306 active `cmd_table` rows are bound, in source
order. Behaviour is taken from `ROT1_4Src/src/interp.c`, `handler.c`, and
`merc.h`, and was checked against the port on 2026-11-04.

For what a given verb needs and what it says when it refuses, with a worked
session, see [the command catalogue](command-catalogue.md). This page is the
machinery behind it. The code lives in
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
- Snoop copies the log line to the snooping descriptor with a `% ` prefix.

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

## 8a. Implementation shape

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
- `HelpCommand` ports `do_help`: the keyword scan, trust gating, the leading
  period strip, and `No help on that word.` `CreditsCommand` is the `do_credits`
  port, which is defined as `help diku`. The `diku`, `merc`, `rom`, and `rot`
  entries are licence material rather than game content; see
  `THIRD-PARTY-NOTICES.md`, and keep them readable by every player.
- `Act.Write` is the `act()` engine ported from `act_new` (`comm.c:3108`): it
  expands `$n`, `$N`, `$e`, `$E`, `$m`, `$M`, `$s`, `$S`, `$p`, `$P`, `$G`,
  `$t`, `$T`, `$d`, and `$$` once per recipient into a stack buffer, terminates
  each message itself, and honours the `POS_RESTING` floor that the `act`
  wrapper passes as `min_pos`. The four targets are `ActTarget.ToChar`,
  `ToRoom`, `ToVictim`, and `ToNotVictim`. An unknown token emits `" <@@@> "`,
  exactly as the C scan does. `Directions.Name` supplies the `dir_name` table
  that movement and `look <direction>` share.
- `QuitCommand` is the `do_quit` port: the fight and near-death refusals, the
  three Reality lines, the room announcement, then `ICommandSink.CloseSession`,
  which commits the staged text before the transport closes.
- `AdvanceCommand` is the `do_advance` port: `Syntax: advance <char> <level>.`,
  `That player is not here.`, `Not on NPC's.`, `Level must be 1 to 110.`, and
  `Limited to your trust level.`, then either the raise banner or the demotion
  banner. A demotion resets the character to level 1 with the `new_char` vital
  defaults, keeps the saved practice total, and re-raises through `LevelUp.Apply`
  one level at a time, exactly as the source comment describes. The run ends with
  `exp = exp_per_level * UMAX(1, level)`, `trust = 0`, and a save through
  `ICommandSink.SaveCharacter`. Both directions keep the immortal roster in step
  through `MudWorld.Wizards.Update`, which is `do_advance`'s own `update_wizlist`
  call and only fires when the old or the new level is above hero.
- `StaffRecordCommands` holds the seven record verbs. `trust` parks a value in
  `Character.Trust`, which only takes effect when the target also carries
  `COMM_TRUE_TRUST`; `squire` and `knight` raise one player to 102 and 103 behind
  the `PLR_KEY` bit rather than a trust check; `dupe` lists, adds, and removes up
  to seven alternate names; `finger` prints either `$N is on right now!` or the
  stored record's last save time, which ROT writes into `llogoff` on every
  `save_char_obj`; `wizlist` prints the immortal banner and, at a raw level of
  110, maintains the roster file; and `randclan` prints its line, because all
  fifteen rows of `clan_table` have the altar as their entrance and
  `randomize_entrances` therefore has nothing to shuffle.
- `NoteCommands.Sign` is the `parse_sign` port from `sign.c`, not a board: the
  same draft machinery as `note` with the `sign` text type, and `post`, `send`, or
  `save` drops object 1118 into the room carrying the draft as an extra
  description keyed `sign`. `look <keyword>` prints that description, because the
  extra-description half of `do_look` reads the instance list before the
  prototype's and before the object's own keywords.
- `PracticeCommand` is the `do_practice` port: the three-column list with the
  learned percentage and `You have N practice sessions left.`, then the awake
  check, the `ACT_PRACTICE` trainer scan, the session check, the
  `find_spell` lookup (`SkillTable.FindSpell`), the class adept ceiling of 75, and
  the gain of `int_app[INT].learn / rating[class]`. Awake means `IS_AWAKE`, which
  is resting or better, so a sleeping character gets `In your dreams, or what?`.
  The gain is integer division with no floor, so a session can add nothing, as in
  the source. The messages `You practice $T.` and `$n practices $T.` are built
  directly rather than through `Act.Write`, because the engine has no `$T` token
  yet.
- `TrainCommand` is the `do_train` port: the `ACT_TRAIN` trainer scan, the
  session count when the argument is empty, and the menu of attributes still below
  `get_max_train`. `hp`, `mana`, and `move` each add ten to both the maximum and
  the current value; a named attribute costs one session and raises the permanent
  score, with the class prime costing nothing extra because ROT gives every class
  `skill_adept` 75 and a cost of one.
- `SkillsCommand` is the `do_skills` port: the non-spell entries the character
  knows, grouped by the level the class learns them at, with `n/a` for a skill
  learned ahead of the character's level, and `You know no skills.` when the list
  is empty. The layout is the source's: `Level %2d:` per block, two entries per
  line, one trailing break.
- `InventoryCommand` is the reading half of the `do_inventory` port: the
  `You are carrying:` header, one line per carried object, and a `(count)` suffix
  on a container. The listing marks invisible, hidden, evil, blessed, magical,
  glowing, humming, and quest items, merges identical lines for a viewer with
  `COMM_COMBINE`, and pages.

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
- `help` pages its entry, because `do_help` ends in `page_to_char`. The pager is the descriptor's,
  and a waiting page consumes the next line, so a long entry cannot be scrolled past with a
  command by accident. `scroll` sets the length and `scroll 0` turns paging off.
- `quit` does not apply `WAIT_STATE(ch, 25 * PULSE_VIOLENCE)`. The lag counter
  exists now, but nothing reads a player's lag, so setting it on the way out would
  only be decoration. It does save: `ICommandSink.SaveCharacter` snapshots the
  character on the pulse thread and the background worker writes it, so the
  farewell is never delayed by disk I/O.
- `save` is the `do_save` port. It queues the same snapshot and prints
  `Saving. Remember that ROT has automatic saving.` The C lag penalty is not
  applied, for the same reason `quit` skips it.
- `who` is the `do_who` port: the immortal and mortal sections, the level badge,
  the race and class columns with the tier colouring, the `(Wizi)`, `(Incog)`,
  `[AFK]`, and `(TWIT)` flags, the `who` filters for two level bounds, a class
  name, a race name, and the `immortals` keyword, and the footer that reports
  either the player count with the day's peak or the match count. The filters cover two
  level bounds, a class name, a race name, the `immortals` keyword, the bare word `clan` for
  clan members only, and a clan name for one clan. A player on a quest carries a `[{GQ{x] `
  marker ahead of the flag column, a player with a `who` description set shows that string in
  place of the race and class columns, and a running global quest adds its own line above the
  count. `who` runs the same noon housekeeping `count` does. The clan column sits between the
  quest marker and the flags, in the colour the clan table gives it, and the list pages.
  `MudWorld.PeakPlayers` holds that counter, and `count` and `who` are what roll it over.
- `score` is the `do_score` port: the title line, level and age, effective trust,
  race, sex, and class, the vitals, the five attributes at their current
  effective value, the three currency tiers, the experience line with the amount
  still needed, the position line, and the four armour ratings with the source's
  thresholds. The age is `PlayerClock.Age`, which is seventeen plus one year per
  twenty hours of play. It also reports practices and training sessions, the
  carried count and weight against both caps, the wimpy threshold, the drunk,
  thirsty, and hungry flags, and the immortal wizinvis block.
- `time` is the `do_time` port: the twelve-hour face with am and pm, the day name
  and its ordinal suffix, the month name, and the boot and system time lines. The
  source reads the host clock for those last two; the port takes them from
  `MudWorld.BootTime` and `MudWorld.Clock`, so a test can pin them.
- `weather` is the `do_weather` port: the sky and the wind, which is the sign of
  the last barometric change, and `You can't see the weather indoors.` under a
  roof.
- `GetCommand` is the `do_get` port: `get <obj>`, `get all`, `get all.<obj>`,
  `get <obj> <container>`, the optional `from` keyword, and `get all <container>`,
  with the take, capacity, loot-rights, and closed-lid refusals in the source's
  wording. A taken object is detached from the room or container first, so it is
  never listed twice. Coin objects are banked into the purse and destroyed, and
  `PLR_AUTOSPLIT` shares them with the group. A quest item is refused while the taker already
  carries one, which is the source's one-quest-at-a-time rule, and a donation pit refuses
  `get all` for anybody below immortal, as `act_obj.c:398` does.
- `DropCommand` is the `do_drop` port: `drop <obj>`, `drop all`, `drop all.<obj>`,
  and the coin form `drop <n> coins`, which builds a money object on the floor. The
  `ITEM_NODROP` refusal and the unequip on the way down are honoured, and `drop all`
  skips worn objects, as the source does.
- `GiveCommand` is `do_give`: `give <obj> <victim>` and `give <n> coins <victim>`,
  with the unworn, drop, carry capacity, and visibility refusals, and the fifty
  thousand coin ceiling. A mobile with a `bribe` trigger prices the gift in
  silver, a money changer answers with the refusal ROT 1.4 left in place, and a
  mortal may not hand over a quest item or a voodoo doll.
- `SplitCommand` is `do_split`: silver, gold, then platinum, divided by the group
  size with the remainder broken down into the next metal, and the splitter keeping
  the loose silver. Exposed as a body of its own so the auto-split coin pickup can
  reuse it.
- `SacrificeCommand` is `do_sacrifice`: three silver per object level, capped at the
  object's cost unless it is a corpse, with the refusal for a player corpse that
  still holds something and the joke for offering yourself.
- `WearCommand` is `do_wear` plus its `wear_obj` ladder, shared by the `wear`,
  `wield`, and `hold` rows: light, finger, neck, torso, face, head, legs, feet,
  hands, arms, shield, about, waist, wrist, wield, hold, float, with the level and
  wield-weight checks and `ITEM_NOREMOVE` honoured. `wear all` never replaces what
  is already worn. The wear itself is `Character.Wear`, the `equip_char` port, so a
  worn piece subtracts its armour contribution, applies its prototype and instance
  affects, and lights the room; `Character.Unwear` undoes each of them and re-checks
  the flag bits. A two-handed weapon and a shield refuse each other, wielding
  prints the seven-step skill line from `$p feels like a part of you!` down to
  `You don't even know which end is up on $p.`, and a clan, class, or alignment
  refusal zaps the piece off and drops it.
- `RemoveCommand` is `do_remove`, sharing the `remove_obj` helper with
  `WearCommand` because `wear` needs the same transition when it clears a slot.
- `EquipmentCommand` is `do_equipment`: the `where_name` labels walked in
  `where_order`, and `Nothing.` for an empty sheet. Each slot carries the same
  status and decoration markers an object list does, and an observer with
  `autopeek` and a successful roll sees inside.
- `look in <container>` lists the contents through the same helper `inventory`
  uses, refusing a closed lid and anything that is not a container.
- Objects are named in sentences through `Act`'s `$p` and `$P` tokens, which read
  the short description and fall back to `something` when the recipient cannot see
  the object.
- `KillCommand` is the `do_kill` port: `Kill whom?`, `They aren't here.`, the
  self-hit joke, every `is_safe` refusal (safe room, trainer and healer roles,
  pets, charmed monsters, the clan and tier rules), `You must MURDER a player.`,
  `Kill stealing is not permitted.`, and the lag of one combat round. It also sets
  `attacker`, which the flee penalty reads.
- `MurderCommand` is `do_murder`, and `do_murde` answers
  `If you want to MURDER, spell it out.` so the short form cannot reach the long
  one. The victim yells `Help!  I am being attacked by <name>!` to the room and
  its neighbours.
- `FleeCommand` is `do_flee`, with the escape itself in `Fight.Flee` because a
  wimpy threshold trips the same code. Six door attempts, a daze failure chance,
  `You lost 10 exp.`, the thief's `You snuck away safely.`, and the wrath of Thoth
  for a player fight the fleer started.
- `WimpyCommand` is `do_wimpy`: a fifth of the maximum with no argument, then
  `Your courage exceeds your wisdom.` below zero and `Such cowardice ill becomes
  you.` above half.
- `ConsiderCommand` is `do_consider`: the difference of hit points, armour, hit
  and damage rolls, and strength, banded into the source's seven sentences.
- `CastCommand` is `do_cast`: the two word syntax, `Cast which what where?`,
  `You're still a little woozy.`, `You don't know any spells of that name.`,
  `You can't concentrate enough.`, the mana formula with its fifty point first
  level, six of the eight target kinds, `Not on that target.`, `You don't have
  enough mana.`, `You lost your concentration.` with its half mana loss, and the
  retaliation when an offensive spell lands. `SaySpell` announces the incantation
  to the room, in the real spelling to a classmate and in syllables to everyone
  else. Ported spells: `armor`, `shield`, `bless`, `sanctuary`, `cure light`,
  `cure serious`, `cure critical`, `heal`, `magic missile`, `shocking grasp`,
  `chill touch`, `burning hands`, and `fireball`, plus `curse`, `fireproof`, and
  `remove curse`, the three remaining cures, the five detection spells, `detect poison`,
  `infravision`, `fly`, `giant strength`, `haste`, `refresh`, `invis`, `mass invis`,
  `protection evil`, `protection good`, `blindness`, `poison`, and `plague`, the two
  enchantments, `enchant armor` and `enchant weapon`, and the offensive tail in
  `Spells.Offensive.cs`: `acid blast`, `lightning bolt`, `colour spray`, `flamestrike`,
  `cause light`, `cause serious`, `cause critical`, `harm`, `dispel evil`, `dispel good`,
  `earthquake`, `chain lightning`, `dispel magic`, and `cancellation`, and the affect tail:
  `calm`, `sleep`, `slow`, `weaken`, `stone skin`, `charm person`, `faerie fire`, `frenzy`,
  `change sex`, and `heat metal`, the three elemental shields `ice shield`, `fire shield`, and
  `shock shield`, the travel spells `pass door`, `word of recall`, `teleport`, `summon`,
  `portal`, `nexus`, and `locate object`, and the clerical tail: `continual light`,
  `control weather`, `create food`, `create rose`, `create spring`, `create water`,
  `know alignment`, `mass healing`, `restore mana`, `ventriloquate`, `quest pill`, `farsight`,
  `protection voodoo`, `voodoo`, `ray of truth`, `holy word`, `demonfire`, `energy drain`,
  `recharge`, and `identify`, which is `TAR_OBJ_INV` and lists everything it can read off
  the object in hand. `summon`, `portal`, `nexus`, `locate object`, `continual light`, `control
  weather`, and `ventriloquate` read the words the player typed after the spell, which is why
  their target kind ignores a resolved victim. The object
  branches of `bless`, `curse`, `invis`, `poison`, and `detect poison` are in
  `Spells.Objects.cs` and `Spells.Status.cs`, where an affect is stored on the object
  rather than applied to a character, or a food or weapon flag is read or written.
  Anything else answers `That spell is not available yet.` A cast that lands, and a cast that
  slips away, both train the spell through `SkillImprove`, as `do_cast` does at its
  concentration roll. `cast 'transport' <object> <person>` hands a carried object to another
  player anywhere in the world, which is the one branch ROT implements in the casting verb
  rather than in the spell. The same-socket refusal is skipped when no connection directory is
  available.
  Two of the ported spells resolve their own targets and can therefore be cast with no name
  after them: `earthquake` is `TAR_IGNORE` and reaches every occupant the caster may legally
  hit, and `cancellation` is `TAR_CHAR_DEFENSIVE` so it lands on the caster unless another
  character is named. `calm` is `TAR_IGNORE` too, because it works on the room rather than on a
  target, and `stone skin` is `TAR_CHAR_SELF`. Every other spell of the offensive tail is
  `TAR_CHAR_OFFENSIVE` and falls
  back to the current opponent. The eligibility question is `Fight.IsSafeSpell`, the silent
  `is_safe_spell` port: the caster is always spared by an area spell, as is any charmed monster
  or pet, anybody in a safe room, a shopkeeper or a service mobile, and a player the clan and
  player-killing rules protect.
- `ItemCastCommands` is `recite`, `brandish`, and `zap`, and `ObjCast` is the `obj_cast_spell`
  they share. A scroll fires up to four spells at its own level and is destroyed whatever the
  concentration roll does; a staff reaches every occupant the spell's target kind allows and
  blazes away on its last charge; a wand fires once at the named target, or at the wielder's
  opponent when nothing is named, and explodes on its last charge. Each verb takes the source's
  two rounds of lag, refuses a stunned wielder, and rolls `20 + skill * 4 / 5` against its own
  item skill, spending the charge even when the roll fails. `ObjCast` resolves the target from
  the spell's kind rather than from the typing: an offensive spell falls back to the current
  opponent, a defensive one to the wielder, and an object spell to the object the player named,
  with the safe-room refusal applied exactly as `cast` applies it.
- `EnterCommand` is `do_enter`: stepping through a portal. A portal carries its contract in its
  four values, so `enter` reads the charge count, the door bits, the gate flags, and the
  destination vnum from the object itself. It refuses a closed gate to anybody below knight
  trust, a curse or a no-recall room to anybody below that trust, and a destination that is
  private or that the traveller cannot see, then moves the traveller, brings charmed followers
  through after them, spends a charge, and lets a spent gate fade.
  `enter` takes an `ITEM_PORTAL`; the moveable exits `randomize_entrances` builds are
  `ITEM_EXIT` objects, and those are walked through by naming their direction, which is
  `EnterExitCommand`. It reads the destination out of `value[0]`, refuses a gate that leads
  nowhere, into itself, into a room the walker cannot see, or into a private room below
  implementor trust, and charges the same sector cost as a walk plus one round of lag. Its
  departure line names the gate: `You leave north.` to the room, never `north` as a direction.
- `PositionCommands` is the five position verbs: `stand`, `rest`, `sit`, `sleep`, and `wake`.
  Each takes an optional furniture argument, which must be an `ITEM_FURNITURE` carrying the bit
  for that verb and preposition (`STAND_AT`, `REST_ON`, `SIT_IN`, `SLEEP_AT`), and remembers the
  piece in `Character.On`, the field `hit_gain` and `mana_gain` read for their rate. A piece
  already occupied to its `value[0]` capacity refuses another body unless that body is already
  on it. `stand` looks around after waking, and `wake` with no argument is `stand`, which is how
  a sleeper reaches the shorter verb.
- `DoorCommands` is `open`, `close`, `lock`, `unlock`, and `pick`, with their `find_door` and
  `has_key` helpers. Each of the first four tries an object first and a room exit second: a portal
  keeps its `EX_*` bits in `value[1]` and its key in `value[4]`, a container or pit keeps
  `CONT_*` in `value[1]` and its key in `value[2]`, and an exit keeps both in `Exit.Flags` and
  `Exit.Key`, where a negative key is ROT's "no lock at all". Opening and closing report on the
  far side of a door; locking and unlocking only click there, which is the source's own choice.
  `find_door` takes a direction word or a keyword, prefers the evil-aligned underground slot, and
  requires the slot to be a door, so a plain passage answers `You can't do that.` `pick` shares
  the lookup, charges the skill's beats before anything else, refuses while a mobile five levels
  above the picker stands by, rolls the learned percentage, and lets an immortal past the closed,
  no-lock, and pickproof gates.
- `InspectCommands` is `read` and `examine`. `read` calls `LookCommand` directly because the
  source's `do_read` is `do_look`. `examine` looks, then reads the coin count out of an
  `ITEM_MONEY` pile and runs a second `look in <name>` for a container, pit, or corpse.
- `RoomInfoCommands` is `exits` and `scan`. `exits` is the whole of `do_exits`: the listing, the
  `[Exits: ...]` form the `look` flag uses, the immortal room numbers, the dark-destination line,
  and the portal object that stands in for a missing exit. `LookCommand` calls it for the flag
  rather than keeping its own copy. `scan` walks three rooms down one direction and names each
  occupant by depth, using `Pers` instead of `Something is moving` under farsight.
- `CharacterInfoCommands` is `where`, `worth`, `spells`, and `socials`. `where` reads
  `MudWorld.Characters` the way the source reads `descriptor_list` and `char_list`; `worth` uses
  the purse and `Experience.NextLevelThreshold`; `spells` groups the learned spells by level at
  `UMAX(min_mana, 100 / (2 + level - lev))`; `socials` prints six names to a row.
- `StealthCommands` is `hide`, `sneak`, `visible`, and `steal`. `hide` and `sneak` each drop
  their own bit or affect first, then roll the learned percentage, so a second attempt can undo
  the first; `sneak` also runs through `AffectEngine`, which lets the tick expire it. `visible`
  clears the hide and sneak bits and lifts the invisibility shield. `steal` reads `what` and
  `whom`, refuses a missing or `self` mark, calls `Fight.IsSafe`, refuses a mark that is already
  fighting, charges the skill's beats, and then rolls with `+10` for an awake mark and `-50` for
  a sleeping one. A player in no clan fails the attempt regardless of the roll. Coins come out as
  `purse * Roll.Range(1, level) / 60`; an object must be droppable, not flagged `NODROP`, and no
  higher level than the thief.
- `PreferenceCommands` is `alias`, `unalias`, `prefix`, `title`, `description`, `nosummon`,
  `notran`, `forget`, `remember`, and the four abbreviation rows that only refuse themselves. An
  alias is stored as a name and its substitution, and the first exact match on the first word
  replaces it; `una`, `alias`, `delete`, and `prefix` are reserved so the editing commands stay
  reachable. `prefix` is prepended to every command line and appended after the prompt. `title`
  cuts at forty-five characters, appends `{x`, and lets `set_title` add the leading space unless
  the first character is `.`, `,`, `!`, or `?`. `description` replaces, appends on `+`, and drops
  the last line on `-`, storing each line with `\n\r`. `forget` and `remember` keep a list of five
  names that the channel broadcast skips.
- `OutfitCommand` is `do_outfit`: below level ten only, it fills the light, body, wield, and
  shield slots if they are empty, picks the weapon by the most-practised weapon skill, gives no
  shield behind a two-handed weapon, and zeroes the cost of everything it hands out.
- `RecordCommands` is the verbs a player runs against their own record: `delete`, `reroll`, and
  `restring`, plus `delet` and `rerol`, which exist only to demand the full spelling. `delete`
  stages `ConfirmDelete` behind three warnings; a second bare word announces
  `$N turns $Mself into line noise.` to the staff, takes an immortal off the roster, quits, and
  removes the stored row, while any argument withdraws the stage. `reroll` is the same shape with
  `ConfirmReroll`, setting `PLR_REROLL` and `Tier`; it leaves the row in place, and the next login
  throws the body away and restarts creation at the race prompt with the second half of the class
  table on offer. `restring` needs a visible mobile carrying `ACT_GAIN` and six quest points, then
  rewrites only the object's short description, appending `{x`; the keywords, the long
  description, and the extra descriptions are untouched.
- `ColourCommands` is `colour`, `color`, and `ansi`, one handler for all three. No argument
  toggles `PLR_COLOUR`; `list` prints the palette and the channel words; a number sets the default
  foreground, with 17 folded to 0; and a channel word sets one of twenty-two overrides that the
  ANSI transform reads.
- `EmoteCommands` is `pmote`, `pose`, and `smote`. `pmote` is a normal emote whose text is
  rewritten per observer, so a named observer reads `you`; `smote` is the same rewrite over a line
  the player writes in full third person, which is why it must contain the speaker's own name.
  Both skip a recipient without a descriptor, which in the port is any mobile. `pose` prints a
  random class line from `pose_table`, drawn from a band no higher than the level.
- `QuestItemCommands` is `mquest` and `mpoint`, one toggle with two bits: `ITEM_QUEST` and
  `ITEM_QUESTPOINT`, flipped on a carried object by keyword with `$p` naming it either way.
- `AwarenessCommands` is `peek` and `track`. `peek` announces itself to a victim who can see the
  peeker before it rolls, then lists the victim's visible inventory or says `You fail to see
  anything.`; `peek self` is an inventory listing. `track` refuses without the skill, asks for a
  name, refuses when the step costs more movement than the tracker has, and then searches every
  player and then the mobiles in the same area for a ring entry whose source room is the
  tracker's. A matched exit prints the direction, a matched entry with no exit prints
  `$N seems to have vanished here.`, and either way the step is charged in full; a failed roll
  charges half a step.
- `RecallCommand` is `recall` and its `/` alias. It refuses a mobile that is not a pet, announces
  the prayer to the room, then picks a clan hall that is not the altar, the evil temple for an
  evil character, or the ordinary temple. A missing destination, `ROOM_NORECALL`, or the curse
  affect at or below hero level refuses. Out of a fight it costs experience, and the aggressor in
  a player fight also loses a quarter of their hit points to the wrath of Thoth. The move costs a
  quarter of the remaining movement and records a trail with a zero destination. A pet is
  recalled by a recursive call, so it follows its master's destination rules.
- `DonationCommands` is `donate` and `cdonate`, one body with a clan pit preference. Both refuse
  with no object, refuse `all`, refuse with no pit in the room, refuse an object that is not
  carried, refuse a quest item, refuse trash, and refuse a melt-drop. The object drops into the
  pit with a glow line, and the pit is stamped with a decay timer.
- `OffhandCommands` is `second` and `envenom`. `second` wields a second weapon and walks the
  source's refusal ladder in order: not carried, not a wieldable weapon, a shield worn, an item
  held, past the class level ceiling, no primary weapon, either weapon two-handed, heavier than
  the primary, over the carry limit. The confidence line is the product of the weapon skill and
  dual wield, halved. `envenom` refuses without the skill, covers food and drink with a poison
  marker unless blessed or fireproof, and coats an edged weapon with a `TO_WEAPON` poison affect
  unless it is blunt or already special.
- `UtilityCommands` is `rent`, `qui`, `surrender`, and `quest`. `rent` refuses because this
  engine saves and quits; `qui` refuses a half-typed quit and is shadowed by `quiet` in the table
  order, as it is in the source. `surrender` requires a fight, ends it, and then gives a mobile
  opponent one free swing that re-engages the fight. `quest` joins a running global quest, or
  lets an immortal turn the flag on and off, clearing every participant's flag on the way off.
- `junk` and `tap` carry `do_sacrifice`, and `go` carries `do_enter`, so all three are wired to
  the existing handlers rather than given bodies of their own. `junk` reads the room's contents,
  not the inventory, which is what the source's `do_sacrifice` does.
- `InformationCommands` holds the listings. `motd`, `imotd`, `rules`, and `story` are the
  source's help aliases: each is `do_help` on its own topic, so the text lives in the area files,
  and `imotd` prints without the keyword header. `areas` refuses an argument, halves the loaded
  area list, prints one credit column beside the other, and rewrites every brace in the row to a
  bracket; an odd count drops the last area, which is the source's arithmetic. `commands` lists
  the rows a character may use and `wizhelp` the immortal and second-tier rows, both reading the
  `show` column and wrapping at six names a row. `whois` matches a name prefix and prints the
  source's line, which carries a sex column inside the brackets and the clan column after the
  visibility flags. `count` reports the number of characters on and the day's peak, and it is
  also the one thing in the source that watches the host clock cross noon: that crossing clears
  the peak, expires the stale notes, and reshuffles the clan gates.
- `ImmortalTravelCommands` is `at`, `goto`, `transfer`, `teleport`, `poofin`, `poofout`, and
  `gset`. `at` runs a command from a target room and moves the character back afterwards, but
  only if the command did not remove them from the world, which is what the source's
  character-list re-walk is for. `goto` is the immortal half: the same location search (a room
  vnum, then a visible character anywhere, then a visible object), a private-room refusal that
  counts the occupants, a look on arrival, and a fall back to the room `gset` recorded when no
  argument is given. Its two echoes come from `poofout` and `poofin`, and a stored line prints
  verbatim because the source sends it through `$t`; that is why both verbs refuse a line that
  does not contain the speaker's own name. `transfer` and `teleport` are one row twice, since
  `interp.c` points both at `do_transfer`: a victim, an optional destination that defaults to
  the speaker's room, the private-room gate, and then the same ladder and the same two echoes
  `corner` uses. `all` moves every visible character and needs `CREATOR`.
- `RemortCommand` is `remort`, a port addition after `eval`: an immortal changes their own class
  in place. The new class's base and default groups are added at one percent per unknown member,
  so existing skills keep their percentages and the character holds both classes' skills, and
  the class weapon is raised to forty when it is lower. Level, experience, practices, training,
  statistics, vitals, money, alignment, and carried objects are untouched. An unknown or
  unchanged class and a fight are refused, and the change is saved at once.
- `StaffWorldCommands` is `load`, `purge`, `clone`, `restore`, `vnum`, `pack`, and `wipe`.
  `load` takes `mob`, `obj`, and, at `CREATOR` and above, `voodoo`, which names a doll after a
  player by rewriting the `%s` in the prototype's three strings. `load obj` reads a level it
  then ignores, because the port's prototypes are all new format and `create_object` honours
  the level only for the old one. `purge` has no world-wide form: a bare `purge` sweeps the
  room of mobiles and objects that do not carry `ACT_NOPURGE` or `ITEM_NOPURGE`, and a named
  target is one character, refused for a peer, for any player below `DEITY`, and for the
  speaker themselves. `clone` walks the `obj_check` rank ladder, refuses an exit object, and
  copies a container down through its contents; a mobile clone rides the save document rather
  than forty hand assignments. `restore` fills a character, a room, or, at `SUPREME`, every
  player, strips plague, poison, blindness, sleep, and curse, and leaves `PLR_NORESTORE` alone.
  `vnum` searches mobiles, objects, skills (with the slotted row), and areas. `pack` hands over
  the survival kit `NewbieEquipment` builds, refusing anybody at tenth level unless the giver
  is `DEMI`. `wipe` sets `COMM_WIPED`, saves, and drops the session.
- `ServiceCommands` is `heal`, `repent`, and `curse`. Each finds its shopkeeper by act flag
  (`ACT_IS_HEALER`, `ACT_IS_PRIEST`, `ACT_IS_SATAN`), prints a price list when asked for nothing,
  matches the first word of the argument against its own table, refuses when the purse cannot
  cover the price, charges a round of lag, and hands the spell to the shopkeeper at the
  shopkeeper's level. `heal` also restores mana for its energizer word; the `align` word of
  `repent` and `curse` moves alignment by two hundred and drags the pet along. A prayer is
  refused to the wrong alignment while the `align` word is exempt, `curse` counts gold and
  silver but not platinum, and the voodoo service always takes its cheap branch because no doll
  object type exists.
- `CompareCommand` is `compare`. Armour scores as the sum of its three value slots and a weapon
  as its damage, and the answer is one of three sentences. With one argument the comparison is
  against the first worn object of the same type that shares a wear flag other than `ITEM_TAKE`.
- `hit` carries `do_kill`, so it is wired to `KillCommand` rather than given a body of its own.
- `StaffChannelCommands` is `wiznet` and the five echoes. A bare `wiznet` toggles the `on` bit,
  `on` and `off` set it, `status` lists the bits that are set, `show` lists the options the
  reader's trust reaches, and any other word toggles that option if the trust floor in
  `wiznet_table` allows it. `gecho` reaches every player, `echo` one room, `zecho` one area, and
  each withholds the `global>`/`local>`/`zone>` bracket from readers below the speaker's level.
  `pecho` names one character and echoes to both. `wecho` frames the line, repeats it three times,
  and then restores and pacifies the world.
- `StaffControlCommands` is the five verbs that reach across sessions. `force` refuses `delete`,
  `reroll`, and `mob`, then either runs the line for one character, or for `all`, `players`, or
  `gods`, each with its own trust floor. The line runs through a fresh interpreter anchored on the
  victim, so every gate and refusal is the victim's own. `snoop` needs the target's connection,
  refuses one that outranks the reader or is snoop proof, refuses a busy or looping chain, and
  tells the other staff unless the reader is the implementor. `switch` enters a mobile, copying
  the prompt and comm word, and `return` leaves it. `log` toggles the global switch for `all` and
  `PLR_LOG` on one player.
- `StaffInspectionCommands` is `stat`, `memory`, `dump`, `mwhere`, `owhere`, and `string`. `stat`
  dispatches `room`, `obj`, `char`, and `mob`, and tries a bare word as an object, then a
  character, then a room. The three dumps print one field per line, with the flag vectors named
  through `FlagNames` and the affects listed as the source lists them. A character dump reports
  `Age`, played hours, `Last Level`, and the idle timer on one line, from the player clock, and a
  mobile reports no age at all. `memory` reports the loaded
  table counts and the managed heap; `dump` queues the same numbers to `mem.txt` through the
  report channel and says nothing, because the pulse loop may not write to the disk. `mwhere` with
  no argument lists the players on, showing a switched body as the puppeteer behind it. `string`
  rewrites `name`, `short`, `long`, `title`, `who`, and `spec` on a character and `name`, `short`,
  `long`, and `extended` on an object; `spec` binds a mobile's special procedure by name, resolved
  through `SpecFuns.TryLookup` the way `spec_lookup` resolves it, so `spec_breath_f` lands on
  `spec_breath_fire` and an unknown word answers `No such spec fun.` A character dump prints the
  live and killed counts of its prototype on one line.
- `SocketsCommand` is `sockets`, the staff listing of open sessions. It reads
  `IConnectionDirectory.Snapshot()` from the command context and prints the source's own
  `[%3d %2d] name@host` line per session, then the on count. Mobiles are skipped, as is anybody
  above the reader's level or invisible to them, and a name argument filters the list with `is_name`
  prefix semantics. A session that has not finished login is still listed, with `(none)` for its
  name. The directory itself lives in `RotMud.Commands/Interp/IConnectionDirectory.cs` as an
  interface over `SessionInfo` records, implemented in `RotMud.Server/Net/SessionDirectory.cs` over
  the transport registry, so no command file knows what a socket is.
- `NoteCommands` is the whole `note.c` family: `note`, `idea`, `penalty`, `news`, `changes`, and
  `weddings` are one routine with a different board, and `unread`, `bug`, and `typo` sit beside it.
  A bare word or `read` prints the newest unread note, `read <n>` one by number, `list` the board
  with an `N` marking what is unread, `remove` drops the reader from a note somebody else
  addressed or deletes their own, `delete` does the same above creator trust, `catchup` marks the
  board read, and `+`, `-`, `subject`, `to`, `clear`, `show`, and `post` edit a draft. Writing is
  gated: `news` needs knight trust, `changes` needs creator, `weddings` needs the `wedpost` flag
  or immortality. `bug` and `typo` append a timestamped line to a report file instead of posting.
- `TrainingCommands` is `gain`, `groups`, and `class`, plus `info`, which carries the same
  handler as `groups`. `gain` needs a mobile with `ACT_GAIN`; with no argument it asks, `list`
  prints every group and non-spell skill the class could still buy with its price, `convert`
  trades six practices for a session, `study` trades a session for six practices, and `points`
  costs two sessions for one creation point and recomputes the experience total. Anything else is
  a group name or a skill name, priced by its `rating` column: a group that is already held, one
  beyond the class, or one costing more sessions than the character has is refused in that order.
  `groups` prints the hint that points at `class`, then either what the character holds plus its
  creation points, the whole table, or one group's members. `class` prints the same three views
  with class-aware headers, and its member listing prices each entry by the level the character's
  class learns it.
- `PutCommand` is `do_put`: the `in` and `on` keyword, the four pouch rules that come before every
  other refusal, the quest flag, the weight-discount refusal, and the two fit checks against the
  container's capacity and its maximum weight. The `all` half runs the same checks per object,
  skips anything worn, and collects one line each instead of a room echo per object. A pit that
  cannot be picked up stamps its new contents with a decay timer between a hundred and two
  hundred pulses.
- `ConsumeCommands` is `eat`, `drink`, and `quaff`. `eat` moves fullness and hunger, refuses
  anything that is not food or a pill below immortal, poisons on `value[3]`, and fires the four
  spell slots of a pill; `quaff` refuses a potion above the drinker's level and fires the same
  four slots; `drink` reads the liquid table for its swallow size and its four condition weights,
  refuses while too drunk or too full, heals a vampire or lich who drinks blood, and empties a
  container while leaving a fountain full.
- `LiquidCommands` is `fill` and `pour`. `fill` tops a carried container up from the first
  fountain in the room, and takes a single swallow from a fountain of blood, destroying it;
  `pour` empties a container onto the ground, or moves as much as fits into another container,
  which may be in the hands of the character named as the target.
- `Liquids` is the `liq_table` with its name, colour, proof, fullness, thirst, hunger, and
  swallow size. `ObjectNames.Liquid` and `LiquidColour` read it rather than keeping a second copy.
- `AffectsCommand` is `do_affects`: the spell list, the indent for a spell that
  applied more than one affect, and from level twenty the location, the modifier,
  and the remaining hours.
- The combat skills live on `Fight` as `Bash`, `Dirt`, `Trip`, `Kick`,
  `Disarm`, `Backstab`, `Circle`, `Berserk`, `Gouge`, `Feed`, and `Rescue`, with
  `SkillCommands` as the thin table wrappers. Each one keeps the source's refusal
  order and its chance arithmetic: bash adds carry weight, the size difference,
  strength against the victim's dexterity, the armour class against bash, speed,
  and level, and a victim who dodges better than the roll punishes it threefold;
  dirt is decided mostly by terrain and blinds with a zero duration affect; gouge
  is the blind twin of dirt with none of the terrain, and refuses a victim who is
  already blind; trip refuses a flying victim and dazes for two rounds; kick is a
  plain level-scaled blow; disarm compares three weapon skills and lets the grip
  skill keep the weapon four times in five; backstab and circle are the opening
  and the mid-fight aimed strikes that need a wielded weapon and a target who is
  not already badly hurt; and berserk spends fifty mana and half the movement for
  hit roll, damage roll, and a worse armour class. `feed` bites for negative
  energy on a third of the skill, or on any sleeping victim once the skill is
  worth two percent, and refuses a victim under a sixth of their hit points.
  `rescue` moves a fight rather than joining it: it releases both sides of the
  victim's bout and puts the rescuer into the attacker's place, refusing a mobile
  victim, a victim who is not fighting, and a party the rescuer is not in. Each of
  them, and the attack ladder, the three defences, the weapon hit, enhanced
  damage, and a haggled price, calls `SkillImprove.Check` so a use trains the
  skill.

- `ShopCommands` is `list`, `buy`, `sell`, and `value`, with `Shop` supplying `find_keeper`,
  `get_obj_keeper`, `obj_to_keeper`, and the money move, and `ShopPricing` the `get_cost` body.
  `buy` carries the unlimited line, the stock count, the level gate, the two carry limits, and
  the haggle; `sell` the refusal for an item the shop will not take, the keeper's own purse
  limit, the resale discount for a twin, the trash and extract destruction, and the decay timer.
  Every keeper line is anchored on the keeper and sets the customer's reply address, and a
  price that was haggled trains the haggle skill. A `ROOM_PET_SHOP` room has no keeper: `list`
  and `buy` read the mobiles in the room one vnum up instead, and a sale charges
  `10 * level * level` for a charmed, channel-muted clone that follows the buyer.
- `GiveCommand` now answers a money changer: ROT 1.4 disabled the service, so the branch
  refuses and hands the coins straight back.

- `TellCommand` is `do_tell` and `do_reply`: the target anywhere in the world with a mobile
  restricted to the room, `Tell whom what?`, the quiet and corner refusals, the deaf and
  quiet recipient, the AFK hold with its buffered line and its count, and the fight hold
  behind `autostore`. A delivered tell sets the recipient's reply address and costs
  `max(2, 9 - level)` lag.
- `SpeakCommands` is `do_emote`, `do_yell`, and `do_shout`: the room, the area, and the world
  in that order, with `emote` refusing when emotions are off and `shout` both toggling what
  the listener hears and costing a combat round.
- `ChannelCommands` is the six public channels, `gossip`, `grats`, `quote`, `ask`, `answer`,
  and `music`, driven from one table because the source repeats the same body six times: the
  quiet and revocation refusals, the two-word profanity screen with its immortal exemption,
  the corner, the toggle when nothing is said, and the lag every message costs.
- `GroupTellCommand` and `ImmTalkCommand` are `gtell` and `immtalk`: a group line that
  reaches sleepers and an immortal line that costs nothing, both filtered by their listeners'
  own off bits.
- `CommSettingCommands` is `channels`, `deaf`, `quiet`, `afk`, and `replay`: the status
  listing, the two silences, the away flag with its waiting count, and the drain of held
  tells. `Act` gained `$t` and `$T` for the spoken line, which every one of these verbs
  needs. A forgotten speaker is silenced for that listener, a tell to a link-dead player is
  held for `replay`, `channels` reports the snoop-proof flag and the scroll length, and
  `qgossip` carries the quest channel. The `ooc` row is commented out of the source's table,
  so nobody can speak on it.
- `ClanCommands` is `clan`, `cgossip` and its `=` short form, `clead`, `guild`, `member`, and
  `noclan`. `clan` is the `{F` clan channel: a message reaches the members of the speaker's own
  clan, a bare `clan` toggles the channel, and `clan list` prints the roster frame. It costs no
  lag and applies no profanity screen, which is the one way it differs from every other channel.
  `cgossip` is the `{E` channel that clan members and immortals share, so a member of one clan
  gossips to every clan at once; it does screen the two words, refuses a quiet speaker, and
  costs the usual `max(2, 9 - level)` lag. `clead` makes a character their clan's leader or
  takes that away, `guild` sets a membership or clears it with `none`, `member` is both halves
  of an invitation (a leader types a name, the invited character types `accept` or `deny`) and
  the leader's way of expelling a member, and `noclan` is the immortal ban on joining pkill
  clans. The runtime roster of `clans.c` is dead weight in ROT 1.4, because nothing ever
  builds it, so it is not ported.
- `ToggleCommands` is the whole of the source's configuration block: `autolist`, the seven
  `auto` toggles (`autoassist`, `autoexit`, `autogold`, `autoloot`, `autosac`, `autosplit`,
  `autopeek`), `autostore`, the four display toggles (`brief`, `compact`, `long`, `show`),
  `combine`, `prompt`, and `noloot`. Each is one bit and two lines: the first half of a toggle
  reports the state being left and the second the state being entered. `autolist` prints the
  two column heading, every toggle padded to fifteen characters, and three closing lines for
  corpse privacy, summoning, and followers. `prompt` with no argument toggles prompts, `prompt
  all` restores `<%hhp %mm %vmv> `, and any other argument is kept as typed up to fifty
  characters with a reset and a space appended when it ends in `%c`. The seven `auto` toggles
  and `noloot` refuse a mobile, because a mobile has no configuration; the rest do not, which
  is the source's own inconsistency.
- `GroupCommands` is `follow`, `order`, `group`, `nofollow`, and `report`, over the
  `Followers` plumbing that ports `add_follower`, `stop_follower`, and `die_follower`.
  `follow` refuses a charmed character, a player carrying `PLR_NOFOLLOW`, and a player trying
  to follow another player unless both are immortal, clears the follower's own `PLR_NOFOLLOW`
  on the way in, and stops the follow when the name is the speaker's own. `order` passes the
  rest of the line to every charmed follower, or to the one named, re-running it as that
  follower so its permissions and its lag apply, then charges the giver one round of lag;
  `delete`, `mob`, and `reroll` are refused outright. `group` adds a follower who is no more
  than fourteen levels away in either direction, removes a member who is already in the
  group, and lists the party in the source's column format when no name is given. `nofollow`
  toggles `PLR_NOFOLLOW` and releases the followers it was holding. `report` says the three
  vitals and the experience to the room. A pet released by `stop_follower` decays after six
  hours, `gtell` reaches every member including sleepers, and `do_group` has no quest or
  duelling halves in ROT 1.4.

- Extra descriptions, container inspection, the `look` `chain` portal case,
  equipment lists and peek in `show_char_to_char_1`, and the status affixes in
  `show_char_to_char_0` are all implemented.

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
