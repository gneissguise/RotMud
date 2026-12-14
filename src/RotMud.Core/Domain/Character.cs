using RotMud.Core.Ansi;
using RotMud.Core.Dice;
using RotMud.Core.Domain.Notes;
using RotMud.Core.Flags;
using RotMud.Core.Money;

namespace RotMud.Core.Domain;

/// <summary>
/// A live character: either a player avatar or an instanced mobile. Mirrors the
/// runtime half of <c>char_data</c> in <c>rot14-src/src/merc.h</c>.
/// </summary>
/// <remarks>
/// <para>
/// Characters form cyclic object graphs on purpose. <see cref="Fighting"/> points
/// back at the opponent, <see cref="InRoom"/> pairs with <see cref="Room.People"/>
/// through <see cref="NextInRoom"/> and <see cref="PrevInRoom"/>, and <see cref="Leader"/> pairs with followers
/// found by scanning the character list, because ROT has no <c>follower</c> field.
/// The managed garbage collector reclaims these cycles, which is why the engine
/// does not need arena indexing or reference counting.
/// </para>
/// <para>
/// Only the pulse thread mutates a character. Nothing here is thread safe.
/// </para>
/// <para>
/// The type is split into partials by responsibility: <c>Character.Vitals</c> holds the pools,
/// attributes, ceilings, and conditions; <c>Character.Affects</c> the two vectors and the live
/// affect list; <c>Character.Equipment</c> the carried list, wear and unwear, and the carry
/// ladder; <c>Character.Progression</c> level, class, race, skills, groups, and quest points;
/// <c>Character.Factory</c> mobile instancing. Every call site sees one type.
/// </para>
/// </remarks>
public sealed partial class Character
{
    /// <summary>Creates an empty character shell.</summary>
    /// <param name="id">Unique runtime identifier.</param>
    /// <param name="name">Keyword list used for target matching.</param>
    public Character(long id, string name)
    {
        Id = id;
        Name = name;
        _vitals = Vitals.CreateDefault();
    }

    /// <summary>Unique runtime identifier.</summary>
    public long Id { get; }

    /// <summary>Keyword list used for target matching, from <c>char_data.name</c>.</summary>
    public string Name { get; set; }

    /// <summary>Short description shown in room lists.</summary>
    public string ShortDescription { get; set; } = "";

    /// <summary>Long description shown when the room is described.</summary>
    public string LongDescription { get; set; } = "";

    /// <summary>Description shown by <c>look &lt;character&gt;</c>.</summary>
    public string Description { get; set; } = "";


    /// <summary>Administrative trust level, separate from <see cref="Level"/>.</summary>
    public int Trust { get; set; }

    /// <summary>Sex, using the numeric table from <c>AreaLookups</c>.</summary>
    public int Sex { get; set; }

    /// <summary>
    /// The sex the character returns to when an <c>APPLY_SEX</c> affect is lifted, matching
    /// <c>pcdata-&gt;true_sex</c>. A mobile leaves this at zero, as the source does.
    /// </summary>
    public int TrueSex { get; set; }

    /// <summary>Position, from <c>POS_DEAD</c> (0) to <c>POS_STANDING</c> (8).</summary>
    public int Position { get; set; }

    /// <summary>
    /// The shared <c>act</c> bitfield. NPCs read <see cref="ActFlags"/> bits and
    /// players read <c>PLR_*</c> bits from the same word, selected by
    /// <see cref="IsNpc"/>.
    /// </summary>
    public ActFlags Act { get; set; }

    /// <summary>Purse carried by the character.</summary>
    public Currency Currency { get; set; }

    /// <summary>The <c>comm</c> bitfield, which gates prompt, compact, and colour behaviour.</summary>
    public CommFlags Comm { get; set; }

