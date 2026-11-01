# Changelog

All notable changes to this project are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added

- The pager. `help` and any other long listing now arrive a page at a time: an empty line asks
  for the next page and any word drops the rest, and nothing typed while a page is waiting
  reaches the interpreter. `scroll` without an argument reports the current length, `scroll 0`
  turns paging off, and the length is saved with the character.
- `password`. The current password and the replacement are collected behind a masked prompt,
  verified against the stored Argon2id hash off the pulse loop, and the new hash is written on
  its own, so a credential change cannot race an autosave. A wrong password costs ten seconds,
  a replacement shorter than five characters is refused, and a mobile is ignored.
- `wedpost`, the staff toggle that allows or forbids wedding announcements. As in the source,
  the right is per session and lapses on the next login.
- `mock`. A swing that reports what it would have done without touching anybody: no fight
  starts, no hit points move, and no parry, dodge, or shield block runs. Only a safe room and a
  mobile victim are refused, and an immortal may measure anybody. The report names the attack
  and the figure, and the figure is the one the real pipeline rolls, because both now share
  one implementation.
- `voodoo`, with `pin`, `trip`, and `throw`. A doll made by casting `voodoo` on a body part
  carries the player's name, and holding it lets its owner work on that player: a pin, a trip,
  or a gust of wind that throws them through a random exit or into a wall. Each action hangs a
  one tick protection on the victim, so nobody can be worked twice in a row.
- `is_voodood`, the one clause that lets a player attack another outside the clan rules: a
  victim carrying a doll naming the attacker is fair game below hero level.
- The jukebox. `play` asks a jukebox for a song by a prefix of its title, `play list` prints
  what the box carries, `play list artist` prints it in two columns, and `play loud` queues the
  song on a channel every listening player hears. `music.txt` is parsed at boot into sixteen
  songs, a song announces its artist and title and then gives one lyric line every six seconds,
  and a box holds three songs behind the one playing. Examining a jukebox now lists its songs.
- `Songs.cs` in the domain: `Song`, `SongBook`, the `SongFile` parser with the source's three
  limits (20 songs, 100 lines a song, a `#` end marker), and `SongChannel` for the loud queue,
  with `MudWorld.Songs` and `MudWorld.Channel` holding them for the world.
- `MusicHandler`, the `PULSE_MUSIC` phase handler that walks the channel and every playing
  jukebox one line at a time. The phase has been scheduled since 2.5 with nothing behind it.
- The mobile special procedures. A mobile bound by an area's `#SPECIALS` block now
  behaves like its prototype says: the six breath weapons, the three fighting casters
  and the two adepts, the judge, the executioner and the guard, the corpse-eating fido,
  the janitor, the walking mayor, the poisonous bite, the thief, the backstabbing
  nasty, the troll and the ogre, the patrolman with his whistle, the dog, and
  `spec_boaz`. All 532 mobiles the shipped areas name are bound.
- `SpecFun` and `SpecFuns` in the domain, the `spec_table` names and the prefix lookup
  the area files are resolved through, and `MayorRoute` for the mayor's shared walk.
- `ActTarget.ToAll`, the `TO_ALL` target six of the procedures speak with.
- The last sixteen spell routines. `call lightning`, `faerie fog`, and `gate` reach across
  the world; `acid breath`, `fire breath`, `frost breath`, `gas breath`, and
  `lightning breath` cover the aimed hit, the two cones, and the cloud; `general purpose`
  and `high explosive` are the two flat damage guns; and `animate`, `conjure`,
  `floating disc`, `resurrect`, and `empower` leave something behind, from a zombie made
  from a corpse to a spell bound into a potion. Every row of `skill_table` that names a
  routine now reaches one.
- `Effects.AcidOnCharacter`, `AcidOnRoom`, `PoisonOnCharacter`, and `PoisonOnRoom`, the two
  elemental effects the breath weapons needed. Acid etches armour rather than destroying it,
  and poison sours food and drink where the other four destroy what they catch.
- `ObjectVnums.Disc`, `Potion`, and `Scroll`, for the three prototypes the new spells build
  their results from.
- The record verbs. `trust` parks a trust level on a character, `squire` and `knight`
  raise one player to the two fixed immortal levels behind the `PLR_KEY` bit, `dupe`
  maintains the seven name alternate-account list, `finger` reports when a stored player
  last saved, `wizlist` prints the immortal banner and maintains its roster, and
  `randclan` announces the entrance shuffle.
- `WizList` on the world with `WizListRepository`: the roster is kept in the source's own
  `name level` format beside the board files, loaded at boot and rewritten off the pulse
  loop, and an empty roster deletes the file. `wizlist add` and `wizlist delete` are gated
  on a raw level of 110, which is the source's own gate.
- `ICharacterArchive` and its server implementation, so a command can ask the store about a
  character who is not logged in. The reply arrives on a queued pulse action, which keeps
  the read off the pulse loop and the answer on the thread that owns the world.
- The sign editor. `sign` writes a floating sign, and `sign post`, `sign send`, or
  `sign save` drops object 1118 into the room with the text attached as a `sign` extra
  description. It shares the note draft machinery through a new `NoteKind.Sign`.
- The extra-description half of `look`. A keyword now selects an object's instance
  description, then its prototype's, then the room's, and the matches count towards the
  `look 2.keyword` form, which is what makes a written sign readable.
- `PlayerLimits.MaxDupes`, `ObjectVnums.QuestSign`, and `GameObject.ExtraDescriptions` for
  the per-instance description list a sign needs.
- The lock and process verbs. `wizlock` and `newlock` flip the two host flags that login now
  enforces at the door, and `reboot`, `reboo`, `shutdown`, and `shutdow` cover the countdown
  words, the two refusals that demand a full spelling, and the halt itself.
- The ban family. `ban`, `permban`, `allow`, and `deny` manage a site list that keeps only
  permanent records in `data/ban.txt`, with the source's placement rules, its trust ladder for
  changing a record somebody else set, and the `PLR_DENY` teardown for `deny`.
- The login site check. A `BAN_ALL` site is dropped at accept, a `BAN_PERMIT` site is refused
  unless the character is permitted, a `BAN_NEWBIES` site cannot start a new character, and a
  denied character is refused at the name prompt. The deny check had no reader before this.
- `BanList` and `BanStore` with `BanSaveWorker`: an immutable snapshot the login path reads
  without a lock, and a queued whole-file write so no verb touches the disk on the pulse loop.
- The question channel. `qgossip` and its `-` alias reach only characters on a quest and
  immortals, refuse an off-quest speaker before the toggle, and reuse the shared channel
  runner through a `QuestOnly` flag.
- The four punctuation rows that repeat a verb. `.`, `,`, `;`, and `:` now reach `gossip`,
  `emote`, `gtell`, and `immtalk`, which is why a punctuation alias no longer answers that it
  is unavailable.
- The arrival announcement. `Announce` ports `do_announce`'s broadcast half and is called when
  a mortal enters the world, before `look auto`, reaching every player who has not silenced
  the info channel.
- The `tables.c` flag tables. `tools/generate_flag_tables.py` emits all 36 `flag_type`
  arrays (584 entries) from the C source, resolving the named bit constants through
  `merc.h`, and `FlagTables` supplies the lookups the builders' editors need: `IsStat`,
  `TryLookup`, `TryParse`, `Format`, and `TryGetBit`.
- `IServerControl` and its server implementation, the seam a staff command will use to flip
  `wizlock` or `newlock` and to halt the process, carried on `CommandContext` beside the
  connection directory.
- `CharacterRepository.DeleteAsync` with `CharacterDeleter` and `CharacterDeleteWorker`, so
  removing a stored character runs off the pulse loop.
- The immortal control and comms block, seventeen commands. `wiznet` with its twenty options and
  trust floors, the five echoes (`echo`, `gecho`, `wecho`, `zecho`, `pecho`), `force`, `snoop`,
  `switch` and `return`, `log`, `stat` with the `rstat`, `ostat`, and `mstat` dumps, `string`,
  `memory`, `dump`, `mwhere`, and `owhere`. `WiznetBroadcast` is the helper every other staff
  command announces through, and `Character.Wiznet` persists the preference.
- The log and snoop block of the interpreter. A typed line now reaches a snooper and the server
  log through `ICommandSink`, and a line that misses the command table is logged as `LOG_NORMAL`
  because that is the policy the C scan ends on.
- `IConnectionDirectory` grew `HasSession`, `Snoop`, `ClearSnoops`, `SwitchInto`, and
  `ReturnToBody`, so a command can ask the transport to read or move a connection without ever
  naming a descriptor.
- `TrustResolver` resolves through a puppeteer, the `desc->original` clause of `get_trust`, which
  is what makes `return` reachable from inside a switched body.
- `FlagNames` gained the `act`, `comm`, `off`, `form`, `parts`, `wear`, and `room` name lists the
  staff dumps print, and `Character` gained `WhoDescription` for the ten-column `who` card that
  `string <name> who` writes.
- The connection directory and `sockets`. `IConnectionDirectory` gives the command layer a
  snapshot of open sessions without exposing a socket type, and `sockets` prints the staff listing
  it enables: `[%3d %2d] name@host` per session, then the on count, with mobiles, outranking
  characters, and characters the reader cannot see filtered out. A name argument matches by `is_name`
  prefix. A context with no directory says so instead of printing an empty table.
- `CommandContext.Connections`, threaded through `For` and supplied by `GameCommandExecutor`, so a
  handler that needs the session view can ask for it while the REPL and unit tests pass null.
- The boards. `note`, `idea`, `penalty`, `news`, `changes`, and `weddings` are
  one `parse_note` routine with a different board behind it, covering read,
  list, remove, delete, catchup, the `+` and `-` line editors, subject, to,
  clear, show, and post; `unread` reports what is waiting on each of them; and
  `bug` and `typo` file a report line. Unread state is one stamp per board, saved
  with the character, and the boards keep the source's own record format in one
  file each under `data/boards`, written by a background worker rather than on
  the pulse loop.
- The trainer trio. `gain` spends training sessions on groups and skills, or
  converts between practices and sessions, and `groups` and `class` print the
  group table three ways, with `class` pricing each member by the level the
  character's class learns it. `info` carries the `groups` handler. Buying a
  group now records it in a new `group_known` ledger on the character, which is
  saved with the character document, and the generated group table carries the
  per-class `rating` column it had been dropping.
- The service counters and the object comparison. `heal`, `repent`, and
  `curse` find their shopkeeper, print a price list, match a service word,
  charge the purse, and hand the spell to the shopkeeper at its own level;
  `compare` scores two carried objects and says which looks better, and with one
  argument it compares against what is already worn. `hit` carries `do_kill`
  and is wired to the kill handler.
- The listings and the staff transport pair. `motd`, `imotd`, `rules`, and
  `story` forward to the help lookup; `areas` prints the loaded area credits in
  two columns; `commands` and `wizhelp` dump the ordered command table through
  the `show` column; `whois` prints one character's line with its sex, clan, and
  visibility columns; `count` reports the number on and the day's peak; and `at`
  and `goto` give staff a way to run a command elsewhere and to travel there.
- The last of the player verbs. `peek` and `track` read another character's
  inventory and the movement ring every step records; `recall` and its `/` alias
  take a character home through three destinations, charge experience out of a
  fight, and bring a pet along by recursion; `donate` and `cdonate` drop one
  object into a pit; `second` wields an off-hand weapon with the source's whole
  refusal ladder; `envenom` coats food, drink, or an edged weapon with a
  `TO_WEAPON` poison affect; `surrender` ends a fight and hands a mobile
  opponent one free swing; `quest` joins or toggles the global quest; `rent` and
  `qui` refuse; and `junk`, `tap`, and `go` reuse the sacrifice and enter
  handlers.
