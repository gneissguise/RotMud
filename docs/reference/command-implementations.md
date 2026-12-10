# Command Implementations

**Status:** Reference. Per-verb porting notes for every bound row: what the handler
does and, where it matters, the order in which it refuses. Behaviour comes from
`rot14-src/` and was checked against the port on 2026-11-04.

Three command pages, three jobs:

| Page | Answers |
| --- | --- |
| [Command catalogue](command-catalogue.md) | What does this verb need, and what does it say when it refuses? |
| [Command dispatch](commands.md) | How does the table resolve a word, and how are position, trust, and tier gated? |
| This page | What does the handler behind the word actually do? |

Read this page when you are porting a verb, chasing an odd message, or wondering
why a command behaves nothing like its help entry. Verbs are grouped by what a
player is doing, so a row can sit in one place even when the table order puts it
somewhere else.

## Sessions and records

- `QuitCommand` is the `do_quit` port: the fight and near-death refusals, the
  three Reality lines, the room announcement, then `ICommandSink.CloseSession`,
  which commits the staged text before the transport closes. It does not apply
  `WAIT_STATE(ch, 25 * PULSE_VIOLENCE)`. The lag counter exists, but nothing reads
  a player's lag, so setting it on the way out would only be decoration.
- `save` is the `do_save` port. It queues the same snapshot and prints
  `Saving. Remember that ROT has automatic saving.` The C lag penalty is not
  applied, for the same reason `quit` skips it.
- Saving is never on the pulse thread. `ICommandSink.SaveCharacter` snapshots the
  character and a background worker writes it, so a farewell is never delayed by
  disk I/O.
- `RecordCommands` is the verbs a player runs against their own record: `delete`,
  `reroll`, and `restring`, plus `delet` and `rerol`, which exist only to demand
  the full spelling. `delete` stages `ConfirmDelete` behind three warnings; a
  second bare word announces `$N turns $Mself into line noise.` to the staff, takes
  an immortal off the roster, quits, and removes the stored row, while any argument
  withdraws the stage. `reroll` is the same shape with `ConfirmReroll`, setting
  `PLR_REROLL` and `Tier`; it leaves the row in place, and the next login throws
  the body away and restarts creation at the race prompt with the second half of
  the class table on offer. `restring` needs a visible mobile carrying `ACT_GAIN`
  and six quest points, then rewrites only the object's short description,
  appending `{x`; the keywords, the long description, and the extra descriptions
  are untouched.
- `ColourCommands` is `colour`, `color`, and `ansi`, one handler for all three. No
  argument toggles `PLR_COLOUR`; `list` prints the palette and the channel words; a
  number sets the default foreground, with 17 folded to 0; and a channel word sets
  one of twenty-two overrides that the ANSI transform reads.
- `PreferenceCommands` is `alias`, `unalias`, `prefix`, `title`, `description`,
  `nosummon`, `notran`, `forget`, `remember`, and the four abbreviation rows that
  only refuse themselves. An alias is stored as a name and its substitution, and
  the first exact match on the first word replaces it; `una`, `alias`, `delete`, and
  `prefix` are reserved so the editing commands stay reachable. `prefix` is
  prepended to every command line and appended after the prompt. `title` cuts at
  forty-five characters, appends `{x`, and lets `set_title` add the leading space
  unless the first character is `.`, `,`, `!`, or `?`. `description` replaces,
  appends on `+`, and drops the last line on `-`, storing each line with `\n\r`.
  `forget` and `remember` keep a list of five names that the channel broadcast skips.
- `ToggleCommands` is the whole of the source's configuration block: `autolist`,
  the seven `auto` toggles (`autoassist`, `autoexit`, `autogold`, `autoloot`,
  `autosac`, `autosplit`, `autopeek`), `autostore`, the four display toggles
  (`brief`, `compact`, `long`, `show`), `combine`, `prompt`, and `noloot`. Each is
  one bit and two lines: the first half of a toggle reports the state being left
  and the second the state being entered. `autolist` prints the two column heading,
  every toggle padded to fifteen characters, and three closing lines for corpse
  privacy, summoning, and followers. `prompt` with no argument toggles prompts,
  `prompt all` restores `<%hhp %mm %vmv>` plus a space, and any other argument is kept as typed
  up to fifty characters with a reset and a space appended when it ends in `%c`.
  The seven `auto` toggles and `noloot` refuse a mobile, because a mobile has no
  configuration; the rest do not, which is the source's own inconsistency.

## Looking, lists, and information

- `look in <container>` lists the contents through the same helper `inventory`
  uses, refusing a closed lid and anything that is not a container. The container is
  found by counting the inventory and then the room, worn objects included, which is
  the order `look` itself counts in and two deliberate differences from the source's
  `get_obj_here`: it counts the unworn objects and the worn ones separately, and it
  scans the room before the inventory. Between them a player wearing one backpack and
  carrying a spare, or standing on one, could not look inside the second. Extra
  descriptions, the `chain` portal case, equipment lists and peek in
  `show_char_to_char_1`, and the status affixes in `show_char_to_char_0` are all
  implemented.