    /// <summary>
    /// The <c>wiznet</c> vector, which decides what staff chatter this character
    /// receives.
    /// </summary>
    /// <remarks>
    /// The source keeps it on <c>char_data</c> rather than <c>pcdata</c>, so a mobile can
    /// hold bits too, but only a playing player is ever offered a line. The vector is
    /// saved with the character, which is why a staff member's preferences survive a
    /// reconnect.
    /// </remarks>
    public WiznetFlags Wiznet { get; set; }

    /// <summary>
    /// The player whose session is currently puppeting this body, matching
    /// <c>ch-&gt;desc-&gt;original</c>.
    /// </summary>
    /// <remarks>
    /// Set by <c>switch</c> on the mobile being entered and cleared by <c>return</c> on the
    /// body being left. The link runs the opposite way from <see cref="Prototype"/>: this is
    /// the puppeteer, not the archetype.
    /// </remarks>
    public Character? Original { get; set; }

    /// <summary>
    /// The prompt template <c>load_char_obj</c> assigns when a player is created or loaded
    /// without a saved <c>Prom</c> line.
    /// </summary>
    public const string DefaultPrompt = "<{R%hhp {M%mm {G%vmv{x>";

    /// <summary>
    /// The player's configured prompt template. Loaded and new players start with
    /// <see cref="DefaultPrompt"/>.
    /// </summary>
    public string Prompt { get; set; } = "";


    /// <summary>
    /// The earned title, matching <c>pcdata-&gt;title</c>, with the leading space that
    /// <c>set_title</c> adds.
    /// </summary>
    public string Title { get; set; } = "";

    /// <summary>
    /// The ten-column card the <c>who</c> listing prints for this player, matching
    /// <c>pcdata-&gt;who_descr</c>.
    /// </summary>
    /// <remarks>
    /// Written by <c>string &lt;name&gt; who &lt;text&gt;</c>, which folds colour tokens into the
    /// card and pads it to ten visible columns. Empty leaves the listing showing the name.
    /// </remarks>
    public string WhoDescription { get; set; } = "";


    /// <summary>
    /// Text appended after every prompt and prepended to every typed line, matching
    /// <c>ch-&gt;prefix</c>.
    /// </summary>
    /// <remarks>
    /// <c>comm.c</c> writes it after the prompt and <c>alias.c</c> prepends it to the command
    /// line, so a prefix such as <c>tell thoth</c> both reminds the player what they are doing
    /// and saves them typing it.
    /// </remarks>
    public string Prefix { get; set; } = "";

    /// <summary>
    /// Defined aliases, in the order they were created, matching <c>pcdata-&gt;alias</c> and
    /// <c>pcdata-&gt;alias_sub</c>.
    /// </summary>
    public List<CommandAlias> Aliases { get; } = [];

    /// <summary>
    /// Names this player has forgotten, matching <c>pcdata-&gt;forget</c>. A channel message
    /// from one of them is not delivered.
    /// </summary>
    public List<string> Forgotten { get; } = [];

    /// <summary>
    /// The arrival line <c>goto</c> shows the room, matching <c>pcdata-&gt;bamfin</c>.
    /// </summary>
    /// <remarks>
    /// An empty string means the default mist line. The source stores the line verbatim and
    /// prints it through <c>$t</c>, which does not expand tokens, which is why <c>poofin</c>
    /// insists the character's own name appear in it.
    /// </remarks>
    public string BamfIn { get; set; } = "";

    /// <summary>The departure line <c>goto</c> shows the room, matching <c>pcdata-&gt;bamfout</c>.</summary>
    public string BamfOut { get; set; } = "";

    /// <summary>
    /// The room <c>goto</c> returns to when it is given no argument, matching
    /// <c>pcdata-&gt;recall</c> as <c>gset</c> writes it. Zero means no personal goto point.
    /// </summary>
    public int GotoPoint { get; set; }

    /// <summary>
    /// Alternate characters a staff member has recorded against this player, matching
    /// <c>pcdata-&gt;dupes</c>. The source keeps a seven slot array and stops at the first
    /// hole, so an ordered list of at most <see cref="PlayerLimits.MaxDupes"/> names is the
    /// same thing without the holes.
    /// </summary>
    public List<string> Dupes { get; } = [];