- Tracking. `Character` keeps the twenty-entry ring of the last steps taken,
  written by `MovementCommands` and by `recall`, and `AwarenessCommands.Track`
  walks players first and then mobiles in the same area, charging movement on a
  success and half a step on a failure.
- Donation pits. `RoomVnums.Pit` and `ObjectVnums.Pit` join the vnum constants,
  and `MudWorld.GlobalQuest` carries the quest flag the `quest` verb flips.
- The immortal `advance` command, the `do_advance` port: the syntax, missing
  player, and NPC refusals, the 1 to 110 range, the trust ceiling, the raise and
  demote banners, the per-level gain line, the re-raise loop after a demotion,
  and the experience reset and save at the end. `LevelGain` gained the `wis_app`
  practice column, and `LevelUp.Apply` now grants a level's practices and its
  training session, so a level actually pays out.
- Skills, practices, and training. `skill_table` (156 rows: level per class,
  learning rating, minimum position, spell flag) and `group_table` (48 groups)
  are generated from `const.c` by `tools/generate_tables.py`; `AttributeTables`
  carries the `int_app` learning rate; `SkillGrants` ports `group_add` and
  `gn_add`; `Character.Learned` holds the percentages and the save document
  stores them densely. `practice`, `train`, and `skills` now work, including the
  trainer check, the class adept ceiling, the training menu, and the attribute
  ceiling from `get_max_train`. Character creation grants `rom basics`, the class
  base group, and recall at fifty percent, as `nanny` does.
- Starting equipment. `NewbieEquipment` ports `can_pack` and the `do_pack`
  contents list, hands a new character the survival pack and the three map
  objects, and places them in the school room; `inventory` lists what a character
  carries, annotating containers with their content count.
- Link-dead handling. `SessionRegistry.TryGetPlayingByCharacterName` ports
  `check_playing`, so logging in a name that is already in play asks
  `Do you wish to connect anyway (Y/N)?` and either returns to the name prompt or
  moves the character to the new connection. The displaced connection closes with
  the new `Replaced` (4004) close code.

- Object persistence. Everything a character carries, worn items and container
  contents included, is written into the save document as a recursive `items`
  list and rebuilt against the world's object index on the next login. An object
  whose prototype the world no longer loads is dropped rather than guessed at.
  `GameObject` gained an instance `Level` plus `TotalWeight` and `TotalNumber`
  (`get_obj_weight` and `get_obj_number`), and a departing character's objects
  leave the world list so reconnects cannot grow it.
- The basic object loop. `get` (one object, `all`, and out of a container, with
  the optional `from` keyword), `drop` (one object and `all`), `wear`, `wield`,
  and `hold` through the whole `wear_obj` slot ladder, `remove` (one and `all`),
  `equipment` in `where_order`, and `look in <container>`. The take and capacity
  refusals use `can_carry_n` and `can_carry_w`, which the new `str_app` columns
  feed; `ITEM_NODROP` and `ITEM_NOREMOVE` are honoured.
- `$p` and `$P` in the act engine, so an object can be named in a sentence and
  reads as `something` to anyone who cannot see it. That is what every object
  verb's room echo needed.
- `WearSlots` (`where_name` and `where_order`), `ItemTypes` (`ITEM_*`),
  `ContainerFlags` (`CONT_*`), and `Character.CarryNumber`, `CarryWeight`,
  `CarryCapacityNumber`, `CarryCapacityWeight`, `GetEquipment`, `Wear`, and
  `Unwear`.

- Area resets and live mobiles. `AreaReset` ports the whole `#RESETS` block
  from `db.c`: `M` spawns a mobile within the global and per-room limits and
  gives a dark room's mobile infrared, `O` spawns an object unless the area has a
  player or the room already holds that prototype and stamps the reset level and
  a zeroed cost, `P` fills a container through the world-wide object scan, `G`
  and `E` hand or equip an object on the last mobile, `D` parses a door state,
  and `R` shuffles up to four exits. Exit flags are restored afterwards in both
  directions. `Roll` gained `Range`, `Fuzzy`, `Bits`, and `Percent`, and
  `MudWorld` counts live mobiles and objects per prototype.
- `area_update` in `AreaUpdate`: the age ladder with the `age < 3` guard, the
  `!empty && (playerCount == 0 || age >= 15)` and `age >= 31` reset conditions,
  the 0 to 3 repop roll, the school and clan fast cycle, and the `empty` mark.
  `Area.Age` starts at 15 as `load_area` leaves it, and `Room` counts players per
  area so a reset never happens under one.
- Live mobiles. `MobileUpdate` ports `mobile_update`'s decisions: the activity
  test, the scavenging pick of the highest-cost takable object, and the wander
  door with its six-door bound, open and `ROOM_NO_MOB` checks, and the
  `ACT_STAY_AREA`, `ACT_OUTDOORS`, and `ACT_INDOORS` constraints.
  `AreaResetHandler` runs the resets on the area phase and
  `MobileUpdateHandler` moves mobiles on the mobile phase, the latter through
  the command layer's `MovementCommands.Move` so mobiles and players share one
  `move_char` port.
- `Directions.Reverse`, and the `GameObject` instance `Level` and `Cost` the reset
  level and the scavenger's valuation need.

- Combat. `violence_update` runs on the violence phase, so every character in a
  fight takes one round every twelve pulses: `multi_hit` with dual wield, haste,
  and the second to fifth attack ladder, `mob_hit` with area attacks and the fast
  and slow modifiers, and `one_hit` with the thac0 interpolation, the armour slot
  its damage class chooses, the five bit attack roll, weapon dice scaled by weapon
  skill, enhanced damage, sharpness, and the position multipliers. `damage` applies
  the 1,200 cap and both compression steps, sanctuary and the protection shields,
  parry, dodge, and shield block, immunity, resistance, and vulnerability, the hit
  point ladder down to mortal, incap, and stunned, the wimp-out, and death.
- `raw_kill`: a mobile leaves the world, so the reset counters see one fewer
  instance, and a player returns to their clan's death room with vitals at one and
  armour back to 100. Both drop what they carried, which stands in for a corpse
  until the corpse objects exist.
- Kill rewards. `KillReward` ports `xp_compute`: the base table by level range, the
  low and high level scaling, the alignment shift a kill causes, the alignment
  multiplier on the award, the randomisation, and the group division. A group kill
  pays each member and zaps the equipment its alignment will not carry.
- `kill`, `murder`, `murde`, `flee`, `wimpy`, and `consider`. `kill` covers the
  safe-room, service, pet, charmed-monster, kill-steal, and murder refusals; `flee`
  tries six doors and charges the escape with experience or with the wrath of
  Thoth; `wimpy` sets the threshold a character runs at; `consider` bands the
  difference into seven sentences.
- `ClanTable`, the `clan_table` port, with `is_clan`, `is_pkill`, and
  `is_same_clan`, plus `Character.Clan`, `Wimpy`, `Wait`, `Daze`, `Attacker`, and
  `Timer`.
- `CombatMath` (thac0, armour slots, weapon skill, skill percentages, immunity),
  `AttackTable` (the 41 row attack table with its damage classes), `DamageClass`,
  `WeaponTypes` and `WeaponFlags`, and `CombatSkills` (the `gsn_*` slots resolved
  once per process). `ClassTable` gained the `thac0_00` and `thac0_32` columns and
  `SkillTable` gained `NounDamageOf`, generated from the `noun_damage` column.
- The `$G` act token, which names the deity a refusal is attributed to: Thoth for a
  good or neutral speaker and Belan for an evil one.
- `CombatHandler` on the violence phase.

- Affects. `Affect` is the runtime node and `AffectEngine` ports `affect_to_char`,
  `affect_remove`, `affect_join`, `affect_strip`, `affect_find`, `affect_check`, and
  `affect_modify`, so a buff sets its flag bit and adjusts its field on the way in and
  undoes both on the way out. `ApplyLocations` names the `APPLY_*` fields, `Character`
  gained `Affects` and `SavingThrow`, and `SkillTable` gained `TargetOf`,
  `MinimumManaOf`, `BeatsOf`, `WearOffMessageOf`, and `ObjectWearOffMessageOf`.
- The affect tick. `AffectPulse` counts durations down, sends a wear-off line once per
  spell, fades an affect's level one time in five, applies poison damage to anyone not
  slowed, and takes a hit point from an incapacitated or mortally wounded character.
  `AffectHandler` runs it on the tick phase.
- Spells. `saves_spell`, `saves_dispel`, and the cast mana formula in `SpellSave`;
  `cast` with its refusals, target resolution, mana, lag, concentration roll, and
  retaliation; `SaySpell` for the incantation that a classmate hears in plain words and
  everyone else hears in syllables; and the `affects` listing with its level twenty
  detail. Ported routines: `armor`, `shield`, `bless`, `sanctuary`, `cure light`,
  `cure serious`, `heal`, `magic missile`, `shocking grasp`, `chill touch`,
  `burning hands`, and `fireball`.
- `Fight.DamageOld`, the `damage_old` port, sharing the damage core behind a flag
  because the source differs in only three places: the charmed-mobile redirection, the
  two-thirds death penalty, and the unblinking incapacity line.

- Death leaves a body. `make_corpse` builds a named corpse from the `limbo.are`
  prototypes, moves everything the body carried into it with decay timers on potions and
  scrolls, puts a mobile's whole purse inside and halves a player's on a clan kill, and
  honours `ACT_NO_BODY` and `ACT_NB_DROP`. `death_cry` picks a line from the body table,
  leaves the named part on the floor with a timer, and echoes a muffled cry into the
  neighbouring rooms.
- The auto-loot tail of a kill: auto-loot empties the body, auto-gold takes only the coins
  and only when auto-loot is off, and auto-sacrifice burns what is left.
- Money objects. `MoneyFactory` ports `create_money`, choosing among a single coin of each
  metal, a pile of one metal, and a mixed pile, with weight at a twentieth of the count.
  `get` banks coins into the purse and destroys the object, `get` with `PLR_AUTOSPLIT`
  shares them, `drop <n> coins` builds a new one, and `give <n> coins <victim>` moves them.
- `give`, `split`, and `sacrifice`: the object and coin forms of `do_give`, `do_split` with
  its remainder broken down into the next metal, and `do_sacrifice` with its three silver
  per level.
- `can_loot`, the corpse looting rules, checked when a take reaches into a corpse or
  container.
- `GameObject` gained per-instance `Keywords`, `ShortDescription`, `Description`, `Weight`,
  `ExtraFlags`, `Owner`, and `Killer`, so a corpse can carry the dead character's name and
  a flag clear never reaches the prototype.
- Regeneration. `Regeneration` ports `hit_gain`, `mana_gain`, `move_gain`, and
  `gain_condition`: the mobile `5 + level` base and the player stat and class formula, the
  position multipliers, the hunger and thirst halving, the room heal and mana rates in
  ninetieths, the furniture value, the poison, plague, and haste divisors, and the cap at
  the missing pool. `Character.Conditions` holds the four `COND_*` counters, starting full,
  slaked, and sober, and `Conditions` and `Sizes` name the constants.
- The rest of `char_update`. `CharUpdate.Tick` runs regeneration, stands a stunned character
  back up, burns an hour off a lit torch (warning at five charges, extracted and echoed at
  zero), drifts the four condition counters with their hunger, thirst, and sobriety lines,
  and then runs the affect half. `CharUpdateHandler` replaces `AffectHandler` on the tick
  phase.