- Objects are named in sentences through `Act`'s `$p` and `$P` tokens, which read
  the short description and fall back to `something` when the recipient cannot see
  the object.
- `InspectCommands` is `read` and `examine`. `read` calls `LookCommand` directly
  because the source's `do_read` is `do_look`. `examine` looks, then reads the coin
  count out of an `ITEM_MONEY` pile and runs a second `look in <name>` for a
  container, pit, or corpse.
- `RoomInfoCommands` is `exits` and `scan`. `exits` is the whole of `do_exits`: the
  listing, the `[Exits: ...]` form the `look` flag uses, the immortal room numbers,
  the dark-destination line, and the portal object that stands in for a missing
  exit. `LookCommand` calls it for the flag rather than keeping its own copy. `scan`
  walks three rooms down one direction and names each occupant by depth, using
  `Pers` instead of `Something is moving` under farsight.
- `InventoryCommand` is the reading half of the `do_inventory` port: the
  `You are carrying:` header, one line per carried object, and a `(count)` suffix
  on a container. The listing marks invisible, hidden, evil, blessed, magical,
  glowing, humming, and quest items, merges identical lines for a viewer with
  `COMM_COMBINE`, and pages.
- `EquipmentCommand` is `do_equipment`: the `where_name` labels walked in
  `where_order`, and `Nothing.` for an empty sheet. Each slot carries the same
  status and decoration markers an object list does, and an observer with
  `autopeek` and a successful roll sees inside.
- `CharacterInfoCommands` is `where`, `worth`, `spells`, and `socials`. `where`
  reads `MudWorld.Characters` the way the source reads `descriptor_list` and
  `char_list`; `worth` uses the purse and `Experience.NextLevelThreshold`; `spells`
  groups the learned spells by level at `UMAX(min_mana, 100 / (2 + level - lev))`;
  `socials` prints six names to a row.
- `SkillsCommand` is the `do_skills` port: the non-spell entries the character
  knows, grouped by the level the class learns them at, with `n/a` for a skill
  learned ahead of the character's level, and `You know no skills.` when the list
  is empty. The layout is the source's: `Level %2d:` per block, two entries per
  line, one trailing break.
- `AffectsCommand` is `do_affects`: the spell list, the indent for a spell that
  applied more than one affect, and from level twenty the location, the modifier,
  and the remaining hours.
- `score` is the `do_score` port: the title line, level and age, effective trust,
  race, sex, and class, the vitals, the five attributes at their current
  effective value, the three currency tiers, the experience line with the amount
  still needed, the position line, and the four armour ratings with the source's
  thresholds. The age is `PlayerClock.Age`, which is seventeen plus one year per
  twenty hours of play. It also reports practices and training sessions, the
  carried count and weight against both caps, the wimpy threshold, the drunk,
  thirsty, and hungry flags, and the immortal wizinvis block.
- `who` is the `do_who` port: the immortal and mortal sections, the level badge,
  the race and class columns with the tier colouring, the `(Wizi)`, `(Incog)`,
  `[AFK]`, and `(TWIT)` flags, and a footer that reports either the player count
  with the day's peak or the match count. The filters cover two level bounds, a
  class name, a race name, the `immortals` keyword, the bare word `clan` for clan
  members only, and a clan name for one clan. A player on a quest carries a
  `[{GQ{x]` marker, followed by a space, ahead of the flag column, a player with a `who` description set
  shows that string in place of the race and class columns, and a running global
  quest adds its own line above the count. `who` runs the same noon housekeeping
  `count` does. The clan column sits between the quest marker and the flags, in the
  colour the clan table gives it, and the list pages. `MudWorld.PeakPlayers` holds
  that counter, and `count` and `who` are what roll it over.
- `time` is the `do_time` port: the twelve-hour face with am and pm, the day name
  and its ordinal suffix, the month name, and the boot and system time lines. The
  source reads the host clock for those last two; the port takes them from
  `MudWorld.BootTime` and `MudWorld.Clock`, so a test can pin them.
- `weather` is the `do_weather` port: the sky and the wind, which is the sign of
  the last barometric change, and `You can't see the weather indoors.` under a
  roof.
- `HelpCommand` ports `do_help`: the keyword scan, trust gating, the leading
  period strip, and `No help on that word.` It pages its entry, because `do_help`
  ends in `page_to_char`. The pager is the descriptor's, and a waiting page
  consumes the next line, so a long entry cannot be scrolled past with a command by
  accident. `scroll` sets the length and `scroll 0` turns paging off.
  `CreditsCommand` is the `do_credits` port, which is defined as `help diku`. The
  `diku`, `merc`, `rom`, and `rot` entries are licence material rather than game
  content; see `THIRD-PARTY-NOTICES.md`, and keep them readable by every player.
- `InformationCommands` holds the listings. `motd`, `imotd`, `rules`, and `story`
  are the source's help aliases: each is `do_help` on its own topic, so the text
  lives in the area files, and `imotd` prints without the keyword header. `areas`
  refuses an argument, halves the loaded area list, prints one credit column beside
  the other, and rewrites every brace in the row to a bracket; an odd count drops
  the last area, which is the source's arithmetic. `commands` lists the rows a
  character may use and `wizhelp` the immortal and second-tier rows, both reading
  the `show` column and wrapping at six names a row. `whois` matches a name prefix
  and prints the source's line, which carries a sex column inside the brackets and
  the clan column after the visibility flags. `count` reports the number of
  characters on and the day's peak, and it is also the one thing in the source that
  watches the host clock cross noon: that crossing clears the peak, expires the
  stale notes, and reshuffles the clan gates.