    /// <summary>Maximum entries in each tracking ring, matching <c>MAX_TRACK</c>.</summary>
    public const int TrackingLength = 20;

    /// <summary>Room each recent step started in, newest first, matching <c>track_from</c>.</summary>
    public int[] TrackFrom { get; } = new int[TrackingLength];

    /// <summary>Room each recent step ended in, newest first, matching <c>track_to</c>.</summary>
    public int[] TrackTo { get; } = new int[TrackingLength];

    /// <summary>
    /// Records one step through the world, the tracking shuffle <c>move_char</c> and
    /// <c>do_recall</c> perform.
    /// </summary>
    /// <param name="fromVnum">Room the step started in.</param>
    /// <param name="toVnum">Room the step ended in.</param>
    /// <param name="flying">
    /// Whether the character was flying, which leaves no trail at all: the source stores a pair
    /// of zeroes so the room number can never match a real one.
    /// </param>
    /// <remarks>
    /// An immortal keeps no trail, because the source wraps the whole shuffle in a
    /// <c>!IS_IMMORTAL</c> test and that is what makes staff silent on <c>track</c>.
    /// </remarks>
    public void RecordTrack(int fromVnum, int toVnum, bool flying)
    {
        if (IsImmortal)
        {
            return;
        }

        for (int index = TrackingLength - 1; index > 0; index--)
        {
            TrackTo[index] = TrackTo[index - 1];
            TrackFrom[index] = TrackFrom[index - 1];
        }

        TrackFrom[0] = flying ? 0 : fromVnum;
        TrackTo[0] = flying ? 0 : toVnum;
    }

    /// <summary>
    /// Whether the character has opted into the running global quest, matching
    /// <c>ch-&gt;on_quest</c>.
    /// </summary>
    /// <remarks>
    /// Transient state, like the stun counter: <c>save_char_obj</c> does not write it and a
    /// restart clears it.
    /// </remarks>
    public bool OnQuest { get; set; }


    /// <summary>Stored colour selection, where 0 leaves the terminal default.</summary>
    public byte Color { get; set; }

    /// <summary>
    /// Per-channel colour overrides, the <c>ch-&gt;color_*</c> fields the <c>colour</c> verb sets.
    /// </summary>
    /// <remarks>
    /// A zero entry means "use the channel's own colour", which is why the palette can live on the
    /// character without being written to the save document when nothing was changed.
    /// </remarks>
    public AnsiChannelPalette ChannelColours { get; } = new();

    /// <summary>
    /// Staff invisibility level, matching <c>ch-&gt;invis_level</c>. A character
    /// at or below this level cannot see the character.
    /// </summary>
    public int InvisLevel { get; set; }

    /// <summary>
    /// Staff incognito level, matching <c>ch-&gt;incog_level</c>. Applies only
    /// outside the character's own room.
    /// </summary>
    public int IncogLevel { get; set; }

    /// <summary>
    /// Staff ghost level, matching <c>ch-&gt;ghost_level</c>. Unlike the other two
    /// hide levels this one is honoured by name lookup rather than by
    /// <c>can_see</c>, because that is where the source tests it.
    /// </summary>
    public int GhostLevel { get; set; }


    /// <summary>
    /// Epoch stamp of the newest note this character has read, per board, matching
    /// the <c>pcdata-&gt;last_note</c> family.
    /// </summary>
    /// <remarks>
    /// Dense by <see cref="NoteKind"/>. A note counts as unread when its stamp is
    /// newer than this value, so nothing per note has to be stored.
    /// </remarks>
    public long[] NoteReadStamps { get; private set; } = new long[NoteKinds.Count];

    /// <summary>The stamp this character reached on one board.</summary>
    /// <param name="kind">Board.</param>
    /// <returns>Epoch seconds, or zero when nothing has been read.</returns>
    public long GetNoteReadStamp(NoteKind kind) =>
        NoteReadStamps[(int)kind];