- The eight combat skills. `bash`, `dirt`, `trip`, `kick`, `disarm`, `backstab`,
  `circle`, and `berserk` are methods on `Fight` in `Fight.Skills.cs`, each keeping the
  source's refusal order and its own chance arithmetic, with `SkillCommands` as the command
  table wrappers and `disarm` resolving the weapon it knocks loose, including the mobile that
  picks it back up.
- The `mob_hit` skill pick: one choice out of nine behind the offense flags and act bits, so
  a mobile bashes, kicks, trips, dirties, disarms, or goes berserk on its own.
- Object affects. `GameObject.Affects` holds what a spell laid on one instance, and
  `AffectEngine` gained `AddToObject`, `RemoveFromObject`, `FindOnObject`, and `FromData`, so a
  `TO_OBJECT` affect sets its extra flag, a `TO_WEAPON` affect reaches `value[4]`, and a worn
  object's affect is unapplied from its wearer when the affect goes.
- The equipment overhaul. `Character.Wear` is the `equip_char` port and `Character.Unwear` the
  `unequip_char` port: the `apply_ac` contribution by wear slot, the prototype affect list
  applied unless the object is enchanted, the instance list, the room light count, and the
  `affect_check` re-check on removal. `CombatMath.ApplyArmorBonus` carries the per-slot
  multipliers.
- The object spells: the object branches of `bless` and `curse`, plus `fireproof` and
  `remove curse`, and the `check_dispel` port in `Dispel`.
- Shops. `ShopPricing` ports `get_cost` with the buy and sell profit rates, the traded-type
  gate, the twin discount for stock the shop already has, and the wand and staff charge
  scaling. `Shop` ports `find_keeper`, `get_obj_keeper`, and `obj_to_keeper`, and `MudWorld`
  indexes the `#SHOPS` rows by keeper vnum. `list`, `buy`, `sell`, and `value` are wired with
  every refusal, `mult_argument` gives `buy 3*sword` its count, `is_safe` protects a
  shopkeeper, and `give` answers a money changer with the refusal ROT 1.4 left in place.
- `CombatMath` gained the slot-taking `get_weapon_skill`, the mobile `gsn_stun` chance, and
  the drunk penalty `get_skill` applies above `COND_DRUNK` ten.
- Communication. `tell` and `reply` with a world-wide target, the mobile room rule, and the
  AFK, fighting, and link holds; `emote`, `yell`, and `shout` at the room, the area, and the
  world; the six public channels `gossip`, `grats`, `quote`, `ask`, `answer`, and `music` from
  one table; `gtell` and `immtalk`; and `channels`, `deaf`, `quiet`, `afk`, and `replay`.
  `Character` gained `BufferedTells` and `Tells`, and `Act` gained the `$t` and `$T` spoken
  line.
- Item decay. `ObjUpdate` ports the whole of `obj_update`: the object affect countdown with
  its one-in-five level fade and the skill's `msg_obj` wear-off line, the decay timer, and
  the seven-line message switch for fountains, corpses, food, potions, portals, containers,
  and pits. A shopkeeper's stock banks `cost / 5` and says nothing, a floating object is
  announced to the room as well as its holder, and a player corpse or a floating container
  spills its contents into the room while anything else destroys what it holds.
  `ItemTypes` gained the missing `PORTAL` constant.
- The world clock and the weather. `WorldTime` is the `time_info` port and `Weather` the
  `weather_info` port, with `WeatherUpdate` running `weather_update` first in the tick: the
  hour, the day, month, and year rollover, the four sun phases, the barometric random walk,
  the six sky transitions, and their lines for every awake player outdoors. `time` reports
  the date on a twelve-hour face and `weather` the sky and the wind, with `GameCalendar`
  carrying the day and month tables and the ordinal suffix rule.