- `AwarenessCommands` is `peek` and `track`. `peek` announces itself to a victim
  who can see the peeker before it rolls, then lists the victim's visible inventory
  or says `You fail to see anything.`; `peek self` is an inventory listing. `track`
  refuses without the skill, asks for a name, refuses when the step costs more
  movement than the tracker has, and then searches every player and then the
  mobiles in the same area for a ring entry whose source room is the tracker's. A
  matched exit prints the direction, a matched entry with no exit prints
  `$N seems to have vanished here.`, and either way the step is charged in full; a
  failed roll charges half a step.

## Objects

- `GetCommand` is the `do_get` port: `get <obj>`, `get all`, `get all.<obj>`,
  `get <obj> <container>`, the optional `from` keyword, and `get all <container>`,
  with the take, capacity, loot-rights, and closed-lid refusals in the source's
  wording. A taken object is detached from the room or container first, so it is
  never listed twice. Coin objects are banked into the purse and destroyed, and
  `PLR_AUTOSPLIT` shares them with the group. A quest item is refused while the
  taker already carries one, which is the source's one-quest-at-a-time rule, and a
  donation pit refuses `get all` for anybody below immortal, as `act_obj.c:398`
  does.
- `DropCommand` is the `do_drop` port: `drop <obj>`, `drop all`, `drop all.<obj>`,
  and the coin form `drop <n> coins`, which builds a money object on the floor. The
  `ITEM_NODROP` refusal and the unequip on the way down are honoured, and
  `drop all` skips worn objects, as the source does.
- `PutCommand` is `do_put`: the `in` and `on` keyword, the four pouch rules that
  come before every other refusal, the quest flag, the weight-discount refusal, and
  the two fit checks against the container's capacity and its maximum weight. The
  `all` half runs the same checks per object, skips anything worn, and collects one
  line each instead of a room echo per object. A pit that cannot be picked up
  stamps its new contents with a decay timer between a hundred and two hundred
  pulses.
- `GiveCommand` is `do_give`: `give <obj> <victim>` and `give <n> coins <victim>`,
  with the unworn, drop, carry capacity, and visibility refusals, and the fifty
  thousand coin ceiling. A mobile with a `bribe` trigger prices the gift in silver,
  and a mortal may not hand over a quest item or a voodoo doll. A money changer
  refuses and hands the coins straight back, because the service is disabled in
  ROT 1.4 and the port kept the refusal.
- `SplitCommand` is `do_split`: silver, gold, then platinum, divided by the group
  size with the remainder broken down into the next metal, and the splitter keeping
  the loose silver. Exposed as a body of its own so the auto-split coin pickup can
  reuse it.
- `SacrificeCommand` is `do_sacrifice`: three silver per object level, capped at
  the object's cost unless it is a corpse, with the refusal for a player corpse
  that still holds something and the joke for offering yourself. `junk` and `tap`
  carry the same handler, so both are wired to it rather than given bodies of their
  own. `junk` reads the room's contents, not the inventory, which is what the
  source's `do_sacrifice` does.
- `WearCommand` is `do_wear` plus its `wear_obj` ladder, shared by the `wear`,
  `wield`, and `hold` rows: light, finger, neck, torso, face, head, legs, feet,
  hands, arms, shield, about, waist, wrist, wield, hold, float, with the level and
  wield-weight checks and `ITEM_NOREMOVE` honoured. `wear all` never replaces what
  is already worn. The wear itself is `Character.Wear`, the `equip_char` port, so a
  worn piece subtracts its armour contribution, applies its prototype and instance
  affects, and lights the room; `Character.Unwear` undoes each of them and
  re-checks the flag bits. A two-handed weapon and a shield refuse each other,
  wielding prints the seven-step skill line from `$p feels like a part of you!`
  down to `You don't even know which end is up on $p.`, and a clan, class, or
  alignment refusal zaps the piece off and drops it.
- `RemoveCommand` is `do_remove`, sharing the `remove_obj` helper with
  `WearCommand` because `wear` needs the same transition when it clears a slot.
- `OutfitCommand` is `do_outfit`: below level ten only, it fills the light, body,
  wield, and shield slots if they are empty, picks the weapon by the most-practised
  weapon skill, gives no shield behind a two-handed weapon, and zeroes the cost of
  everything it hands out.
- `DonationCommands` is `donate` and `cdonate`, one body with a clan pit
  preference. Both refuse with no object, refuse `all`, refuse with no pit in the
  room, refuse an object that is not carried, refuse a quest item, refuse trash,
  and refuse a melt-drop. The object drops into the pit with a glow line, and the
  pit is stamped with a decay timer.