    /// <summary>Raises one board's read stamp, which is the <c>update_read</c> port.</summary>
    /// <param name="kind">Board.</param>
    /// <param name="stamp">Stamp of the note that was read.</param>
    /// <returns>The stamp now held.</returns>
    public long MarkNoteRead(NoteKind kind, long stamp)
    {
        int index = (int)kind;

        if (stamp > NoteReadStamps[index])
        {
            NoteReadStamps[index] = stamp;
        }

        return NoteReadStamps[index];
    }

    /// <summary>Sets one board's read stamp outright, which <c>catchup</c> does.</summary>
    /// <param name="kind">Board.</param>
    /// <param name="stamp">Stamp to hold.</param>
    public void SetNoteReadStamp(NoteKind kind, long stamp) =>
        NoteReadStamps[(int)kind] = stamp;

    /// <summary>Replaces every read stamp at once, which is how a saved character is hydrated.</summary>
    /// <param name="stamps">Stamps in board order.</param>
    public void LoadNoteReadStamps(ReadOnlySpan<long> stamps)
    {
        if (stamps.IsEmpty)
        {
            return;
        }

        long[] grown = new long[NoteKinds.Count];
        NoteReadStamps.CopyTo(grown, 0);
        stamps[..Math.Min(stamps.Length, grown.Length)].CopyTo(grown);
        NoteReadStamps = grown;
    }

    /// <summary>The note this character is writing but has not posted.</summary>
    public DraftNote? DraftNote { get; set; }

    /// <summary>
    /// Whether the character may post wedding announcements, matching
    /// <c>char_data.wedpost</c>.
    /// </summary>
    /// <remarks>
    /// The <c>wedpost</c> row that grants this is ported, but the flag is deliberately not saved:
    /// ROT 1.4 keeps it in memory only, because neither <c>fwrite_char</c> nor <c>fread_char</c>
    /// mentions it, so it lapses on the next login exactly as it does in the source.
    /// </remarks>
    public bool Wedpost { get; set; }

    /// <summary>
    /// Lines the pager shows before it waits for a key, matching <c>ch-&gt;lines</c>. Zero disables
    /// paging entirely.
    /// </summary>
    /// <remarks>
    /// A new character boots with <see cref="PageLengths.Default"/> and <c>scroll</c> stores what
    /// the player typed less <see cref="PageLengths.Overhead"/>, which is the source's arithmetic.
    /// The value is saved under <c>Scro</c>, the key the source's player file uses.
    /// </remarks>
    public int Lines { get; set; } = PageLengths.Default;

    /// <summary>
    /// The <c>IS_AWAKE</c> test from <c>merc.h</c>: resting or better, so a sleeping or
    /// stunned character is not awake.
    /// </summary>
    public bool IsAwake => Position > Positions.Sleeping;

    /// <summary>Accuracy modifier applied to each attack roll.</summary>
    public int HitRoll { get; set; }

    /// <summary>Clan index, matching <c>char_data.clan</c>. Zero means no clan.</summary>
    /// <remarks>
    /// Row 0 of <see cref="ClanTable"/> is the clanless entry, so this is a plain index and
    /// not an identity. <c>is_clan</c> is therefore a range test, and the death transfer and
    /// the player kill rules both read the row.
    /// </remarks>
    public int Clan { get; set; }

    /// <summary>
    /// The clan this character leads, matching <c>char_data.clead</c>. Zero means no clan is led.
    /// </summary>
    /// <remarks>
    /// <c>is_clead</c> is a plain zero test, which is why a character can lead a clan they are
    /// not a member of: the two fields are set independently and only <c>member</c> and
    /// <c>guild</c> keep them in step.
    /// </remarks>
    public int Clead { get; set; }