- Shop opening and closing hours, read from the world clock in `find_keeper`.
- Learning by doing. `SkillImprove` ports `check_improve`: a skill learns from every use, with
the coarse gate of `10 * int_app[INT].learn / (multiplier * rating * 4) + level` against one
roll in a thousand, a success adding one point, a failure adding one to three, and twice the
skill rating paid in experience. It is wired into the second to fifth attack ladder, dual
wield, the weapon hit and enhanced damage, parry, shield block, dodge, all eight combat
skills, and a haggled shop price, so a practised character can pass the practice ceiling of
75 and reach 100 by fighting.
- The level-up announcement. `LevelUps` ports the message half of `gain_exp`: `You raise a
level!!  ` with no newline, then `Your gain is: H/M hp, H/M m, H/M mv P/P prac.`, then a save
queued through the sink. The kill reward, the death penalty, and a skill improvement all call
it with the grant they were handed, so a level is never silent, and `LevelUps.Announce`
replays a multi-level batch one line at a time so each line carries its own totals.
- The status cohort. Twenty two spell routines: `cure critical`, the three cures that strip an
ailment through a dispel check, the five detection spells, `detect poison`, `infravision`,
`fly`, `giant strength`, `haste` with its slow-dispel branch, `refresh`, `invis` and
`mass invis`, `protection evil` and `protection good`, `blindness`, `poison` with its food and
weapon branches, and `plague`. The plague tick runs in `AffectPulse.ApplyPlague`, spreading
the strain through the room, weakening it hourly, and charging mana and movement for the
damage.
- Item casting. `ObjCast` ports `obj_cast_spell`, and `recite`, `brandish`, and `zap` drive it
from a scroll, a staff, and a wand with the source's two rounds of lag, its `20 + skill * 4 / 5`
item-skill roll, its charge accounting, and its destruction of the item on the last charge. A
scroll fires up to four spells at the scroll's level and burns out whatever the roll does; a
staff reaches every occupant its spell can target; a wand fires at the named target or at the
wielder's opponent. An offensive spell fired from an item draws the same retaliation a cast one
does.
- Groups and followers. `follow`, `order`, `group`, `nofollow`, and `report` work over
`Followers`, which ports `add_follower`, `stop_follower`, and `die_follower`. A charmed follower
takes its master's orders and re-runs them under its own permissions, with one round of lag for
the giver; `group` applies the source's fourteen level spread in both directions, lists the
party in its column format, and refuses a charmed member or a leader who is following somebody
else; `nofollow` releases the followers it was protecting; and a character who dies releases its
followers and unheads its group through `RawKill`.
- `gouge`, `feed`, and `rescue`. The last three `fight.c` verbs that answered
`That command is not available yet.` Gouge is the blind twin of dirt with none of the terrain and
refuses a victim who is already blind; feed bites for negative energy on a third of the skill, or
on any sleeping victim once the skill is worth two percent, and refuses a victim under a sixth of
their hit points; rescue does not add a blow at all, it releases both sides of the victim's bout
and puts the rescuer into the attacker's place. All three train through `SkillImprove`.
- `enchant armor` and `enchant weapon`, the last two spell rows that answered
`That spell is not available yet.` Both are one percentage roll against a failure built from what
the piece already carries: each existing bonus squared, each affect they cannot build on, the
cast level, and the blessed and glowing flags. Under a fifth of the failure the piece is
destroyed, under a third it is stripped of every affect and flag, at or under the whole of it
nothing happens, and above it the piece gains a point of armour class or of both weapon rolls
that an exceptional roll doubles. A first enchantment lifts the prototype's affects onto the
object and marks it enchanted, so a second cannot double them.
- Clans. The six verbs of `clans.c`: `clan` as the `{F` clan channel with its toggle and
`clan list`, `cgossip` and `=` as the `{E` channel shared by every clan and the immortals,
`clead` and `guild` for an immortal to set a leader or a membership, `member` for a leader to
invite and expel and for the invited player to accept or deny, and `noclan` for the ban on
joining pkill clans. `who` gained its `clan` and clan-name filters, and equipping an object now
enforces its clan, class, and alignment requirements by zapping the piece off and dropping it.
- The configuration verbs: `autolist`, `autoassist`, `autoexit`, `autogold`, `autoloot`,
`autosac`, `autosplit`, `autopeek`, `autostore`, `brief`, `compact`, `long`, `show`, `combine`,
`prompt`, and `noloot`, which were fifteen rows answering `That command is not available yet.`
The four auto flags the kill tail reads can now be set by a player, `autolist` reports them
with the corpse, summon, and follower lines, and `prompt` sets a custom prompt with the
source's fifty character cut and its `%c` reset.
- The offensive spells: `acid blast`, `lightning bolt`, `colour spray`, `flamestrike`,
`cause light`, `cause serious`, `cause critical`, `harm`, `dispel evil`, `dispel good`,
`earthquake`, `chain lightning`, `dispel magic`, and `cancellation`, which were the last spell
rows answering `That spell is not available yet.` `earthquake` is the first room-wide spell,
reaching every occupant the caster may legally hit, sparing the flying, and rattling the rest
of the area; `chain lightning` hops from victim to victim losing four levels a hop and grounds
out through the caster when nothing is left; and the two dispels share one ladder of thirty
affects, resolved into slots once instead of looked up by name on every cast.
- The affect spells: `calm`, `sleep`, `slow`, `weaken`, `stone skin`, `charm person`, `faerie fire`,
`frenzy`, `change sex`, and `heat metal`. `calm` weighs the whole room's fighting strength and stops
every bout it finds, `charm person` is the first spell that takes a follower, `slow` dispels a haste
instead of stacking with it, and `heat metal` is the first spell that can make a character drop what
it is wearing.
- The three elemental shields: `ice shield`, `fire shield`, and `shock shield`, plus the
reflection at the end of `one_hit`. Whoever lands a blow on a shielded character takes five to
fifteen of cold, ten to twenty of fire, or fifteen to twenty five of lightning in return, unless
they wear the same shield themselves. The shields live in `shielded_by` rather than in
`affected_by`, so the reflection reads them directly.
- The weapon procs: poison, vampiric, flaming, frost, and shocking, which fire at the end of
`one_hit`. Poison spends a weapon's own venom affect two levels a hit and announces when it runs
out, vampiric pays the attacker half the damage back and costs a point of alignment, and the
three elemental bits bring the cold, fire, and shock effects with them, which blind, chill, daze,
and burn the belongings of whoever is struck.
- The travel spells: `pass door`, `word of recall`, `teleport`, `summon`, `portal`, `nexus`, and
`locate object`, which are the first that find a character anywhere in the world and the first
that move one. `portal` and `nexus` raise real gate objects, and the `enter` command walks
through them, reads their charges and gate flags, brings charmed followers along, and lets a
spent gate fade. `word of recall` sends an evil caster to the dark temple and everybody else to
the temple, and `locate object` reports the outermost container an object sits in.
- The clerical tail: `continual light`, `control weather`, `create food`, `create rose`,
`create spring`, `create water`, `know alignment`, `mass healing`, `restore mana`,
`ventriloquate`, `quest pill`, `farsight`, `protection voodoo`, `voodoo`, `ray of truth`,
`holy word`, `demonfire`, `energy drain`, and `recharge`. Five of them create an object from a
limbo prototype, `mass healing` reuses the ported heal and refresh, `holy word` judges a whole
room by faith, and `recharge` is the one spell whose failure destroys the item it was cast on.
Quest points are now a saved counter.
- `identify`, the last spell row with no routine. It prints the object's name, type, extra flags,
weight, value, and level, then a block chosen by item type: the four spell slots of a scroll,
potion, or pill, the charges and spell of a wand or staff, the liquid of a drink container, the
capacity, weight limit, and flags of a container or pit with its weight multiplier when it is
not the default, the type, damage, and flags of a weapon, and the four armour classes of a piece
of armour. The clan and class ownership lines follow, then the prototype's applies, which are
skipped for an enchanted object, then the instance's, which carry their remaining hours. The
display names it needs land with it: `ObjectNames` for item types and the liquid table, and the
extra, weapon, container, affect, immunity, resistance, vulnerability, and shield lists in
`FlagNames`. `ItemTypes` gained the boat, map, juke box, demon stone, and exit rows.
- The position verbs: `stand`, `rest`, `sit`, `sleep`, and `wake`, which were five rows answering
`That command is not available yet.` A character now moves between standing, sitting, resting,
and sleeping, and the piece of furniture they choose is remembered in `Character.On`, so the
regeneration rate the tick already reads has something to read. `FurnitureFlags` carries the
`STAND_*`, `SIT_*`, `REST_*`, and `SLEEP_*` bits, a piece accepts only the verbs and
prepositions it was built for, and a bench with a capacity of one refuses the second body.
`wake` with no argument is `stand`, and `wake <someone>` stands that character up.
- The door verbs: `open`, `close`, `lock`, and `unlock`, with the `find_door` and `has_key`
helpers behind them. A door can be named by direction or by keyword, opens and closes on both
sides at once, and needs the matching key to lock. Portals and containers are handled too, each
with its own key slot, and a door with no lock answers `It can't be locked.` rather than asking
for a key nought. `count_users` landed with them as `GameObject.CountUsers`.
- `Act` gained the `$d` token, which the door verbs use for the door's keywords.
- The object verbs: `put`, `take`, `eat`, `drink`, `quaff`, `fill`, and `pour`, which were seven
more rows answering `That command is not available yet.` `put` keeps the source's full refusal
order, including the two gem-pouch rules and the decay timer a non-takeable pit stamps on what
it holds; `take` is a second name for `get`, as the source's command table has it. `eat` and
`drink` are the first verbs outside the tick to move the four condition counters, so hunger and
thirst are finally something a player can do something about, and a pill or potion fires its
four spell slots through the item cast path. `fill` tops a container up from a fountain and
`pour` moves as much liquid as fits, either into another container or into whatever a named
character is holding.
- `Liquids`, the whole `liq_table` with its proof, fullness, thirst, hunger, and swallow-size
columns. `ObjectNames` delegates its name and colour lookups to it.
- `GameObject.TrueWeight`, the `get_true_weight` port, which reports a container's contents at
full weight where `TotalWeight` applies the pack's own discount.
- `pick`, which joins the door verbs: the lag from the `pick lock` skill charged before any
refusal, the guard scan that refuses while a mobile five levels above the picker is in the room,
the learned-percentage roll, and then the portal, container, and exit halves. An immortal skips
the closed, no-lock, and pickproof gates on a door, which is how a builder opens what a player
cannot.
- `read` and `examine`. `read` is `look` under another name, exactly as the source defines it.
`examine` is `look` plus the second pass that coin piles and containers earn: a pile says how
many coins it holds in one of five sentences, and a container, pit, or corpse also lists what
is inside it.
- The information verbs: `exits`, `scan`, `where`, `worth`, `spells`, and `socials`. `exits`
lists each open door with its destination, or answers `[Exits: north east]` for the player flag,
and an immortal also sees the room numbers; `scan` looks three rooms deep and names people at a
distance under farsight; `where` lists the visible players of the area or finds one by name;
`worth` reports the purse and what the next level costs; `spells` lists what the character has
learned with the mana each one takes, two to a line, with `n/a` for a spell learned ahead of
level; and `socials` prints the six-column index of every social the areas loaded.
- The stealth verbs: `hide`, `sneak`, `visible`, and `steal`. `hide` and `sneak` both drop
their own bit before they roll, so a failed attempt puts a hidden or muffled character back in
plain sight, and `sneak` runs through the affect list so the tick expires it like any other
affect. `visible` clears the hide and sneak bits, strips the invisibility, mass invisibility,
and sneak affects, and lifts the invisibility shield. `steal` takes coins or an object from
another character: the argument pair, the absent mark, and the `self` mark are refused first,
then the player-killing check, then the kill-stealing rule for a mark that is already fighting,
then the learned-percentage roll with its bonus for an awake mark and its penalty for a sleeping
one. A failure has the mark yell one of four insults and, for a mobile mark, swing back.
- The alias and preference verbs: `alias`, `unalias`, `prefix`, `title`, `description`,
`nosummon`, `notran`, `forget`, `remember`, and `outfit`. `alias` and `prefix` are the first
commands that change how the next line is read: a prefix is prepended to every command line and
an alias replaces its first word, once, before the command table sees it. `forget` now silences a
forgotten speaker's channel messages, `outfit` hands a new player the four school pieces, and the
four abbreviation rows (`alia`, `forge`, `remembe`, `prefi`) refuse themselves exactly as the
source does.
- The `colour` verb, which also answers to `color` and `ansi`. A bare `colour` toggles colour,
`colour list` prints the palette, a number sets the default foreground, and a channel word sets
one of twenty-two per-channel overrides. Those overrides are read by the ANSI transform and are
saved with the character.
- The emote family: `pmote`, `smote`, and `pose`, plus the builder toggles `mquest` and `mpoint`.
Both emotes replace an observer's name with `you`, including the `'s` and plural forms, so an
emote aimed at somebody reads as aimed at them. `pose` draws a class-flavoured line from a band no
higher than the character's level, from the whole 238 line `pose_table`.
- `disconnect`, the staff half of `close_socket`. A name saves the target and closes its session,
an argument the target does not have gets the source's descriptor line, and a bare number closes a
raw connection by its session number, which only the highest trust may do and only they are told.
Two traps come with it: a victim holding `PLR_KEY` closes the speaker instead, silently, and a
max-level victim is invisible to anyone below that rank.
- `IConnectionDirectory.Disconnect` and `SessionDirectory` behind it, so a command can drop a
connection that has not reached a character yet, which `ICommandSink.CloseSession` cannot address.
- The twelve immortality toggles. `ghost`, `incognito`, and `invis` (which `wizinvis` shares)
hide an immortal at a trust they may name, and all three drop the pending reply while they are
hidden. `ghost` also needed `Character.GhostLevel`, now saved and honoured by the room lookup the
way `handler.c` tests it, so a cloaked immortal cannot be named inside a room. `holylight` and
`protect` round out the self toggles, and `nochannels`, `noemote`, `noshout`, `notell`,
`norestore`, and `notitle` are the penalty bits, each with the source's own refusal ladder and its
`WIZ_PENALTIES` announcement.
- `set`, the builder field editor, over the source's four routines. `set char` writes the five
permanent stats through `get_max_train`'s race ceiling, the class and race words, the three
currency tiers, the three vital maxima, the four condition gauges, practice, training, alignment,
quest points, security, and a mobile's level and group. `set skill` writes one percentage or all
of them. `set obj` writes the five item values with the per-type clamps, the level with its two
trust refusals, weight, cost, timer, and the clan and guild words. `set room` writes the sector.
- `Character.Security` and `CharacterSaveData.Security`, `ClassTable.Lookup` with the `paladin`
alias, `Levels.Creator`, and per-instance `GameObject.Clan` and `Class` so the clan and guild
words reach the code that reads them.
- `flag`, the builder's flag editor, over the `flag_type` tables. `flag char`, `flag mob`,
`flag obj`, and `flag room` reach the eleven character vectors, the three object vectors, and the
room vector; `+`, `-`, and `=` add, remove, and replace, and no marker toggles each named word.
A bare field prints the table it would edit, three names to a line, with the settable ones in blue
and the rest in red. Bits a builder may not set are preserved rather than cleared, which is what
keeps the editor from stripping something the game relies on.
- `FlagTables.TryMatch`, the prefix lookup over every entry that `do_flag` uses, and a
per-instance `GameObject.WearFlags` so `flag obj wear` reaches the wear, offhand, compare, and
float checks.
- The punishment ladder. `freeze` stops a player from acting at all, `twit` marks one and
backfires onto the speaker when the target is their equal or better, `pardon` lifts that mark, and
`slay` kills a mobile or a weaker player outright while `sla` demands the full spelling. Below
creator rank `slay` turns the sword around and kills the speaker instead, which is what the source
does. `wizslap` punts a player to a random room and leaves them weakened, `immkiss` cures and
refills them in the same room, `recover` pulls a stuck player back to their recall point,
`violate` walks into a room `goto` refuses, and `corner` transfers a player to the corner.
- `peace` and `allpeace`, which stop every fight in a room and clear `ACT_AGGRESSIVE` from its
mobiles, the second for every room the speaker can see a player in. `wecho` runs `allpeace` after
its three warnings, which was the half of `do_wecho` that had been waiting for the row.
- The five remaining readers of the ghost level. `scan`, both branches of `where`,
`look <character>`, `peek`, and the `who` tag now honour `Character.GhostLevel`, so a character
who steps into the mist cannot be scanned, located, looked at with a notice, peeked at with a
notice, or tagged by anyone below their level.
- `Character.TrueSex`, written by `set char sex` and by character creation, and read when an
`APPLY_SEX` affect is lifted and would otherwise leave the three sexes.
- The world manipulation verbs. `load` brings a mobile, an object, or a named voodoo doll into
  the world, `purge` sweeps a room or removes one character, `clone` copies an object down through
  its contents or copies a mobile, `restore` fills a character, a room, or everybody, `vnum`
  searches the prototypes, skills, and areas, `pack` hands over the survival kit, and `wipe` sets
  `COMM_WIPED` and drops the session.
- The staff transports. `transfer` and `teleport` are one row twice, moving a character to a named
  room or to the speaker's own room, or everybody visible at `CREATOR` and above. `poofin` and
  `poofout` store the two lines `goto` prints on the way out and the way in, and `gset` stores the
  room a bare `goto` falls back to.
- `Character.BamfIn`, `BamfOut`, and `GotoPoint` with their save fields, `Levels.Demi`,
  `HighImmortal`, `God`, `Deity`, and `Supreme` for the trust ladder the new rows read,
  `ObjectVnums.Voodoo`, and `SkillTable.SlotOf` over a regenerated slot column.
- `Visibility.Sees`, the level-only invisibility gate, which `goto`, `transfer`, and the
  punishment verbs had each been writing by hand.
- The player record verbs. `delete` and `reroll` stage a confirmation on the character, withdraw it
  on any argument, and confirm on a second bare word: `delete` announces to the staff, drops the
  session, and removes the stored row, while `reroll` marks the character with `PLR_REROLL` and
  resets the tier. `restring` has a trainer rewrite a carried object's short description for six
  quest points. `delet` and `rerol` exist only to demand the full spelling.
- The reroll half of the login sequence, which is what makes `PLR_REROLL` mean anything: a marked
  character is thrown away and rebuilt from a blank sheet that keeps only its name and credential,
  and the player chooses a race, sex, and a second-tier class before entering the world.
- `Character.Tier` with its save field, `Character.RerollTier`, the `ConfirmDelete` and
  `ConfirmReroll` staging flags, and `ICharacterRegistrar.ReplaceAsync` so a rerolled character
  overwrites its own row without touching the password.

### Changed

- `help` pages its entry instead of writing it in one go, which is what `do_help` has always done
  in the source. A session that is waiting for a password now gets no game prompt, so the masked
  prompt is the only thing on the line the player is answering.
- The ban list is stored in the `bans` table of the character database instead of `ban.txt`. The
  in-memory snapshot and the queued write are unchanged, only the medium is, and the schema is now
  at version 2. A server upgrading across this keeps its characters but must re-enter its bans,
  because nothing imports the old file.
- `global.json` now pins the `10.0.100` SDK floor with `rollForward: latestFeature` instead of
  exact `10.0.400`, so a machine without that feature band can still build. The version was
  bumped at HEAD to `10.0.400`, which no machine here has, so every `dotnet build` failed
  before compiling anything.
- `Fight` gained `IsSafeSpell`, the silent `is_safe_spell` port an area spell asks about every
occupant of a room. It decides the creatures a spell may not touch without telling anybody
why, so `earthquake` and `chain lightning` can consult it per victim.
- `change sex` draws its new sex once and steps to a neighbour when the draw matches the sex the
victim already has, rather than redrawing as the source does. The source's loop cannot end for a
generator that keeps answering the same value.
- `say` no longer assembles its two lines piecewise: `Act`'s new `$t`/`$T` slot speaks the
  line, and the same slot carries every channel message.
- The tick handler covers the whole of `char_update`, so it is named for it: `AffectHandler`
  became `CharUpdateHandler`, `CharUpdate.Tick` replaced `AffectPulse.Tick`, and
  `AffectPulse` keeps only the per-character affect steps that `CharUpdate` drives in the
  source's order.
- `CharUpdateHandler` became `TickHandler`, which runs `CharUpdate.Tick` and then
  `ObjUpdate.Tick`, so `char_update` and `obj_update` keep the source's ordering in one pass
  over the world.
- `MudWorld.Sunlight` is now the sun phase on `MudWorld.Weather` rather than a second
  writable copy, and the tick runs `weather_update` before `char_update` and `obj_update`.
  The world starts at six in the morning on the first day of the first year instead of
  seeding from the host clock, so a restart never moves the date or the sun phase.
- `AdvanceCommand` builds its gain line through `LevelUps.GainLine` instead of a private copy
  of the format, so the immortal path and the ordinary one cannot drift apart.
- `cast` now trains the spell through `SkillImprove` on both the lost-concentration roll and
  the completed cast, which `do_cast` has always done.
- The tick's plague, poison, and incapacitated branches are one `else if` chain again, as in
  the source, so a character carrying both ailments only suffers the plague.
- `CommandContext` carries a gameplay generator, defaulting to `Random.Shared`,
  because combat is the first verb family that rolls. `CommandTable` routes
  `kill`, `murder`, `murde`, `flee`, `wimpy`, `consider`, `cast`, `affects`, `give`,
  `split`, and `sacrifice` to their handlers instead of reporting them as unported.
- The table generator now reads the whole `skill_table` row: target, minimum mana,
  beats, `msg_off`, and `msg_obj` in addition to the columns it already had. The
  `cancellation` row lost a comma in the C source, so the parser concatenates adjacent
  string literals the way C does.
- `LevelUp.Apply` adds the `wis_app` practices and one training session per level,
  which is what `advance_level` does and what the gain message reports.
- The skill, number, and column formatting the verbs need now lives in one
  `VerbText` helper instead of a private copy inside each command, and the room
  trainer scan is `RoomSearch.HasMobileWithAct` rather than a helper on
  `PracticeCommand`. `SkillTable.FindSpell` takes the character instead of a
  learned-percentage callback, and `AttributeTables` owns both the `int_app` and
  `wis_app` columns.
- The pulse handlers take a `Random` in the constructor (`Random.Shared` in
  production) instead of reaching for a shared generator, so a handler that rolls
  one time in eight can be tested with a scripted sequence. `Area.Age` now starts
  at 15, matching `load_area`, which means the first area pulse populates the
  world instead of waiting out the age guard.
- `LoginFlow` is split into three partials: the password states, the creation
  states, and a new `LoginFlow.Play.cs` that owns entry, `check_playing`, and the
  takeover. One `ReturnToNamePrompt` helper now serves the rejected password, the
  abandoned creation, and the `N` answer to the takeover question. The flow also
  keeps the loaded document on the session while it asks the takeover question,
  and gives a newly created character the survival pack, the maps, and the
  `NEWBIE INFO` help before the first prompt.
- `CharacterSaveWorker`, `CharacterDeleteWorker`, and `BanSaveWorker` implement `IHostedService`
  instead of deriving from `BackgroundService`, because the base class's stop is a race rather
  than a wait: `StopAsync` can return before `ExecuteAsync` ends, and its start is deferred. Each
  worker now creates its loop with `Task.Run`, keeps the task, and awaits it after closing its
  queue. `HostOptions.ShutdownTimeout` is 30 seconds so a full queue has room to finish.
- `ServerOptions` is a singleton resolved from `IConfiguration` after the host is built, instead
  of being bound by `Program` on the line after `CreateBuilder`. Configuration sources a test
  host adds are merged during `Build`, so the eager copy silently ignored every override,
  including the ones the probe fixtures set.
- `CharacterSaveData.Version` is now read. `SaveDataMigrator` refuses a document from a newer
  build, returns a current one as it stands, and walks an older one through an ordered step table
  before `ApplyTo`. A refused document ends the login as `LoginOutcome.Incompatible`, which is a
  refusal with its own line and a 4003 close rather than the generic wrong-password answer, and
  the authenticator logs the stored and current versions with it.

### Fixed

- Backstab and circle dealt a fraction of their damage. `one_hit` never applied the backstab
  and circle multipliers the source applies after the victim's state, so both skills landed as
  an ordinary blow. The figure is now the source's: two plus a level divisor, and a dagger
  divisor when the weapon's class is two.
- A drunk victim shrugged off nothing. `damage` had lost the tenth that `damage_mock` still
  carries, so a drunk character took full damage while the mock reported the reduced figure.
- The shopkeeper's service lines named the wrong character. `$n utters the words` and both
  voodoo replies were written from the buyer's context, so the buyer was named as the priest;
  they now speak from the priest's, as the source's `act` calls do.
- The voodoo service always charged a fifth of the price and always said no doll was found,
  because nothing could name a player. It now marks every doll naming the buyer for decay,
  charges the full one platinum for it, and says the curses will soon be destroyed.
- `create_object`'s jukebox reset was missing. The source gives a new jukebox five minus ones,
  and without that a box reads as playing song zero from line zero, so it refuses every queue as
  full and never plays. `GameObject` now fills those slots for that item type.
- The special-procedure count was wrong in two places. The scan that produced it read
  every `.are` file in the reference directory rather than the 62 that `area.lst`
  lists, so the corpus names 532 mobiles and not 615. Every one of them resolves.
- `fire breath` had a `SpellSlots` entry from the start and no mapping in `Spells.Find`, so
  the dispatch refused it while the slot made it look ported. A dispatch diff over the whole
  table (109 declared, 109 dispatched) is what found it, and it is now the check that keeps
  the two lists in step.
- Adding a seventh `NoteKind` would have broken every walk over the enum, because a board
  kind doubles as an index into the six entry per-character read list. `NoteKinds.Boards`
  names the boards and the two persistence paths walk it instead.
- `randclan` is inert in ROT 1.4: all fifteen rows of `clan_table` have the altar as their
  entrance, so the portal shuffle can never run. The port keeps the line the verb prints and
  a test pins the table fact.
- Objects now carry their own extra descriptions, so a description written in game is not
  lost behind the prototype's list.
- `goto` printed the custom `poofin` and `poofout` lines through the room writer, so a stored
  line lost its `$n` and a reader who could not see the traveller still read it. The stored line
  now goes out through `$t`, which expands nothing, and the default mist lines go through `act`,
  which expands them and honours `can_see`.
- `wecho` had been running `allpeace` after its warnings but not the `do_restore "all"` half,
  which waited for the `restore` row. Both halves now run.
- Character creation offered only the first seven classes and never the second tier, because
  nothing carried a tier. It now follows `pcdata->tier`: an ordinary character picks from the
  first half of the table and a rerolled one from the second, with the matching refusal wording.
- `peek` gated its notice on the wrong field, comparing the target's trust against the looker's
invisibility level instead of their ghost level. An invisible immortal's peek went unannounced
while a ghost's did not.
- `look <character>` never told the target they were being looked at. The pair of lines
`show_char_to_char_1` opens with now lands, gated so a ghost's look goes unannounced.
- The `[Exits: ...]` line that `look` appends when a player has the auto-exit flag ended without
its line break, so the first object below it was printed on the same line.
- The `mob_hit` multi-attack ladder ended the whole round when a rung missed, so a mobile
  without second attack never reached the skill pick. A miss now ends the ladder only, which
  is what the source's nested blocks do.
- `practice` used a position test that treated a sleeping character as awake. It
  now uses `IS_AWAKE`, which is resting or better, so a sleeping character is told
  `In your dreams, or what?`.
- `practice` floored the learning gain at one percent, which the C source does not
  do; the gain is the source's unfloored `int_app[INT].learn / rating[class]`
  again, so a wasted session is possible exactly as it is upstream.
- `skills` wrote an extra break per level group instead of the single trailing
  break `do_skills` produces, leaving a stray indented blank line after a level.
- `Character.AddCarried` did not detach the object first, unlike
  `Room.AddObject` and `GameObject.AddContent`, so a picked-up object stayed in
  the room list as well as the inventory. Every move now unlinks before linking.
- The survival pack and its supplies were not stamped with the level `do_pack`
  sets on them, so the wear level check would have read the prototype instead.
- Extracting a worn object now unequips it first, through `Character.Unwear`, because
  `GameObject.Detach` unlinks it without freeing the slot. The source reaches the same call
  through `obj_from_char`, and without it a burned-out torch stayed in the light slot.
- `ItemTypes` had no `Portal` constant, so `ITEM_PORTAL` objects could not be named.
- The keeper's refusals went to the keeper instead of the customer: the twit, sight, and
  closed lines passed the mobile as the recipient of `SendToCharacter.WriteLine`. They now
  go through `Shop.KeeperSays`, which anchors the line on the keeper and addresses the
  player.
- `follow` could not name the speaker. `RoomSearch.FindCharacter` deliberately skips the
  searching character, so `follow <own name>` answered `They aren't here.` instead of stopping
  the follow; the command now matches the speaker's own keywords first, as `get_char_room`
  effectively does.