- `CompareCommand` is `compare`. Armour scores as the sum of its three value slots
  and a weapon as its damage, and the answer is one of three sentences. With one
  argument the comparison is against the first worn object of the same type that
  shares a wear flag other than `ITEM_TAKE`.
- `LiquidCommands` is `fill` and `pour`. `fill` tops a carried container up from
  the first fountain in the room, and takes a single swallow from a fountain of
  blood, destroying it; `pour` empties a container onto the ground, or moves as
  much as fits into another container, which may be in the hands of the character
  named as the target.
- `Liquids` is the `liq_table` with its name, colour, proof, fullness, thirst,
  hunger, and swallow size. `ObjectNames.Liquid` and `LiquidColour` read it rather
  than keeping a second copy.
- `ConsumeCommands` is `eat`, `drink`, and `quaff`. `eat` moves fullness and
  hunger, refuses anything that is not food or a pill below immortal, poisons on
  `value[3]`, and fires the four spell slots of a pill; `quaff` refuses a potion
  above the drinker's level and fires the same four slots; `drink` reads the liquid
  table for its swallow size and its four condition weights, refuses while too
  drunk or too full, heals a vampire or lich who drinks blood, and empties a
  container while leaving a fountain full.

## Combat and skills

- `KillCommand` is the `do_kill` port: `Kill whom?`, `They aren't here.`, the
  self-hit joke, every `is_safe` refusal (safe room, trainer and healer roles,
  pets, charmed monsters, the clan and tier rules), `You must MURDER a player.`,
  `Kill stealing is not permitted.`, and the lag of one combat round. It also sets
  `attacker`, which the flee penalty reads. `hit` carries the same handler, so it is
  wired to this port rather than given a body of its own.
- `MurderCommand` is `do_murder`, and `do_murde` answers
  `If you want to MURDER, spell it out.` so the short form cannot reach the long
  one. The victim yells `Help!  I am being attacked by <name>!` to the room and its
  neighbours.
- `FleeCommand` is `do_flee`, with the escape itself in `Fight.Flee` because a
  wimpy threshold trips the same code. Six door attempts, a daze failure chance,
  `You lost 10 exp.`, the thief's `You snuck away safely.`, and the wrath of Thoth
  for a player fight the fleer started.
- `WimpyCommand` is `do_wimpy`: a fifth of the maximum with no argument, then
  `Your courage exceeds your wisdom.` below zero and `Such cowardice ill becomes
  you.` above half.
- `ConsiderCommand` is `do_consider`: the difference of hit points, armour, hit
  and damage rolls, and strength, banded into the source's seven sentences.
- The combat skills live on `Fight` as `Bash`, `Dirt`, `Trip`, `Kick`, `Disarm`,
  `Backstab`, `Circle`, `Berserk`, `Gouge`, `Feed`, and `Rescue`, with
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
- `StealthCommands` is `hide`, `sneak`, `visible`, and `steal`. `hide` and `sneak`
  each drop their own bit or affect first, then roll the learned percentage, so a
  second attempt can undo the first; `sneak` also runs through `AffectEngine`,
  which lets the tick expire it. `visible` clears the hide and sneak bits and lifts
  the invisibility shield. `steal` reads `what` and `whom`, refuses a missing or
  `self` mark, calls `Fight.IsSafe`, refuses a mark that is already fighting,
  charges the skill's beats, and then rolls with `+10` for an awake mark and `-50`
  for a sleeping one. A player in no clan fails the attempt regardless of the roll.
  Coins come out as `purse * Roll.Range(1, level) / 60`; an object must be
  droppable, not flagged `NODROP`, and no higher level than the thief.
- `OffhandCommands` is `second` and `envenom`. `second` wields a second weapon and
  walks the source's refusal ladder in order: not carried, not a wieldable weapon,
  a shield worn, an item held, past the class level ceiling, no primary weapon,
  either weapon two-handed, heavier than the primary, over the carry limit. The
  confidence line is the product of the weapon skill and dual wield, halved.
  `envenom` refuses without the skill, covers food and drink with a poison marker
  unless blessed or fireproof, and coats an edged weapon with a `TO_WEAPON` poison
  affect unless it is blunt or already special.

## Magic

- `CastCommand` is `do_cast`: the two word syntax, `Cast which what where?`,
  `You're still a little woozy.`, `You don't know any spells of that name.`,
  `You can't concentrate enough.`, the mana formula with its fifty point first
  level, six of the eight target kinds, `Not on that target.`, `You don't have
  enough mana.`, `You lost your concentration.` with its half mana loss, and the
  retaliation when an offensive spell lands. `SaySpell` announces the incantation
  to the room, in the real spelling to a classmate and in syllables to everyone
  else. A cast that lands, and a cast that slips away, both train the spell through
  `SkillImprove`, as `do_cast` does at its concentration roll.
- The roster the port carries, family by family, is in
  [affects and spells](../systems/affects-and-spells.md). A spell outside it
  answers `That spell is not available yet.`