    /// <summary>
    /// Whether <c>delete</c> is waiting for a second word, matching
    /// <c>pcdata-&gt;confirm_delete</c>.
    /// </summary>
    /// <remarks>
    /// Deliberately not saved. The source leaves the field out of <c>fwrite_char</c> and resets
    /// it in <c>load_char_obj</c>, so a confirmation never survives a relog.
    /// </remarks>
    public bool ConfirmDelete { get; set; }

    /// <summary>
    /// Whether <c>reroll</c> is waiting for a second word, matching
    /// <c>pcdata-&gt;confirm_reroll</c>.
    /// </summary>
    /// <remarks>
    /// Deliberately not saved, for the same reason as <see cref="ConfirmDelete"/>.
    /// </remarks>
    public bool ConfirmReroll { get; set; }

    /// <summary>
    /// The clan this character has been invited to join, matching <c>char_data.invited</c>.
    /// Zero means no invitation is outstanding.
    /// </summary>
    public int Invited { get; set; }

    /// <summary>Hit points the character flees at, matching <c>char_data.wimpy</c>.</summary>
    public int Wimpy { get; set; }

    /// <summary>
    /// Combat lag in pulses, matching <c>char_data.wait</c>. Raised by <c>WAIT_STATE</c> and
    /// read by the mobile skill roll and the wimp-out check.
    /// </summary>
    public int Wait { get; set; }

    /// <summary>
    /// Daze in pulses, matching <c>char_data.daze</c>. Halves spell chances and cuts skill
    /// chances to two thirds while it lasts, and it is one more obstacle to fleeing.
    /// </summary>
    public int Daze { get; set; }

    /// <summary>
    /// Whether this character started the current player fight, matching
    /// <c>char_data.attacker</c>. It decides whether the flee penalty is the sneaky version
    /// or the wrath of Thoth.
    /// </summary>
    public bool Attacker { get; set; }

    /// <summary>
    /// Idle timer in ticks, matching <c>char_data.timer</c>. <c>char_update</c> advances it
    /// once an hour and empties it again the moment the player types; <c>damage</c> reads it
    /// before it moves a victim into the fighting position.
    /// </summary>
    /// <remarks>
    /// One field serves two unrelated counters, exactly as in the source: a player's idle
    /// time, which reaches the void at twelve and a forced quit at thirty, and an abandoned
    /// pet's countdown to dust. Neither is saved.
    /// </remarks>
    public int Timer { get; set; }

    /// <summary>
    /// Whether an abandoned pet is counting down to dust, matching <c>char_data.hastimer</c>.
    /// </summary>
    /// <remarks>
    /// <c>stop_follower</c> stamps it when it clears <c>ACT_PET</c>, which is why a pet that
    /// loses its master fades instead of standing in the world for ever. Runtime only:
    /// neither <c>fwrite_char</c> nor <c>fwrite_pet</c> mentions it.
    /// </remarks>
    public bool Hastimer { get; set; }

    /// <summary>
    /// Whole seconds played, matching <c>char_data.played</c>. Saved as <c>Plyd</c>.
    /// </summary>
    /// <remarks>
    /// The banked total only. A live session adds its own time through
    /// <see cref="Logon"/>, and the sum is what reaches the file, so saving twice in one
    /// session writes the same total twice instead of counting the gap twice.
    /// <see cref="Progression.PlayerClock"/> does all of the arithmetic.
    /// </remarks>
    public long Played { get; set; }

    /// <summary>
    /// Unix epoch seconds at which the current session began, matching
    /// <c>char_data.logon</c>. Zero when the character has no session, which is every mobile.
    /// </summary>
    /// <remarks>
    /// Stamped when the character is attached at login and left alone afterwards. It is
    /// not saved: the accumulated total in <see cref="Played"/> replaces it, so the next
    /// login starts from a fresh stamp.
    /// </remarks>
    public long Logon { get; set; }