- `order` never refused `delete`, `mob`, or `reroll`. `ArgumentReader.Word` returns the word it
  reads and leaves the rest in its `out` parameter, so the second word has to be taken from the
  return value; the refusals were unreachable and the follower ran the command.
- `dirt`, `trip`, `gouge`, and `rescue` could not find the speaker by name, so their
  self-target refusals were unreachable: `dirt <own name>` answered `They aren't here.` instead
  of `Very funny.` The verbs that carry such a refusal now resolve the speaker before the room
  search, which is what the C's `get_char_room` does.
- Clan membership was lost on every relog. The save document had no column for `Clan`, so a
  character set by `guild` came back clanless; `Clan`, `Clead`, and `Invited` are now persisted.
- Equipping did not enforce an object's clan, class, or alignment requirement, so a clan relic
  could be worn by anybody. `Character.CanUse` is the `equip_char` check, and the wear verb zaps
  the piece off and drops it.
- `who` refused a clan word as an invalid race or class. The bare word `clan` now lists clan
  members and a clan name restricts the list to that clan.
- A death buried `ITEM_INVENTORY` stock and put floating objects into the corpse. The stock is
  now destroyed, an object in the float slot falls to the floor, and a floating one that also
  carries `ITEM_ROT_DEATH` evaporates after scattering its contents.
- A body part cut from a poisonous body was edible and harmless. It now carries the poison,
  so eating it hurts.
- A looted object kept the wear slot it was worn in, because `make_corpse` left the field set
  the way the source does. It is cleared as the object leaves the body.
- Stopping the server abandoned the saves it had just queued. `CharacterSaver`,
  `CharacterDeleter`, and `BanStore` read their queue with the stopping token, so a halt that
  snapshotted every attached player could exit having written none of them; the worker's remark
  that a dropped snapshot is recoverable at the next save was true of every moment except that
  one. All three queues now expose `Complete()` and a token-free `ReadAllAsync()`, and each
  worker closes the queue and awaits its loop, so a stop writes everything that was already
  queued.