- Three branches change how a target is resolved, so they are worth knowing here.
  `earthquake` is `TAR_IGNORE` and reaches every occupant the caster may legally
  hit, `calm` is `TAR_IGNORE` because it works on the room, and `cancellation` is
  `TAR_CHAR_DEFENSIVE`, so both of the last two land on the caster unless another
  character is named. `stone skin` is `TAR_CHAR_SELF`. Every other offensive spell
  falls back to the current opponent. The object branches of `bless`, `curse`,
  `invis`, `poison`, and `detect poison` live in `Spells.Objects.cs` and
  `Spells.Status.cs`, where an affect is stored on the object rather than applied
  to a character, or a food or weapon flag is read or written.
- `summon`, `portal`, `nexus`, `locate object`, `continual light`,
  `control weather`, and `ventriloquate` read the words the player typed after the
  spell, which is why their target kind ignores a resolved victim.
  `cast 'transport' <object> <person>` hands a carried object to another player
  anywhere in the world, which is the one branch ROT implements in the casting verb
  rather than in the spell. The same-socket refusal is skipped when no connection
  directory is available.
- The eligibility question is `Fight.IsSafeSpell`, the silent `is_safe_spell` port:
  the caster is always spared by an area spell, as is any charmed monster or pet,
  anybody in a safe room, a shopkeeper or a service mobile, and a player the clan
  and player-killing rules protect.
- `ItemCastCommands` is `recite`, `brandish`, and `zap`, and `ObjCast` is the
  `obj_cast_spell` they share. A scroll fires up to four spells at its own level
  and is destroyed whatever the concentration roll does; a staff reaches every
  occupant the spell's target kind allows and blazes away on its last charge; a
  wand fires once at the named target, or at the wielder's opponent when nothing is
  named, and explodes on its last charge. Each verb takes the source's two rounds
  of lag, refuses a stunned wielder, and rolls `20 + skill * 4 / 5` against its own
  item skill, spending the charge even when the roll fails. `ObjCast` resolves the
  target from the spell's kind rather than from the typing: an offensive spell
  falls back to the current opponent, a defensive one to the wielder, and an object
  spell to the object the player named, with the safe-room refusal applied exactly
  as `cast` applies it.

## Movement and travel

- `DoorCommands` is `open`, `close`, `lock`, `unlock`, and `pick`, with their
  `find_door` and `has_key` helpers. Each of the first four tries an object first
  and a room exit second: a portal keeps its `EX_*` bits in `value[1]` and its key
  in `value[4]`, a container or pit keeps `CONT_*` in `value[1]` and its key in
  `value[2]`, and an exit keeps both in `Exit.Flags` and `Exit.Key`, where a
  negative key is ROT's "no lock at all". Opening and closing report on the far
  side of a door; locking and unlocking only click there, which is the source's own
  choice. `find_door` takes a direction word or a keyword, prefers the evil-aligned
  underground slot, and requires the slot to be a door, so a plain passage answers
  `You can't do that.` `pick` shares the lookup, charges the skill's beats before
  anything else, refuses while a mobile five levels above the picker stands by,
  rolls the learned percentage, and lets an immortal past the closed, no-lock, and
  pickproof gates.
- `EnterCommand` is `do_enter`: stepping through a portal. A portal carries its
  contract in its four values, so `enter` reads the charge count, the door bits,
  the gate flags, and the destination vnum from the object itself. It refuses a
  closed gate to anybody below knight trust, a curse or a no-recall room to anybody
  below that trust, and a destination that is private or that the traveller cannot
  see, then moves the traveller, brings charmed followers through after them,
  spends a charge, and lets a spent gate fade.
- `enter` takes an `ITEM_PORTAL`; the moveable exits `randomize_entrances` builds
  are `ITEM_EXIT` objects, and those are walked through by naming their direction,
  which is `EnterExitCommand`. It reads the destination out of `value[0]`, refuses
  a gate that leads nowhere, into itself, into a room the walker cannot see, or
  into a private room below implementor trust, and charges the same sector cost as
  a walk plus one round of lag. Its departure line names the gate:
  `You leave north.` to the room, never `north` as a direction. `go` carries this
  handler too.
- `RecallCommand` is `recall` and its `/` alias. It refuses a mobile that is not a
  pet, announces the prayer to the room, then picks a clan hall that is not the
  altar, the evil temple for an evil character, or the ordinary temple. A missing
  destination, `ROOM_NORECALL`, or the curse affect at or below hero level refuses.
  Out of a fight it costs experience, and the aggressor in a player fight also
  loses a quarter of their hit points to the wrath of Thoth. The move costs a
  quarter of the remaining movement and records a trail with a zero destination. A
  pet is recalled by a recursive call, so it follows its master's destination
  rules.
- `PositionCommands` is the five position verbs: `stand`, `rest`, `sit`, `sleep`,
  and `wake`. Each takes an optional furniture argument, which must be an
  `ITEM_FURNITURE` carrying the bit for that verb and preposition (`STAND_AT`,
  `REST_ON`, `SIT_IN`, `SLEEP_AT`), and remembers the piece in `Character.On`, the
  field `hit_gain` and `mana_gain` read for their rate. A piece already occupied to
  its `value[0]` capacity refuses another body unless that body is already on it.
  `stand` looks around after waking, and `wake` with no argument is `stand`, which
  is how a sleeper reaches the shorter verb.