    /// <summary>
    /// Played hours at the most recent level change, matching
    /// <c>pcdata-&gt;last_level</c>. Saved as <c>LLev</c>.
    /// </summary>
    /// <remarks>
    /// Set by <see cref="Progression.PlayerClock.StampLastLevel"/> at the end of every
    /// <c>advance_level</c> and <c>advance_level_quiet</c>, and read by <c>stat</c>. A
    /// freshly rolled character has zero, which is also the source's signal for the full
    /// <c>reset_char</c> pass.
    /// </remarks>
    public long LastLevel { get; set; }

    /// <summary>Damage modifier applied to each successful hit.</summary>
    public int DamRoll { get; set; }

    /// <summary>Damage dice rolled for each successful hit.</summary>
    public DiceRoll Damage { get; set; }

    /// <summary>Attack type index, from the <c>AreaLookups</c> attack table.</summary>
    public int DamageType { get; set; }

    /// <summary>Four armour class slots, copied from the prototype.</summary>
    public int[] ArmorClass { get; set; } = new int[MobileData.ArmorClassCount];

    /// <summary>Offensive skill flags, copied from the prototype.</summary>
    public OffenseFlags Offense { get; set; }

    /// <summary>Immunity flags, copied from the prototype.</summary>
    public ImmunityFlags Immunity { get; set; }

    /// <summary>Resistance flags, copied from the prototype.</summary>
    public ResistanceFlags Resistance { get; set; }

    /// <summary>Vulnerability flags, copied from the prototype.</summary>
    public VulnerabilityFlags Vulnerability { get; set; }

    /// <summary>Body form flags, copied from the prototype.</summary>
    public FormFlags Form { get; set; }

    /// <summary>Body part flags, copied from the prototype.</summary>
    public PartFlags Parts { get; set; }

    /// <summary>Size index, copied from the prototype.</summary>
    public int Size { get; set; }

    /// <summary>Material name, copied from the prototype.</summary>
    public string Material { get; set; } = "none";

    /// <summary>Group index used by group combat accounting.</summary>
    public int Group { get; set; }

    /// <summary>
    /// Builder security level, matching <c>pcdata-&gt;security</c>. Caps the
    /// security a builder may hand out and, later, the areas OLC will open.
    /// </summary>
    public int Security { get; set; }

    /// <summary>Position restored when the character stops fighting.</summary>
    public int DefaultPosition { get; set; } = Positions.Standing;

    /// <summary>Prototype this instance was created from, or null for a player.</summary>
    public MobileData? Prototype { get; init; }

    /// <summary>Current opponent, or null when not fighting.</summary>
    public Character? Fighting { get; set; }

    /// <summary>Charm or summon master.</summary>
    public Character? Master { get; set; }

    /// <summary>The character this one follows, if any.</summary>
    public Character? Leader { get; set; }

    /// <summary>Charmed pet, if any.</summary>
    public Character? Pet { get; set; }

    /// <summary>Last character this one replied to with <c>reply</c>.</summary>
    public Character? Reply { get; set; }

    /// <summary>
    /// Tells held back because the recipient was away, link-dead, or fighting, matching
    /// <c>pcdata-&gt;buffer</c>.
    /// </summary>
    /// <remarks>
    /// The source appends into one big buffer and pages it out on <c>replay</c>. The port
    /// keeps the lines separately so the count in <c>afk</c> needs no parsing, and
    /// <see cref="Tells"/> is the <c>ch-&gt;tells</c> counter.
    /// </remarks>
    public List<string> BufferedTells { get; } = [];

    /// <summary>How many tells are waiting in <see cref="BufferedTells"/>, matching <c>char_data.tells</c>.</summary>
    public int Tells => BufferedTells.Count;

    /// <summary>Next character in the containing room's <see cref="Room.People"/> list.</summary>
    public Character? NextInRoom { get; set; }

    /// <summary>Previous character in the containing room's <see cref="Room.People"/> list.</summary>
    public Character? PrevInRoom { get; set; }