- A connection that dropped mid-session lost everything since the last autosave. The transport
  detached the character as soon as the socket went away, which ROT 1.4 never does, and queued
  no save, so a dead client's progress went with it and the objects it carried left the world
  unreferenced. The endpoint now snapshots the character before the detach, which is the order
  `quit` uses.
- A character document from a newer build loaded as though it were current, because nothing read
  the version it carried. A body this build does not understand is now refused whole, with the
  stored row untouched so the build that wrote it can still load it, and a body with no version
  is stepped forward from the oldest shape instead of being guessed at.

## [0.1.0] - 2026-10-25

Initial build of the engine, recorded in one release because no public version
has been cut yet: repository baseline, area ingestion, the domain model and
deterministic loop, the WebSocket transport, and the ordered command
dispatcher.

### Added

- `WhoCommand`, the `do_who` port: the immortal and mortal sections, the level
  badge, the race and class columns with the tier colouring, the `(Wizi)`,
  `(Incog)`, `[AFK]`, and `(TWIT)` flags, filters for two level bounds, a class, a
  race, and `immortals`, the visibility gate, and the footer that reports either
  the player count with the day's peak or the match count. `ClassTable.ShortNameOf`
  supplies the three-letter `who_name` column and `MudWorld.PeakPlayers` holds the
  peak. Clans, quests, the player-set who description, the ghost flag, the noon
  rollover, and the pager stay deferred.
- `ScoreCommand`, the `do_score` port: the title line, level and effective trust,
  race, sex, and class, the vitals, the five attributes at their current value,
  the three currency tiers, the experience line with the amount still needed, the
  position line, and all four armour ratings with the source's thresholds. Wiring
  it up means `score` and its abbreviations work.
- `TitleTable`: every class title for 111 levels and both sexes, generated from
  `const.c` with the upstream spellings preserved.
- `CharacterCreation.Finish`: the new-character bonuses from `nanny`, which give
  three points on the class prime attribute, one level of experience, full
  vitals, 25 practices, 23 training sessions, and the level-one title.
  `Experience.Grant` refreshes the title on every level.