## Communication

- `TellCommand` is `do_tell` and `do_reply`: the target anywhere in the world with
  a mobile restricted to the room, `Tell whom what?`, the quiet and corner
  refusals, the deaf and quiet recipient, the AFK hold with its buffered line and
  its count, and the fight hold behind `autostore`. A delivered tell sets the
  recipient's reply address and costs `max(2, 9 - level)` lag.
- `SpeakCommands` is `do_emote`, `do_yell`, and `do_shout`: the room, the area, and
  the world in that order, with `emote` refusing when emotions are off and `shout`
  both toggling what the listener hears and costing a combat round.
- `ChannelCommands` is the six public channels, `gossip`, `grats`, `quote`, `ask`,
  `answer`, and `music`, driven from one table because the source repeats the same
  body six times: the quiet and revocation refusals, the two-word profanity screen
  with its immortal exemption, the corner, the toggle when nothing is said, and the
  lag every message costs.
- `GroupTellCommand` and `ImmTalkCommand` are `gtell` and `immtalk`: a group line
  that reaches sleepers and an immortal line that costs nothing, both filtered by
  their listeners' own off bits.
- `CommSettingCommands` is `channels`, `deaf`, `quiet`, `afk`, and `replay`: the
  status listing, the two silences, the away flag with its waiting count, and the
  drain of held tells. `Act` gained `$t` and `$T` for the spoken line, which every
  one of these verbs needs. A forgotten speaker is silenced for that listener, a
  tell to a link-dead player is held for `replay`, `channels` reports the
  snoop-proof flag and the scroll length, and `qgossip` carries the quest channel.
  The `ooc` row is commented out of the source's table, so nobody can speak on it.
- `ClanCommands` is `clan`, `cgossip` and its `=` short form, `clead`, `guild`,
  `member`, and `noclan`. `clan` is the `{F` clan channel: a message reaches the
  members of the speaker's own clan, a bare `clan` toggles the channel, and
  `clan list` prints the roster frame. It costs no lag and applies no profanity
  screen, which is the one way it differs from every other channel. `cgossip` is
  the `{E` channel that clan members and immortals share, so a member of one clan
  gossips to every clan at once; it does screen the two words, refuses a quiet
  speaker, and costs the usual `max(2, 9 - level)` lag. `clead` makes a character
  their clan's leader or takes that away, `guild` sets a membership or clears it
  with `none`, `member` is both halves of an invitation (a leader types a name, the
  invited character types `accept` or `deny`) and the leader's way of expelling a
  member, and `noclan` is the immortal ban on joining pkill clans. The runtime
  roster of `clans.c` is dead weight in ROT 1.4, because nothing ever builds it, so
  it is not ported.
- `EmoteCommands` is `pmote`, `pose`, and `smote`. `pmote` is a normal emote whose
  text is rewritten per observer, so a named observer reads `you`; `smote` is the
  same rewrite over a line the player writes in full third person, which is why it
  must contain the speaker's own name. Both skip a recipient without a descriptor,
  which in the port is any mobile. `pose` prints a random class line from
  `pose_table`, drawn from a band no higher than the level.

## Shops, services, and progression

- `ShopCommands` is `list`, `buy`, `sell`, and `value`, with `Shop` supplying
  `find_keeper`, `get_obj_keeper`, `obj_to_keeper`, and the money move, and
  `ShopPricing` the `get_cost` body. `buy` carries the unlimited line, the stock
  count, the level gate, the two carry limits, and the haggle; `sell` the refusal
  for an item the shop will not take, the keeper's own purse limit, the resale
  discount for a twin, the trash and extract destruction, and the decay timer.
  Every keeper line is anchored on the keeper and sets the customer's reply address,
  and a price that was haggled trains the haggle skill. A `ROOM_PET_SHOP` room has
  no keeper: `list` and `buy` read the mobiles in the room one vnum up instead, and
  a sale charges `10 * level * level` for a charmed, channel-muted clone that
  follows the buyer.
- `ServiceCommands` is `heal`, `repent`, and `curse`. Each finds its shopkeeper by
  act flag (`ACT_IS_HEALER`, `ACT_IS_PRIEST`, `ACT_IS_SATAN`), prints a price list
  when asked for nothing, matches the first word of the argument against its own
  table, refuses when the purse cannot cover the price, charges a round of lag, and
  hands the spell to the shopkeeper at the shopkeeper's level. `heal` also restores
  mana for its energizer word; the `align` word of `repent` and `curse` moves
  alignment by two hundred and drags the pet along. A prayer is refused to the
  wrong alignment while the `align` word is exempt, `curse` counts gold and silver
  but not platinum, and the voodoo service always takes its cheap branch because no
  doll object type exists.
- `PracticeCommand` is the `do_practice` port: the three-column list with the
  learned percentage and `You have N practice sessions left.`, then the awake
  check, the `ACT_PRACTICE` trainer scan, the session check, the `find_spell`
  lookup (`SkillTable.FindSpell`), the class adept ceiling of 75, and the gain of
  `int_app[INT].learn / rating[class]`. Awake means `IS_AWAKE`, which is resting or
  better, so a sleeping character gets `In your dreams, or what?`. The gain is
  integer division with no floor, so a session can add nothing, as in the source.
  The messages `You practice $T.` and `$n practices $T.` are built directly rather
  than through `Act.Write`, because the engine has no `$T` token yet.