    /// <summary>Room currently occupied, or null when nowhere or inside an object.</summary>
    public Room? InRoom { get; set; }

    /// <summary>Room occupied before the last move, used by recall and teleport.</summary>
    public Room? WasInRoom { get; set; }



    /// <summary>
    /// The character this mobile last remembered with <c>mob remember</c>, the source's
    /// <c>char_data.mprog_target</c> and the <c>$q</c>, <c>$Q</c>, <c>$X</c>, and <c>$Z</c>
    /// tokens.
    /// </summary>
    /// <remarks>
    /// Runtime state that <c>fwrite_char</c> never writes, so it does not travel in the save
    /// document and a relog forgets the target. <c>cmd_eval</c> also sets it to the character a
    /// program was triggered by when it is null, which is why a program can use <c>$q</c> without
    /// remembering anybody first.
    /// </remarks>
    public Character? ProgTarget { get; set; }

    /// <summary>
    /// Pulses left before the mobile's <c>delay</c> trigger runs, the source's
    /// <c>char_data.mprog_delay</c>. Negative means no delay is pending.
    /// </summary>
    /// <remarks>
    /// Counted down by the mobile update, not by a statement: <c>mob delay</c> sets it and
    /// <c>mob cancel</c> clears it to the source's own <c>-1</c>.
    /// </remarks>
    public int ProgDelay { get; set; } = -1;

    /// <summary>Area that contains the current room.</summary>
    public Area? Zone { get; set; }

    /// <summary>Whether the shared <c>act</c> word selects NPC semantics.</summary>
    public bool IsNpc => (Act & ActFlags.IsNpc) != 0;

    /// <summary>Whether the character is at or above <c>LEVEL_IMMORTAL</c>.</summary>
    public bool IsImmortal => !IsNpc && Level >= Levels.Immortal;

    /// <summary>
    /// Whether this player has forgotten a speaker, the <c>forget</c> scan the channel
    /// broadcast runs before it delivers.
    /// </summary>
    /// <param name="name">Speaker's name, compared the way <c>str_cmp</c> compares.</param>
    /// <returns>Whether the channel should stay silent about this speaker.</returns>
    public bool IsForgotten(ReadOnlySpan<char> name)
    {
        foreach (string entry in Forgotten)
        {
            if (name.Equals(entry, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }


    /// <summary>Moves the character into a room, mirroring <c>char_to_room</c>.</summary>
    /// <param name="room">Destination room.</param>
    /// <exception cref="ArgumentNullException"><paramref name="room"/> is null.</exception>
    public void MoveToRoom(Room room)
    {
        ArgumentNullException.ThrowIfNull(room);

        room.AddCharacter(this);
    }

    /// <summary>Removes the character from its room, mirroring <c>char_from_room</c>.</summary>
    public void LeaveRoom() => InRoom?.RemoveCharacter(this);

    /// <summary>
    /// Starts a fight, mirroring <c>set_fighting</c> (<c>fight.c:2332</c>): refuse
    /// when already fighting, take the fighting position, and clear the stun
    /// counter.
    /// </summary>
    /// <param name="victim">Opponent.</param>
    /// <returns><see langword="false"/> when this character was already fighting.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="victim"/> is null.</exception>
    public bool StartFighting(Character victim)
    {
        ArgumentNullException.ThrowIfNull(victim);

        if (Fighting is not null)
        {
            return false;
        }

        Fighting = victim;
        Position = Positions.Fighting;
        Vitals.Stun = 0;
        return true;
    }

    /// <summary>
    /// Stops fighting from this side, following the per-character half of
    /// <c>stop_fighting</c> (<c>fight.c:2350</c>): clear the opponent, restore the
    /// default position, and clear the stun counter. Clearing the opponent's
    /// back-reference is the combat handler's job in a later phase.
    /// </summary>
    public void StopFighting()
    {
        Fighting = null;
        Position = IsNpc ? DefaultPosition : Positions.Standing;
        Vitals.Stun = 0;
    }

}
