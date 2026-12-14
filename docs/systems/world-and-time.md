# World, Time, and Resets

**Status:** Reference. The shape of the world graph, the game clock and the
weather, the per-player clock, the tick order, area resets, mobile movement,
special procedures, and the music phase. Values come from
`rot14-src/src/update.c`, `db.c`, `special.c`, and `act_move.c`, and were checked
against the port on 2026-11-04.

## The entity graph

The world is a cyclic object graph, not a tree:

- `Character.Fighting` and `Victim.Fighting` point at each other.
- `Character.InRoom` and `Room.People` point at each other.
- `Character.Master` points at the character being followed, and `Character.Leader` at the
  group leader, which is why both sides of a party have to be walked as a whole.
- `Object.CarriedBy` or `Object.InRoom` and the owner's content list point at
  each other.
- `Affect` lists hang off characters and objects.

C# collects these cycles. The port does not need manual reference clearing, but it must never expose
the graph to two threads at once. Every mutation happens on the pulse loop; readers outside the loop
receive immutable snapshots.

Two layers sit inside that graph. A **prototype** is the `#MOBILES` or `#OBJECTS` record read from
an area file: a class definition, shared and never edited. A **live entity** is one instance of it
standing in a room, with its own vitals, inventory, and affects. An area reset copies a prototype
onto a fresh instance. If you are tempted to store per-mob state on the prototype, the answer is an
instance field. [ARCHITECTURE.md](../../ARCHITECTURE.md#2-solution-layout-and-the-world-model) draws
the same relationship as an entity diagram.

## The clock and the weather

`weather_update` runs first in the tick's own work, so one real minute is one game hour. It advances
`WorldTime` and then walks the weather:

| Hour | Sun phase | Line |
| --- | --- | --- |
| 5 | daylight | `The day has begun.` |
| 6 | dawn | `The sun rises in the east.` |
| 19 | dusk | `The sun slowly disappears in the west.` |
| 20 | night | `The night has begun.` |

The sun phase is what `room_is_dark` reads, so an outdoor room becomes dark at dusk on its
own. A day is 24 hours, a month is 35 days, and a year is 17 months, which is a little under
four real hours from the first month of year zero to the next.

The barometer is a bounded random walk. Each hour it takes a step of `diff * dice(1, 4)` plus
and minus two `dice(2, 6)` rolls, clipped to plus or minus twelve, and the pressure is clipped
to 960 through 1040. `diff` is minus two above 1015 in the first nine months and above 985 in
the last eight, so the second half of the year is stormier. The sky follows thresholds:
cloudless clouds over below 1010 on a one in four chance per hour and always below 990, cloud
turns to rain below 990 on a chance and always below 970, rain turns to lightning below 970,
and everything clears again above 1030 or 1010 depending on the state.

Every line goes to awake players standing outdoors. A sleeping character, a character under a
roof (`ROOM_INDOORS`), and a mobile hear nothing, which is the source's `IS_OUTSIDE` and
`IS_AWAKE` pair.

The port starts at six in the morning on the first day of the first year rather than seeding
from the host clock, so a restart never changes the world's date or its sun phase. `time` and
`weather` report the clock and the sky, and a shopkeeper's opening and closing hours are read
off it.

## The player clock

The game clock is the world's, and the player clock is the host's. Three numbers make it up,
all of them on the character:

| Field | Meaning | Saved |
| --- | --- | --- |
| `Played` | whole seconds banked by earlier sessions | `Plyd` |
| `Logon` | host time at which this session began | no |
| `LastLevel` | played hours at the most recent level change | `LLev` |

Elapsed time is `Played + (now - Logon)`, and every reader recomputes it rather than storing
it, which is why a save never has to touch the in-memory totals. `Logon` is stamped when the
character is attached at login, the equivalent of `clear_char` setting it as the struct is
allocated. `Played` is only raised when the character file is written, so two saves in one
session write the same total twice instead of counting the gap twice.

`score` reports the age as `17 + elapsed / 72000`, so twenty hours of play is one year and a
character starts at seventeen. `stat` reports all four numbers, the age, the played hours, the
last level stamp, and the idle timer, on one line. `advance_level` and its quiet counterpart
both stamp `LastLevel` from the elapsed hours before they roll anything, so a level changes the
stamp as well as the vitals.

`APPLY_AGE` reads as though it should shift the age and does not: `affect_modify` is a bare
`break` for that location, and the port keeps the same no-op.

## The tick and the noon rollover

The tick is one pass of `update_handler` at 240 pulses, sixty seconds, and it runs in a fixed
order: the `TICK!` line to the staff who asked for `ticks`, then `weather_update`, `char_update`,
`obj_update`, and finally the chain drift. The staff line names nobody, so it reaches every
subscriber, including a staff member who is the only one online.

Separately from the game's own clock, `count` watches the **host** clock. ROT 1.4 keeps a file
static, `is_pm`, and every `count` sets or clears it; the one moment it is cleared after having
been set is the crossing back past noon, and that crossing is the only noon housekeeping the
server has:

1. The peak player counter resets to zero.
2. The stale notes go, through the ten day sweep described with the boards.
3. The clan hall gates are reshuffled.

Because it hangs off a player typing `count`, the rollover is a side effect of the report rather
than a scheduled job: a server nobody queries never rolls over, and a server that starts in the
afternoon misses that first day. Both are the source's behaviour. The housekeeping runs once per
crossing rather than once per call, so an afternoon of `count` calls does nothing at all.

## Area resets

`area_update` runs on the area phase (480 pulses, 120 s). Each area has an
`age` counter:

1. Increment `age`. Skip while `age < 3`.
2. Reset when `!empty && (playerCount == 0 || age >= 15)`, or when
   `age >= 31`.
3. After a reset, set `age` to a random value 0 to 3. The school area is set to
   13 and the clan area to 11, so they repop sooner.
4. An area with no players is marked `empty` after a reset.

At 120 s per area pulse, `age >= 15` is 30 minutes and `age >= 31` is 62
minutes. A reset is announced to the staff on the resets channel as
`<name> has just been reset.`, which nobody hears on the boot pass because no session
is attached yet.

## Applying the reset block

`AreaReset.ResetRoom` walks `room.Prototype.Resets` and keeps three pieces of
state the source keeps: `last` (the object most recently created), `lastMob`
(the mobile most recently created), and `level` (that mobile's level).

| Letter | Meaning | Notes |
| --- | --- | --- |
| `M` | Spawn a mobile | Global and per-room instance limits; a dark room gives the mobile infrared; a pet shop gives it `ACT_PET`; level is clamped one below hero |
| `O` | Spawn an object | Skipped while the area has a player or the room already holds that prototype; level is `min(fuzzy(level), 100)` and cost is zeroed |
| `P` | Fill a container | The container is found by scanning the world for the prototype; the flag limit of `-1` means 999 and any value above 50 means 6 |
| `G` | Give to the last mobile | Needs `last` and `lastMob`; the object lands in the mobile's inventory |
| `E` | Equip the last mobile | Same conditions, then `Wear` puts the object in the reset's wear slot |
| `D` | Set a door state | Parsed and applied when doors become mutable; currently a no-op |
| `R` | Shuffle up to four doors | Random permutation of the first `arg2` exits |

Exit flags are restored from `Prototype.ExitInfo` after the letters run, in both
directions, so a door closed by gameplay opens again on reset.

## Room darkness

`RoomIsDark` mirrors `room_is_dark`: a lit room is never dark, the dark flag wins
next, indoor and city rooms are never dark, and otherwise the sun decides.

A carried light raises the light count of the room the character occupies, not
neighbours. `exits` checks `room_is_dark` on each destination room, so a dark
room across the exit still reads `Too dark to tell` while the light is in the
viewer's own room.

## Mobile movement

`mobile_update` runs on the mobile phase (16 pulses, 4 s). The source applies
five rules in order, and the first two are gates rather than actions:

1. The mobile is examined when it is a non-player, is in a room, is not charmed,
   and either its area is empty or it carries `ACT_UPDATE_ALWAYS`.
2. It runs its special procedure, if it has one, and a true answer ends its
   pulse there. This is the gate that runs before the standing test, so a
   sleeping dragon still breathes.
3. A mobile that is not standing is done for the pulse.
4. A scavenger takes the highest-cost takable object in the room once in 64
   attempts.
5. The wander check fails seven times in eight; on success a five-bit roll picks
   door 0 to 31, and anything past the sixth door is discarded. The exit must be
   open and its destination must not carry `ROOM_NO_MOB`, and `ACT_STAY_AREA`,
   `ACT_OUTDOORS`, and `ACT_INDOORS` constrain the destination further.

`ACT_SENTINEL` mobiles fail the wander rule at its first test, and the move
itself goes through the command layer's `MovementCommands.Move`, the same
`move_char` port a player uses, so the room echoes match.

## Special procedures

A mobile with a procedure behaves like its prototype says rather than like a
wanderer. The binding comes from the area's `#SPECIALS` block: `WorldAssembler`
reads every block in the corpus, resolves each name through `SpecFuns.TryLookup`,
and stamps a `SpecFun` on the prototype. The 62 listed areas name 532 mobiles,
and every name resolves.

| Procedure | What it does |
| --- | --- |
| `spec_breath_any`, `_acid`, `_fire`, `_frost`, `_gas`, `_lightning` | Breathes at whoever is fighting it; the gas breath takes no aim |
| `spec_cast_adept`, `_cast_clan_adept` | Blesses or heals a passing player, the clan version at half level and for its own clan only |
| `spec_cast_cleric`, `_cast_mage`, `_cast_undead` | Picks a spell its level allows and casts it at whoever is fighting it |
| `spec_cast_judge` | Casts `high explosive`, and nothing else |
| `spec_executioner`, `spec_guard` | Yells at a twitted player and attacks; the guard falls back on the most evil fighter in the room |
| `spec_fido` | Eats one non-player corpse per pulse, spilling what it held |
| `spec_janitor` | Picks up one piece of trash |
| `spec_mayor` | Walks a fixed route, opening and closing the city gate at six and twenty |
| `spec_poison` | Bites its opponent and casts `poison` |
| `spec_thief` | Lifts gold and silver from one player in thirty-two |
| `spec_nasty` | Backstabs a slightly stronger player, then robs and flees the fight |
| `spec_troll_member`, `spec_ogre_member` | Picks a fight with the other group, unless the watch is in the room |
| `spec_patrolman` | Breaks up a fight, blowing a whistle that carries across the area |
| `spec_dog_pee` | Relieves itself on a player |
| `spec_boaz` | Talks, and only sometimes |

Two of the twenty-five are never assigned by the shipped corpus:
`spec_boaz` and `spec_cast_clan_adept` wait for the OLC editor.

The procedures live in the command layer because almost all of them act, cast,
or swing, while the identity lives in `RotMud.Core.Domain` so a prototype stays a
plain record. The three stateful oddities are recorded rather than tidied:

- **The mayor's walk is shared.** The source keeps the route, the position on it,
  and the moving flag in `static` variables, so every mayor advances one counter.
  The port keeps that state on the world, which gives each test a fresh mayor and
  keeps two servers in one process apart.
- **`spec_boaz` talks to itself.** Its first roll is a gate dressed as a message
  assignment: seven rolls in ten abandon the procedure before it says anything.
- **The adepts' tenth roll returns false.** A roll of nine casts `heal` and then
  falls out of the switch, so the heal lands and the mobile still gets its wander
  roll afterwards.

A procedure speaking to the whole room uses `TO_ALL`, which the port gained with
these: the source's target switch skips recipients only for the four narrower
targets, so `TO_ALL` reaches everybody, the speaker and their mark included.

## The jukebox

`music.txt` sits beside the area files and is read once at boot. A record is an
artist to a tilde, a title to a tilde, one lyric line per line of the file, and
then a line holding a single tilde. A record whose first character is `#` ends the
file. The source stops at 20 songs and 100 lyric lines a song, and so does the port.
Blanks are skipped before every token, so a blank line can never become a lyric.

The shipped file holds sixteen songs, and the shipped corpus holds one jukebox,
object 3200 in Midgaard.

A jukebox carries its state in its five values:

| Slot | Meaning |
| --- | --- |
| `value[0]` | How far into the current song the box has got, or -1 before the title |
| `value[1]` | Song table position of the song playing |
| `value[2]` to `value[4]` | The three songs queued behind it |

`create_object` arms all five to -1, which is what makes an unplayed box readable
as idle rather than as playing song zero from line zero.

`play <prefix>` queues a song whose title starts with what was typed, `play list`
prints the titles two to a row, `play list artist` prints artist and title, and
`play loud <prefix>` queues on the world channel instead of the box. Three source
behaviours are deliberate:

- `play list word` filters nothing. `one_argument` consumes the word and only
  `list artist word` leaves a prefix behind to match.
- A box announces its artist and title on the pulse after the song is queued, then
  gives one lyric line every six seconds.
- A finished song scrolls the queue forward one slot rather than clearing it,
  which is how the next song starts without anything copying the queue by hand.

`PULSE_MUSIC` is 24 pulses, six seconds. `MusicHandler` runs on that phase: one
line for the world channel, then one line for each playing box. The channel
reaches every player without `COMM_NOMUSIC` or `COMM_QUIET`; a room echo about a
box only reaches occupants who are at least resting, because it goes through
`act` rather than `act_new`.

## Related

- [Topology](../architecture/overview.md): the phase schedule these handlers run on.
- [Movement](movement.md): the `move_char` a mobile walks through.
- [Regeneration](regeneration.md): the tick's character half.
- [Equipment](equipment.md): the tick's object half.