- `TrainCommand` is the `do_train` port: the `ACT_TRAIN` trainer scan, the session
  count when the argument is empty, and the menu of attributes still below
  `get_max_train`. `hp`, `mana`, and `move` each add ten to both the maximum and
  the current value; a named attribute costs one session and raises the permanent
  score, with the class prime costing nothing extra because ROT gives every class
  `skill_adept` 75 and a cost of one.
- `TrainingCommands` is `gain`, `groups`, and `class`, plus `info`, which carries
  the same handler as `groups`. `gain` needs a mobile with `ACT_GAIN`; with no
  argument it asks, `list` prints every group and non-spell skill the class could
  still buy with its price, `convert` trades six practices for a session, `study`
  trades a session for six practices, and `points` costs two sessions for one
  creation point and recomputes the experience total. Anything else is a group name
  or a skill name, priced by its `rating` column: a group that is already held, one
  beyond the class, or one costing more sessions than the character has is refused
  in that order. `groups` prints the hint that points at `class`, then either what
  the character holds plus its creation points, the whole table, or one group's
  members. `class` prints the same three views with class-aware headers, and its
  member listing prices each entry by the level the character's class learns it.

## Notes, signs, and boards

- `NoteCommands` is the whole `note.c` family: `note`, `idea`, `penalty`, `news`,
  `changes`, and `weddings` are one routine with a different board, and `unread`,
  `bug`, and `typo` sit beside it. A bare word or `read` prints the newest unread
  note, `read <n>` one by number, `list` the board with an `N` marking what is
  unread, `remove` drops the reader from a note somebody else addressed or deletes
  their own, `delete` does the same above creator trust, `catchup` marks the board
  read, and `+`, `-`, `subject`, `to`, `clear`, `show`, and `post` edit a draft.
  Writing is gated: `news` needs knight trust, `changes` needs creator, `weddings`
  needs the `wedpost` flag or immortality. `bug` and `typo` append a timestamped
  line to a report file instead of posting.
- `NoteCommands.Sign` is the `parse_sign` port from `sign.c`, not a board: the same
  draft machinery as `note` with the `sign` text type, and `post`, `send`, or
  `save` drops object 1118 into the room carrying the draft as an extra description
  keyed `sign`. `look <keyword>` prints that description, because the
  extra-description half of `do_look` reads the instance list before the
  prototype's and before the object's own keywords.

## Staff tools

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
  `save_char_obj`; `wizlist` prints the immortal banner and, at a raw level of 110,
  maintains the roster file; and `randclan` prints its line, because all fifteen
  rows of `clan_table` have the altar as their entrance and `randomize_entrances`
  therefore has nothing to shuffle.
- `StaffWorldCommands` is `load`, `purge`, `clone`, `restore`, `vnum`, `pack`, and
  `wipe`. `load` takes `mob`, `obj`, and, at `CREATOR` and above, `voodoo`, which
  names a doll after a player by rewriting the `%s` in the prototype's three
  strings. `load obj` reads a level it then ignores, because the port's prototypes
  are all new format and `create_object` honours the level only for the old one.
  `purge` has no world-wide form: a bare `purge` sweeps the room of mobiles and
  objects that do not carry `ACT_NOPURGE` or `ITEM_NOPURGE`, and a named target is
  one character, refused for a peer, for any player below `DEITY`, and for the
  speaker themselves. `clone` walks the `obj_check` rank ladder, refuses an exit
  object, and copies a container down through its contents; a mobile clone rides
  the save document rather than forty hand assignments. `restore` fills a
  character, a room, or, at `SUPREME`, every player, strips plague, poison,
  blindness, sleep, and curse, and leaves `PLR_NORESTORE` alone. `vnum` searches
  mobiles, objects, skills (with the slotted row), and areas. `pack` hands over the
  survival kit `NewbieEquipment` builds, refusing anybody at tenth level unless the
  giver is `DEMI`. `wipe` sets `COMM_WIPED`, saves, and drops the session.
- `StaffControlCommands` is the five verbs that reach across sessions. `force`
  refuses `delete`, `reroll`, and `mob`, then either runs the line for one
  character, or for `all`, `players`, or `gods`, each with its own trust floor. The
  line runs through a fresh interpreter anchored on the victim, so every gate and
  refusal is the victim's own. `snoop` needs the target's connection, refuses one
  that outranks the reader or is snoop proof, refuses a busy or looping chain, and
  tells the other staff unless the reader is the implementor. `switch` enters a
  mobile, copying the prompt and comm word, and `return` leaves it. `log` toggles
  the global switch for `all` and `PLR_LOG` on one player.