- `RotMud.Core.Progression.Experience`: `Cost` (the `exp_per_level` port, in the
  source's integer order with the race and class multiplier applied last),
  `NextLevelThreshold`, and `Grant` (the `gain_exp` port, with the `LEVEL_HERO`
  refusal, the one-level experience floor, and the level loop that calls
  `LevelUp.Apply` once per level). Race rows gained their fourteen `class_mult`
  values, and `Character.CreationPoints` scales the cost and is persisted.
- Attributes: `Stats` with the five `STAT_*` indices, `Character.PermStats` and
  `Character.ModStats`, and `Character.GetCurrentStat`, the `get_curr_stat` port
  with its race ceiling, class-prime bonus, human bonus, floor of 3, and the 25
  cap that applies to mobiles and immortals.
- Race and class tables now carry the columns the attribute system needs: each of
  the nineteen playable races has its starting and maximum attributes, and each
  class has its prime attribute, `hp_min`, `hp_max`, and `fMana`.
- `RotMud.Core.Progression.LevelUp`: the `advance_level` vital formula as
  `Compute` and `Apply`, with the `con_app` and `wis_app` tables, the integer
  multiplier order, and the floors of 4 hit points, 4 mana, and 12 movement.
  Character creation copies `pc_race_table.stats` into the new character, and the
  save document carries both attribute vectors.
- Character creation: `LoginFlow` now runs the `nanny` states from
  `CON_GET_NEW_PASSWORD` to `CON_GET_ALIGNMENT`, so a new name picks a password,
  race, sex, class, and alignment before entering play. Prompts, refusals, the
  race and class listings, and the alignment values match the source. Both
  password steps hash and verify Argon2id on the thread pool, so only the PHC
  string is kept between states.
- `RaceTable`: the nineteen playable races in `race_table` order with their flag
  vectors, sizes, points, and body parts, plus `race_lookup` prefix matching.
- `CharacterRegistrar` and `LoginOutcome.NewCharacter`: an authenticator now
  reports a free name instead of registering it, and creation commits the
  document and credential in one `INSERT`.
- `AutosaveHandler`: snapshots every live player on `PULSE_TICK` (240 pulses,
  60 s) through the same save queue as `save` and `quit`.
- SQLite character persistence: `SqliteDatabase` (WAL, `synchronous = NORMAL`,
  `busy_timeout`, schema version 1, the documented `characters` table and
  indexes), `CharacterRepository` with `ValueTask` reads and writes, and
  `CharacterSaveData` in `RotMud.Core.Serialization` with a source-generated JSON
  context. A character now survives a restart, including level, currency, flags,
  vitals, prompt, and the room it stood in.
- `CharacterSaver` and `CharacterSaveWorker`: a save is snapshotted on the pulse
  thread and written by a background worker from a bounded drop-oldest queue, so
  disk latency never reaches the game loop.
- `SaveCommand`, the `do_save` port, and `ICommandSink.SaveCharacter` as the
  `save_char_obj` seam. `quit` now saves before it closes the connection.
- `Argon2idPasswordHasher` (16-byte salt, 64 MiB, 3 iterations, 2 lanes, PHC
  output) and `TokenComparer` over `CryptographicOperations.FixedTimeEquals`.
- `PersistentAuthenticator`: registers an unused name on first login, verifies
  Argon2id afterwards, and hydrates the stored document. `LoginFlow` now attaches
  the character itself, minting the id and resolving the saved room, so identity
  and world membership stay on the pulse thread.
- `/healthz` reports `storedCharacters` next to the live `characters` count.
- `SocialCheck`, the `check_social` port, and `#SOCIALS` parsing into
  `SocialData`, `AreaFile.Socials`, `Area.Socials`, and `MudWorld.Socials`. All
  244 shipped socials now load from `social.are`, and a word that misses the
  command table is tried as a social before the dispatcher answers `Huh?`, so
  `smile`, `wave`, and the rest work. The guards cover `COMM_NOEMOTE`, the
  position ladder with the `snore` exception, and `They aren't here.`. The mobile
  auto-reply stays deferred until the command context carries a gameplay RNG.
- `Act.Write`, the `act()` engine: the `$n`, `$N`, `$e`, `$E`, `$m`, `$M`, `$s`,
  `$S`, and `$$` tokens, the pronoun tables, the four targets, the
  `POS_RESTING` floor, and the `" <@@@> "` marker for an unknown token. Each
  message stages into a stack buffer per recipient, so the engine allocates
  nothing and each recipient receives one send. `RoomSearch.FindCharacter` is the
  shared room lookup that `look` and the social fallback both use.
- `SessionHeartbeatHandler`: `server.ping` every 30 seconds on the violence pulse
  phase, and a 4000 close for connections idle past 90 seconds, using the
  `WebConstants` timers that were previously declared but unused. Kestrel also
  sends protocol pings through `WebSocketOptions.KeepAliveInterval`.
- `QuitCommand`, the `do_quit` port: the fight and near-death refusals, the
  three Reality lines, the room announcement, and `ICommandSink.CloseSession`
  plus `PromptWriter.Commit` so the farewell reaches the client before the
  socket closes. The lag penalty and character save stay deferred.
- `RotMud.Core.Domain.Directions`: the shared `dir_name` table, so movement and
  `look <direction>` stop carrying private copies of the direction words.
  Movement announces departures (suppressed by `AFF_SNEAK`) and arrivals through
  `Act`, so other players see the mover.
- `THIRD-PARTY-NOTICES.md` and an expanded `LICENSE`: RotMud is a derivative of
  RoT 1.4, ROM 2.4, Merc Diku Mud, and DikuMud, so the four upstream licence
  texts now travel with the repository, MIT is scoped to the original C# code,
  and each upstream obligation is mapped to where it is met.
- `HelpCommand` and `CreditsCommand`, the `do_help` and `do_credits` ports. Help
  entries are now loaded from `#HELPS` into `HelpData`, `AreaFile.Helps`,
  `Area.Helps`, and `MudWorld.Helps`, so `help` and `credits` work instead of
  reporting an unimplemented command.
- `content/licensing.are`: the `merc`, `rom`, and `rot` help entries required by
  the upstream licences, since the shipped corpus only carries `diku`.
- `LicensingComplianceTests` and `HelpCommandTests`: the banner credits, the
  overlay entries, the shipped `diku` text, and the help lookup rules.
- `RotMud.Commands.Interp`: the ordered command dispatcher. `CommandTable` ports
  all 306 active `cmd_table` rows in source order and resolves words through a
  precomputed first-character bucket index; `Interpreter` covers the tilde
  smash, whitespace trim, `AFF_HIDE` clear, frozen refusal, trust and tier
  gates, the position refusal table, and the handler hand-off; `TrustResolver`
  is the `get_trust` port (`ROADMAP` milestones 4.1 and 4.2).
- `RotMud.Commands.Lookup`: `ArgumentReader` (`one_argument`, `number_argument`),
  `KeywordResolver` (`is_name`, `is_exact_name`), and `Visibility` (`can_see`,
  `can_see_room`, `room_is_dark`, `room_is_private`), all over spans with no
  allocation (`ROADMAP` milestone 4.4).
- `ICommandSink` and `SendToCharacter`: the `send_to_char` seam and the single
  funnel verbs use. `SessionCommandSink` implements it over `PromptWriter`, so
  `PLR_COLOUR`, `ch->color`, and the brace-token transform stay with the writer
  that owns the connection buffer (`ROADMAP` milestone 4.3).
- `LookCommand`, `MovementCommands`, and `SayCommand`: a working `look` (room,
  exits, contents, occupants, directions, characters), the six movement verbs
  with the `move_char` player checks and travel cost, and `say` with the room
  echo (`ROADMAP` milestone 4.5).
- `GameCommandExecutor`: the server adapter that runs the interpreter for a
  session, and `SessionRegistry` gained `BindCharacter`, `UnbindCharacter`, and
  `TryGetByCharacter` so output can find a recipient's connection.
- `Sectors` and `ClassTable` in `RotMud.Core.Domain`: sector types with the
  `movement_loss` table, and the class name plus guild-vnum half of
  `class_table`. `Room.Light`, `MudWorld.Sunlight`, and `Character.InvisLevel`
  and `IncogLevel` support darkness, private-room, and visibility checks.
- `CommandTableOrderingTests`, `InterpreterTests`, `KeywordResolverTests`,
  `TrustResolverTests`, `SendToCharacterTests`, `LookCommandTests`,
  `MovementCommandTests`, and `SayCommandTests`, plus three
  `WebSocketTransportTests` probes for `say`, an unimplemented verb, and an
  unknown word.
- `CommandLookupBenchmarks`: the bucket index against a linear scan over the
  full table.
- `MapRotMudWebSocket`: the `/ws` endpoint, with the `Origin` allowlist that
  rejects with 4003, an 8 KiB frame cap, a 64-line frame cap, NUL and invalid
  UTF-8 rejection, and strict binary control message parsing (`ROADMAP`
  milestone 3.1).
- `TextFrameLineReader`: span-based splitting on `\n`, `\r`, and `\r\n` with
  consecutive terminators consumed as one break, NUL detection, and the 64-line
  limit.
- `ConnectionState` and `ConnectionStates`: all 16 `CON_*` states with ROT
  numeric values, kebab-case wire names, and the password-state predicate.
- `DescriptorData`, `SessionRegistry`, and `ClientInfo`: the `DESCRIPTOR_DATA`
  equivalent, holding the inbound mailbox, the bounded outbound queue, the login
  state, the client's declared terminal, and the pulse-thread staging buffer.
- `LoginFlow`, `ILoginAuthenticator`, `LoginOptions`, `DevelopmentAuthenticator`,
  and `RejectingAuthenticator`: the `nanny` subset that reaches
  `CON_PLAYING` through a banner, a name prompt, and a masked password prompt,
  with a transient-character development authenticator standing in for Phase 6
  (`ROADMAP` milestone 3.2).
- `DescriptorRouter` and `ICommandExecutor`: the dispatch seam between the pulse
  loop and whatever executes a line.
- `OutboundBuffer` and `PooledBufferWriter`: a multi-writer outbound queue with a
  1 MiB backlog cap that closes a slow consumer with 4002, and a pool-backed
  `IBufferWriter<byte>` for building payloads without allocating
  (`ROADMAP` milestone 3.3).
- `PromptWriter`: the `bust_a_prompt` and `write_to_buffer` port, covering the
  `comm` gating, the battle health meters, the compact newline, the prefix, the
  leading break, `\n\r` to `\r\n` normalization, and the rule that a prompt never
  ends with a newline.
- `RotMud.IO.Ansi` (`AnsiParser`, `AnsiPalette`, `AnsiColorState`,
  `AnsiChannelPalette`): the one-pass brace token transform to UTF-8 SGR for the
  base, bright, control, and 22 channel tables, with `{{`, unknown-token reset,
  colour-off passthrough, and per-channel overrides. Pulled forward from
  milestone 4.3 (`ROADMAP` milestone 3.5).
- `PulseLoopService`, `ServerOptions`, a `wwwroot` placeholder page, and
  `GET /healthz`: host wiring for the pulse loop, configuration binding,
  synchronous fail-fast area boot behind a `RotMud:AreasEnabled` switch, static
  files, and a health endpoint (`ROADMAP` milestone 3.4).
- `RotMudServerFactory` and `WebSocketTransportTests`: in-memory integration
  probes over `Microsoft.AspNetCore.Mvc.Testing` and `WebSocketClient` covering
  upgrade, password masking, `look`, one command per pulse, overlong lines,
  invalid UTF-8, malformed control JSON, the line cap, protocol version
  mismatch, and origin rejection (`ROADMAP` milestone 3.6).
- Unit suites for the new codecs: `AnsiParserTests`, `ControlMessageReaderTests`,
  `OutboundBufferTests`, `PromptWriterTests`, `SessionRegistryTests`,
  `ConnectionStateTests`, and `TextFrameLineReaderTests`.
- `Character` carries `Comm`, `Prompt`, `Prefix`, `Experience`, and `Color`,
  mirroring `char_data` fields the prompt path needs.
- `Levels`: the `MAX_LEVEL`, `LEVEL_HERO`, and `LEVEL_IMMORTAL` constants from
  `merc.h`.
- `WorldAssembler` and `AreaCorpusLoader`: `area.lst` driven boot that builds a
  live world, resolves exits with the `fix_exits` rule, attaches resets whose
  rooms live in another file, and flags rooms with no usable exit as
  `ROOM_NO_MOB` (`ROADMAP` milestone 2.4).
- `LegacyObjectConverter`: port of `convert_objects` and `convert_object`,
  including the reset-program level derivation, shopkeeper item-type floors,
  and the weapon, armour, wand, and money value rewrites (`ROADMAP` milestone
  2.4).
- `MudWorld`: vnum indexes for rooms and prototypes, ordered area and entity
  lists, a bounded `ConcurrentQueue<Action>` drained each pulse, and the
  follower scan that replaces the missing `follower` pointer (`ROADMAP`
  milestone 2.4).
- `MudWorldLookupBenchmarks`: hit and miss costs for the room, mobile, and
  object indexes plus the area range scan.
- Runtime entity graph: `Character`, `Room`, `Exit`, `GameObject`, and `Area`
  hold the mutable cyclic links and leave the Phase 1 records as immutable
  prototypes, with `FromPrototype` factories for mobile and object instances
  (`ROADMAP` milestone 2.3).
- `PulseScheduler`, `PulseDue`, `PulsePhase`, and `PulseConstants`: the
  `update_handler` counters and the 12, 16, 24, 240, and 480 pulse periods from
  `merc.h` (`ROADMAP` milestone 2.5).
- `Vitals`: signed 16-bit hit, mana, and move pairs plus the stun round
  counter, with clamping helpers that match `UMIN(gain, max - current)`
  (`ROADMAP` milestone 2.2).
- `Currency`: three-tier platinum, gold, and silver purse with
  `TotalSilver`, `Normalize`, `Add`, `Subtract`, `TrySpend`, and the
  `get_carry_weight` contribution (`ROADMAP` milestone 2.1).
- `GameLoop`, `IPulseHandler`, `ConnectionChannel`, and `CommandInput`: the
  deterministic 250 ms pulse loop, the per-connection bounded mailbox that
  yields one command per pulse, and the `read_from_buffer` input rules
  (`ROADMAP` milestones 2.6 and 2.7).
- Tests for every Phase 2 milestone: `CurrencyTests`, `VitalsTests`,
  `PulseSchedulerTests`, `EntityGraphTests`, `MudWorldTests`,
  `LegacyObjectConverterTests`, `WorldAssemblerTests`, `ConnectionChannelTests`,
  `CommandInputTests`, and `GameLoopTests`.
- `AreaLookupsTests`: direct checks for the C lookup table order and the
  fallback values used for unknown names.
- `AreaLoaderFullCorpusTests`: loads every file in `ROT1_4Src/area/area.lst`
  in order, verifies all 62 files parse, recognizes the helper files, checks
  that each area file has rooms, and asserts aggregate counts are nonzero for
  mobiles, objects, rooms, resets, shops, and specials (`ROADMAP` milestone
  1.7).
- `AreaFlavor`, `AreaFile.Flavor`, and `Rom24Normalizer`: legacy ROM 2.4
  areas are detected from the `#AREA` format string, sanctuary moves to
  `shielded_by`, and unused `affected_by` bits are cleared (`ROADMAP`
  milestone 1.6).
- `Rom24NormalizerTests`: flavor detection, sanctuary and gap-bit
  normalization, ROT pass-through, and loader integration.
- `src/RotMud.IO/Area/` area ingestion: `AreaLoader` dispatches every ROT 1.4
  section, `AreaFile` carries the parsed result, and `AreaLookups` ports the
  word-to-number tables from `const.c`, `tables.c`, `clans.c`, and
  `handler.c` (`ROADMAP` milestone 1.5).
- `AreaLoaderTests`: corpus checks for `limbo.are`, `shire.are`, and
  `chapel.are`, plus synthetic legacy headers, `#MOBOLD`/`#OBJOLD` records,
  reset ordering, door resets, and MobProg bindings.
- `AreaSpanLexer.PushBack` and `ReadLineSpan` for one-character lookahead and
  line-oriented sections.
- `global.json` pinning SDK `10.0.302` with `rollForward: latestFeature`.
- `benchmarks/RotMud.Benchmarks`, a BenchmarkDotNet 0.15.8 harness registered in
  `RotMud.slnx`, with `WordScanBenchmarks` (`AreaSpanLexer.ReadWordSpan` against
  `string.Split`) and `TildeStringBenchmarks` (multi-line `ReadTildeString`).
- `src/RotMud.IO/Lexing/AreaSpanLexer.cs` and `AreaFormatException`: a
  zero-allocation span cursor mirroring `fread_letter`, `fread_number`,
  `fread_flag`, `fread_word`, `fread_string`, and `fread_to_eol`, reporting line
  and column on malformed input (`ROADMAP` milestone 1.1).
- `AreaSpanLexerTests`: behavior tests for CRLF rewriting, quoted words, `|`
  chains, two's complement flag negation, and allocation assertions.
- `src/RotMud.Core/Dice/DiceRoll.cs` and `DiceRollParser`: an immutable
  `NdS+B` expression with `Minimum`, `Maximum`, and `Roll`, plus a
  zero-allocation span parser. Degenerate `dice( n, 0 )` and `dice( n, 1 )`
  cases match `db.c`, and gameplay rolls use `Random.Shared` (`ROADMAP`
  milestone 1.2).
- `DiceRollParserTests` and `DiceRollRollTests`: notation parsing, malformed
  input, `Int32` bounds, allocation assertions, and seeded roll invariants.
- `DiceRollBenchmarks`: notation parsing and light and heavy rolls, with the
  parse path reporting 0 B allocated.
- `src/RotMud.Core/Flags/`: fifteen `[Flags] enum : ulong` vectors covering
  mobile and player act bits, affects, shields, wear, rooms, object extras,
  offenses, immunities, resistances, vulnerabilities, forms, parts,
  communication, and wiznet. Each vector has a `None` member and explicit bit
  values from `merc.h` (`ROADMAP` milestone 1.3).
- `FlagParser`: zero-allocation parsing of `A` to `z` letter tokens, decimal
  digits, `|` chains, and `-` negation with `fread_flag` semantics.
- `FlagParserTests` and `FlagVectorTests`: parsing behavior, allocation
  assertions, single-bit structural checks, letter round trips, and spot checks
  against the C header.
- `src/RotMud.Core/Domain/`: area prototype records for headers, mobiles,
  objects, rooms, doors, resets, shops, MobProgs, extra descriptions, and
  affects. They mirror the `merc.h` field layout and reuse `DiceRoll` and the
  flag vectors (`ROADMAP` milestone 1.4).
- `ExitFlags`, plus `MobProgTrigger`, `MobProgBinding`, and `AffectWhere` for
  door state, MobProg triggers, resolved program bindings, and affect targets.
- `AreaRecordTests`: fixed slot counts, loader defaults, and trigger and affect
  discriminants.
- VS Code task set in `.vscode/tasks.json`: `rotmud: build`, `rotmud: test`,
  `rotmud: verify`, `rotmud: run`, `rotmud: benchmark`, and
  `rotmud: benchmark (smoke)` (a single dry job).
- `.vscode/launch.json` with a `RotMud: Server (open browser)` configuration that
  opens the app URL once Kestrel reports it is listening.
- Reference documentation under `docs/`:
  - `docs/architecture/overview.md`: transport, pulse loop, and threading model.
  - `docs/formats/area-file-spec.md`: `.are` grammar and ROM 2.4 normalization.
  - `docs/formats/bitvectors-and-flags.md`: letter tokens to 64-bit masks.
  - `docs/scripting/mobprogs-and-roslyn.md`: MobProg grammar and CIL pipeline.
  - `docs/scripting/repl-guide.md`: admin REPL operator guide.
  - `docs/persistence/schema.md`: SQLite WAL, JSON document, migration, Argon2id.
  - `docs/protocol/websocket.md`: framing, control messages, login states,
    password masking, heartbeat, and close codes.
  - `docs/systems/engine-mechanics.md`: vitals, stun, combat, regeneration,
    currency, entity graph, and area resets.
  - `docs/reference/commands.md`: command table order, prefix matching, and
    position, level, and tier gating.
  - `docs/reference/ansi-and-prompt.md`: brace tokens, SGR mappings, channel
    overrides, and prompt tokens.
  - `docs/architecture/security.md`: authentication, authorization, transport,
    input handling, audit, and a feature security checklist.
  - `docs/operations/runbook.md`: build, ports, configuration, startup,
    shutdown, health checks, backup and restore, and incident procedures.
  - `docs/development/testing.md`: test layers, determinism, corpus tests,
    security tests, and benchmark methodology.
  - `docs/client/web-terminal.md`: xterm.js rendering, input, masking, resize,
    reconnect, and close-code handling.
  - `docs/scripting/olc.md`: area, room, object, mobile, and program editors,
    builder gating, save validation, and reload.
  - `docs/systems/progression.md`: class and race tables, experience cost,
    level gain, and skill storage.
  - `docs/GLOSSARY.md`: shared project vocabulary.
- Solution scaffold (`RotMud.slnx`) with six projects targeting .NET 10:
  `RotMud.Core`, `RotMud.IO`, `RotMud.Commands`, `RotMud.Scripting`,
  `RotMud.Server`, and `RotMud.Tests`.
- xUnit test project targeting `net10.0`.
- Roslyn packages (`Microsoft.CodeAnalysis.CSharp` and
  `Microsoft.CodeAnalysis.CSharp.Scripting` 5.9.0) referenced by
  `RotMud.Scripting`.
- `Directory.Build.props` with common build properties and version 0.1.0.
- MIT `LICENSE` (Copyright 2026 Justin Greisiger Frost).
- `README.md` with a project overview, document links, design principles, and
  build commands.
- `.gitignore` covering build output, IDE state, test results, SQLite files, and
  ROT runtime directories.
- `CONTRIBUTING.md` documenting the engineering invariants and Git conventions.
- `ROADMAP.md` implementation plan and living changelog tracker.
- Path-scoped Copilot instruction files under `.github/instructions/` for Core,
  IO, Commands, Scripting, Server, Tests, and docs.

### Changed

- The login banner now names the DikuMud authors and states that the game is
  based on RoT 1.4 and ROM 2.4, as both licences require, and points players at
  `credits`. Do not trim it when rebranding.
- `README.md`, `docs/operations/runbook.md`, and `CONTRIBUTING.md` document the
  licence obligations: keep `ROT1_4Src/` unmodified, keep the four help entries
  and the banner credits intact, take no payment, stay reachable publicly, and
  notify the DikuMud creators and the ROM author before opening a game.
- `.github/copilot-instructions.md` gained a licensing contract section and
  `docs/README.md` indexes the notices, so future changes cannot quietly stub
  `credits` or edit the four licence help entries.
- `help` output is not paged. The command writes the whole entry in one frame
  instead of waiting for RETURN, because the browser terminal keeps scrollback
  and the descriptor has no modal input state yet. Recorded in the command
  reference.
- Player input runs through the ordered dispatcher. A known command whose
  handler is not ported answers `That command is not available yet.`, which is a
  deliberate deviation from the C engine, where every row carries a function
  pointer.
- `LoginFlow` ends a successful login with `look auto` through the executor
  rather than calling a renderer directly, and `SessionRegistry` unbinds the
  character index during teardown.
- The command reference documents the shipped table, the bucket index, the
  sink funnel, and the deliberate deviations, and replaces the planning-era
  abbreviation notes with the verified ones (`go` resolves to `goto`, `no` to
  `north`, `q` to `qgossip`, and so on).
- Documentation matches the implemented input path: the protocol, security,
  client, and command references use the 254-character line cap, say the server
  rejects an overlong line instead of truncating it, and describe the blank-line
  and `!` repeat rules. The architecture overview gained a boot sequence section,
  and the testing reference and README status were refreshed.
- `Character.FromPrototype` copies the mobile fields that `create_mobile` copies:
  damage dice, damage roll from the damage bonus, armour slots, offense,
  immunity, resistance, and vulnerability flags, form, parts, size, material,
  group, and default position. A prototype damage type of 0 now rolls slash,
  pound, or pierce, and sex 3 rolls a fixed sex.
- `Character.StartFighting` refuses a second opponent, takes the fighting
  position, and clears stun; `StopFighting` restores the default position. New
  `Positions` constants cover the `POS_*` table.
- Corrected the pulse constants to match `merc.h`: `PULSE_TICK` is 240 pulses
  (60 s), not 120, and `PULSE_AREA` is 480 while `PULSE_MUSIC` is 24. The
  ROADMAP milestone and the Server instruction file were corrected with it.
- Moved the currency type into the `RotMud.Core.Money` namespace. A
  `RotMud.Core.Currency` namespace would shadow the `Currency` type name inside
  every `RotMud.Core` file.
- `Vitals` stores signed `short` values, matching `sh_int` on the Linux build,
  so hit points can go negative before `update_pos` resolves the strike.
- `LegacyObjectConverter` resets the current mobile per room instead of
  carrying it across rooms as the C function does. Documented as a deliberate
  divergence.
- The test project references `RotMud.Server` so the pulse loop and mailbox can
  be tested through `Step()` instead of a wall clock.
- `AreaSpanLexer.ReadNumber` and `ReadFlag` use bounded loops for `|`
  chains instead of recursion, so malformed long chains cannot grow the stack.
- `RotMud.IO` grants `InternalsVisibleTo` to `RotMud.Tests` so the area lookup
  tables can be asserted directly.
- Clarified that legacy `#OBJOLD` loading stops at the pre-conversion record.
  `convert_objects` level derivation and `convert_object` rewrites are tracked
  with Phase 2.4 world assembly.
- Legacy `#AREA` headers retain the format string long enough to distinguish
  ROM 2.4 from ROT 1.4. The detected flavor is stored on `AreaFile.Flavor`.
- ROM 2.4 normalization leaves stun to the runtime character: area records
  carry no stun column, and `Vitals.Stun` starts at 0 in Phase 2.2.
- MobProg bindings are stored in execution order, so the last `M` block in a
  mobile record runs first, matching the C prepend in `db2.c`.
- The area loader normalizes legacy `#AREA`, `#MOBOLD`, and `#OBJOLD` records
  at load time, including AC interpolation, wealth division, the two-handed
  weapon bit, slot translation, and lower/upper casing of old descriptions.
- Documented `ExitFlags` (doors) and the `MobProgTrigger` mapping in the flag
  reference, and renumbered the following sections.
- Reworked `FlagParser` pipe handling into a bounded loop that tracks the
  running sign, so long chains cannot exhaust the stack. Parsing results are
  unchanged.
- `AreaSpanLexer.ReadFlag` uses the shared `FlagParser.LetterBit` mapping
  instead of a private copy.
- Simplified `DiceRoll` and `DiceRollParser`: one shared maximum formula, a
  switch expression for the degenerate roll cases, a single invariant format
  string for `ToString`, and a single bonus-parsing path. Parsing and rolling
  behavior is unchanged; only the `FormatException` message text differs.
- Reworked `WordScanBenchmarks` to compare `AreaSpanLexer.ReadWordSpan` against
  `string.Split`, and added `TildeStringBenchmarks` for the multi-line
  `ReadTildeString` path.
- Polished the `docs/` reference set: consistent status labels, mobile and
  MobProg terminology, related-document sections, a status legend, reading
  paths, and a C source map in `docs/README.md`.
- Expanded the flag reference with extra, offense, immunity, resistance,
  vulnerability, form, part, communication, and wiznet vectors.
- Updated `.github/copilot-instructions.md` with a living-documentation
  maintenance directive for `ROADMAP.md` and `CHANGELOG.md`.
- Corrected the ROT 1.4 invariants in `.github/copilot-instructions.md` to match
  `ROT1_4Src/`: 3 vitals plus a stun counter, 3-tier currency, `SHD_*` shield
  bits, corrected ANSI tokens, and legacy `AFF_SANCTUARY` at `1 << 7`.
- Updated the `.github/copilot-instructions.md` title and introduction to
  reference .NET 10 instead of .NET 8/9.
- Added a Source Fidelity Contract to `.github/copilot-instructions.md` and
  corrected the prefix-match direction, the `eval` level gate, dice notation,
  and the C source path.
- Folded the remaining ROT 1.4 fidelity details into
  `.github/copilot-instructions.md`: area records, vitals, currency, and stun
  tick rules, and the prompt and ANSI extras.

### Fixed

- The descriptor is now disposed on the pulse thread after the connection is
  removed, not on the socket thread, so a flush or dispatch can no longer observe
  a staging buffer that was already returned to the pool. `RequestClose` is a
  no-op after disposal and `Lifetime` returns a token captured at construction.
- A disconnected player is detached from the room and from
  `MudWorld.Characters`, and a character produced by an authentication that
  finishes after the connection ended is dropped instead of left orphaned.
- `OutboundBuffer.Dispose` drains queued payloads back to `ArrayPool`, so a
  slow-consumer close no longer strands rented buffers.
- The password buffer is cleared and returned when the authenticator throws, not
  only on the success path.
- Each receive fragment is capped at the remaining bytes of the 8 KiB frame
  limit, so an oversized frame closes with 1008 instead of overflowing the decode
  buffer.
- A full inbound mailbox now closes the connection with 1008 rather than
  silently dropping input, and the 45-repeat cutoff announces
  `*** I WARNED YOU!!! ***` before `quit`, matching `read_from_buffer`.
- Transport notices get a leading line break so they do not overwrite the prompt
  that is already on screen.
- A name longer than 12 characters is rejected with `Illegal name, try another.`
  instead of being silently truncated, and the first letter is capitalised the
  way `nanny` does.
- `AllowedOrigins` binds the documented `RotMud:Web:AllowedOrigins` key; the
  earlier flat key was never read.
- The default prompt is `<%hhp %mm %vmv> `, not a `sprintf` format string, so
  token expansion produces `<100hp 100m 100mv> ` and the prefix appears once.
- `PromptWriter` terminates every line of game text, so `Welcome, X.` and the
  room name no longer run together in the same frame.
- `docs/architecture/overview.md` describes drop-and-count backpressure for a
  full inbound queue, which is what `ConnectionChannel.TryWrite` does.
- `docs/reference/ansi-and-prompt.md` records that `%s` in the default prompt
  literal is `ch->prefix`; silver is `%s` only in a player-configured prompt.
- `.github/copilot-instructions.md` records `PULSE_TICK = 240`, matching
  `merc.h`, the server instructions, and `PulseConstants`.
- Legacy weapon conversion clamps the dice count to at least one; the C
  version divides by zero when a deeply negative level yields no dice.
- `AreaLoader` keeps resets that target rooms in another area file on
  `AreaFile.OrphanResets` and `AreaFile.OrphanDoorResets` instead of dropping
  them; the world assembler joins them once every room exists.
- The legacy object converter reads the container's already-updated level for
  `P` resets and applies shop floors as a `UMAX` floor rather than an `UMIN`
  clamp.
- Door resets (`D`) now reject door numbers outside the six standard
  directions, matching the `MAX_DIR - 1` bound in `load_resets`.
- Door resets (`D`) now only change the door state; they are no longer added
  to the room reset list, matching `load_resets`.
- `AreaSpanLexer.ReadLineSpan` consumes the first character before slicing,
  so a pushed-back character and blank-line skipping no longer truncate the
  line.
- Corrected the `ShopData` profit comments: `profit_buy` applies when a player
  buys from the shop and `profit_sell` when a player sells to it, matching
  `get_cost`.
- Corrected the flag reference: negation sign-extends, so a 64-bit `-AB` is
  `0UL - 3UL`, not `~3UL`, and `|` chains add rather than OR (`A|A` is 2).
- `AreaSpanLexer.ReadNumber` applies the sign to the leading term before adding
  `|` chained values, matching `fread_number` in `db.c` (`-1|2` is `1`).
- Corrected MobProg documentation against `mob_prog.c`: `mobexists` and
  `objexists` match names only, `exists` and `class` are accepted keywords that
  are not implemented, `$r`/`$R` pick player characters, and `grpsize` counts
  visible group members excluding the subject.
- Documented `#SOCIALS` records, `#SPECIALS` comments, the `#HELPS` terminator,
  and the `fix_exits` `ROOM_NO_MOB` fixup.
- Clarified the damage clamp conditions in the engine mechanics reference.