- `StaffInspectionCommands` is `stat`, `memory`, `dump`, `mwhere`, `owhere`, and
  `string`. `stat` dispatches `room`, `obj`, `char`, and `mob`, and tries a bare
  word as an object, then a character, then a room. The three dumps print one field
  per line, with the flag vectors named through `FlagNames` and the affects listed
  as the source lists them. A character dump reports `Age`, played hours,
  `Last Level`, and the idle timer on one line, from the player clock, and a mobile
  reports no age at all. `memory` reports the loaded table counts and the managed
  heap; `dump` queues the same numbers to `mem.txt` through the report channel and
  says nothing, because the pulse loop may not write to the disk. `mwhere` with no
  argument lists the players on, showing a switched body as the puppeteer behind
  it. `string` rewrites `name`, `short`, `long`, `title`, `who`, and `spec` on a
  character and `name`, `short`, `long`, and `extended` on an object; `spec` binds a
  mobile's special procedure by name, resolved through `SpecFuns.TryLookup` the way
  `spec_lookup` resolves it, so `spec_breath_f` lands on `spec_breath_fire` and an
  unknown word answers `No such spec fun.` A character dump prints the live and
  killed counts of its prototype on one line.
- `SocketsCommand` is `sockets`, the staff listing of open sessions. It reads
  `IConnectionDirectory.Snapshot()` from the command context and prints the
  source's own `[%3d %2d] name@host` line per session, then the on count. Mobiles
  are skipped, as is anybody above the reader's level or invisible to them, and a
  name argument filters the list with `is_name` prefix semantics. A session that
  has not finished login is still listed, with `(none)` for its name. The directory
  itself lives in `RotMud.Commands/Interp/IConnectionDirectory.cs` as an interface
  over `SessionInfo` records, implemented in `RotMud.Server/Net/SessionDirectory.cs`
  over the transport registry, so no command file knows what a socket is.
- `StaffChannelCommands` is `wiznet` and the five echoes. A bare `wiznet` toggles
  the `on` bit, `on` and `off` set it, `status` lists the bits that are set, `show`
  lists the options the reader's trust reaches, and any other word toggles that
  option if the trust floor in `wiznet_table` allows it. `gecho` reaches every
  player, `echo` one room, `zecho` one area, and each withholds the
  `global>`/`local>`/`zone>` bracket from readers below the speaker's level.
  `pecho` names one character and echoes to both. `wecho` frames the line, repeats
  it three times, and then restores and pacifies the world.
- `QuestItemCommands` is `mquest` and `mpoint`, one toggle with two bits:
  `ITEM_QUEST` and `ITEM_QUESTPOINT`, flipped on a carried object by keyword with
  `$p` naming it either way.
- `ImmortalTravelCommands` is `at`, `goto`, `transfer`, `teleport`, `poofin`,
  `poofout`, and `gset`. `at` runs a command from a target room and moves the
  character back afterwards, but only if the command did not remove them from the
  world, which is what the source's character-list re-walk is for. `goto` is the
  immortal half: the same location search (a room vnum, then a visible character
  anywhere, then a visible object), a private-room refusal that counts the
  occupants, a look on arrival, and a fall back to the room `gset` recorded when no
  argument is given. The search reads a `count.name` prefix, so `goto 2.guard` and
  `transfer Fuzz 2.portal` reach the second match, which is what `get_char_world`
  and `get_obj_world` give the source's `find_location`. Its two echoes come from
  `poofout` and `poofin`, and a stored
  line prints verbatim because the source sends it through `$t`; that is why both
  verbs refuse a line that does not contain the speaker's own name. `transfer` and
  `teleport` are one row twice, since `interp.c` points both at `do_transfer`: a
  victim, an optional destination that defaults to the speaker's room, the
  private-room gate, and then the same ladder and the same two echoes `corner`
  uses. `all` moves every visible character and needs `CREATOR`.
- `RemortCommand` is `remort`, a port addition after `eval`: an immortal changes
  their own class in place, or, at God rank or above, names a mortal after the
  class to change that character instead. The new class's base and default groups
  are added at one percent per unknown member, so existing skills keep their
  percentages and the character holds both classes' skills, and the class weapon is
  raised to forty when it is lower. Level, experience, practices, training,
  statistics, vitals, money, alignment, and carried objects are untouched. An
  unknown or unchanged class and a fight are refused, the remote form also refuses
  a hero or an absent character, and the change is saved at once.
- `UtilityCommands` is `rent`, `qui`, `surrender`, and `quest`. `rent` refuses
  because this engine saves and quits; `qui` refuses a half-typed quit and is
  shadowed by `quiet` in the table order, as it is in the source. `surrender`
  requires a fight, ends it, and then gives a mobile opponent one free swing that
  re-engages the fight. `quest` joins a running global quest, or lets an immortal
  turn the flag on and off, clearing every participant's flag on the way off.

## Where the engine differs

Engine-level deviations, the ones that are not about a single verb, are listed in
[command dispatch](commands.md#9-implementation-shape): an unported handler
answers `That command is not available yet.`, `act()` covers a named set of tokens,
and a recipient who cannot see the actor is skipped rather than shown as
`someone`.

## Related

- [Command dispatch](commands.md): the pipeline, the table, and the gating rules.
- [Command catalogue](command-catalogue.md): the twenty most-used verbs as tables.
- [Staff tools](../operations/staff-tools.md): the same verbs from an operator's
  point of view.
