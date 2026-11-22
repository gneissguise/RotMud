using RotMud.Core.Affects;
using RotMud.Core.Domain.Notes;
using RotMud.Core.Ansi;
using RotMud.Core.Combat;
using RotMud.Core.Dice;
using RotMud.Core.Flags;
using RotMud.Core.Money;

namespace RotMud.Core.Domain;

/// <summary>
/// A live character: either a player avatar or an instanced mobile. Mirrors the
/// runtime half of <c>char_data</c> in <c>ROT1_4Src/src/merc.h</c>.
/// </summary>
/// <remarks>
/// <para>
/// Characters form cyclic object graphs on purpose. <see cref="Fighting"/> points
/// back at the opponent, <see cref="InRoom"/> pairs with <see cref="Room.People"/>
/// through <see cref="NextInRoom"/>, and <see cref="Leader"/> pairs with followers
/// found by scanning the character list, because ROT has no <c>follower</c> field.
/// The managed garbage collector reclaims these cycles, which is why the engine
/// does not need arena indexing or reference counting.
/// </para>
/// <para>
/// Only the pulse thread mutates a character. Nothing here is thread safe.
/// </para>
/// </remarks>
public sealed class Character
{
    private Vitals _vitals;
    private int _level;
    private int _class;
    private int _race;

    /// <summary>Attribute ceilings, rebuilt after a race, class, or level change.</summary>
    private int[]? _statCeilings;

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

    /// <summary>Current level.</summary>
    /// <remarks>Changing it invalidates the cached attribute ceilings.</remarks>
    public int Level
    {
        get => _level;
        set
        {
            _level = value;
            _statCeilings = null;
        }
    }

    /// <summary>Administrative trust level, separate from <see cref="Level"/>.</summary>
    public int Trust { get; set; }

    /// <summary>Sex, using the numeric table from <c>AreaLookups</c>.</summary>
    public int Sex { get; set; }

    /// <summary>
    /// The sex the character returns to when an <c>APPLY_SEX</c> affect is lifted, matching
    /// <c>pcdata-&gt;true_sex</c>. A mobile leaves this at zero, as the source does.
    /// </summary>
    public int TrueSex { get; set; }

    /// <summary>Class index, from 0 to <c>MAX_CLASS - 1</c>.</summary>
    /// <remarks>Changing it invalidates the cached attribute ceilings.</remarks>
    public int Class
    {
        get => _class;
        set
        {
            _class = value;
            _statCeilings = null;
        }
    }

    /// <summary>Race index.</summary>
    /// <remarks>Changing it invalidates the cached attribute ceilings.</remarks>
    public int Race
    {
        get => _race;
        set
        {
            _race = value;
            _statCeilings = null;
        }
    }

    /// <summary>Position, from <c>POS_DEAD</c> (0) to <c>POS_STANDING</c> (8).</summary>
    public int Position { get; set; }

    /// <summary>
    /// The shared <c>act</c> bitfield. NPCs read <see cref="ActFlags"/> bits and
    /// players read <c>PLR_*</c> bits from the same word, selected by
    /// <see cref="IsNpc"/>.
    /// </summary>
    public ActFlags Act { get; set; }

    /// <summary>The <c>affected_by</c> vector.</summary>
    public AffectedBy AffectedBy { get; set; }

    /// <summary>The <c>shielded_by</c> vector, including sanctuary.</summary>
    public ShieldFlags ShieldedBy { get; set; }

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
    /// The player's configured prompt template. Empty selects the default
    /// <c>&lt;%hhp %mm %vmv&gt; </c> form.
    /// </summary>
    public string Prompt { get; set; } = "";

    /// <summary>
    /// Creation point total, matching <c>pcdata-&gt;points</c>.
    /// </summary>
    /// <remarks>
    /// The race's cost at creation, plus whatever a customized character adds. It
    /// scales the experience cost of a level, so <c>exp_per_level</c> reads it.
    /// </remarks>
    public int CreationPoints { get; set; }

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

    /// <summary>Unspent practices, matching <c>ch-&gt;practice</c>.</summary>
    public int Practice { get; set; }

    /// <summary>Unspent training sessions, matching <c>ch-&gt;train</c>.</summary>
    public int Train { get; set; }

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

    /// <summary>Experience points, matching <c>ch-&gt;exp</c>.</summary>
    public long Experience { get; set; }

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

    /// <summary>Hit, mana, move, and the stun counter.</summary>
    /// <remarks>
    /// Returned by reference so the pulse loop can adjust a vital without copying
    /// the struct out and back, matching the way the C engine writes through
    /// <c>ch-&gt;hit</c>.
    /// </remarks>
    public ref Vitals Vitals => ref _vitals;

    /// <summary>Alignment, from -1000 (evil) to 1000 (good).</summary>
    public int Alignment { get; set; }

    /// <summary>
    /// The <c>perm_stat</c> attributes: strength, intelligence, wisdom, dexterity,
    /// constitution.
    /// </summary>
    /// <remarks>
    /// Five values, indexed by <see cref="Stats"/>. A new character starts at
    /// <see cref="Stats.Default"/> in every slot, matching <c>new_char</c>, and the
    /// race table overwrites them at creation.
    /// </remarks>
    public int[] PermStats { get; set; } = CreateStats(Stats.Default);

    /// <summary>The <c>mod_stat</c> deltas applied on top of <see cref="PermStats"/>.</summary>
    public int[] ModStats { get; set; } = new int[Stats.Count];

    /// <summary>
    /// One attribute as the rest of the engine should read it, the
    /// <c>get_curr_stat</c> port from <c>handler.c</c>.
    /// </summary>
    /// <param name="stat">Index from <see cref="Stats"/>.</param>
    /// <returns>
    /// The permanent value plus the delta, clamped between <see cref="Stats.Minimum"/> and
    /// the character's ceiling.
    /// </returns>
    /// <remarks>
    /// The ceiling is 25 for mobiles and immortals. A player is capped at the race
    /// maximum plus four, plus two when the attribute is their class prime, plus one
    /// for humans, and never above 25. The lower bound of 3 applies to everyone.
    /// </remarks>
    public int GetCurrentStat(int stat)
    {
        if ((uint)stat >= Stats.Count)
        {
            return Stats.Minimum;
        }

        // The ceiling depends only on race, class, level, and whether this is a mobile, and the
        // combat maths reads it several times per swing, so it is built once and invalidated by
        // those setters rather than recomputed on every hit roll.
        int[] ceilings = _statCeilings ??= ComputeStatCeilings();

        int permanent = PermStats.Length == Stats.Count ? PermStats[stat] : Stats.Default;
        int modifier = ModStats.Length == Stats.Count ? ModStats[stat] : 0;

        return Math.Clamp(permanent + modifier, Stats.Minimum, ceilings[stat]);
    }

    /// <summary>Builds the per-attribute ceilings described on <see cref="GetCurrentStat"/>.</summary>
    /// <returns>One ceiling per entry in <see cref="Stats"/>.</returns>
    private int[] ComputeStatCeilings()
    {
        int[] ceilings = new int[Stats.Count];

        if (IsNpc || Level > Levels.Immortal)
        {
            Array.Fill(ceilings, Stats.Maximum);
            return ceilings;
        }

        PlayerRace? race = RaceTable.At(Race);
        int prime = ClassTable.PrimeAttribute(Class);
        bool human = race is not null && race.Name == "human";

        for (int stat = 0; stat < ceilings.Length; stat++)
        {
            int raceMaximum = race is null ? Stats.Default : race.MaxStats[stat];
            int maximum = raceMaximum + 4;

            if (prime == stat)
            {
                maximum += 2;
            }

            if (human)
            {
                maximum += 1;
            }

            ceilings[stat] = Math.Min(maximum, Stats.Maximum);
        }

        return ceilings;
    }

    /// <summary>
    /// The <c>get_max_train</c> port from <c>handler.c:820</c>: the permanent score a
    /// training session can raise an attribute to.
    /// </summary>
    /// <param name="stat">Attribute index.</param>
    /// <returns>The ceiling, capped at <see cref="Stats.Maximum"/>.</returns>
    /// <remarks>
    /// This is the race maximum plus two for the class prime, or plus three for a human
    /// priming that attribute. Unlike <see cref="GetCurrentStat"/> it adds no flat four,
    /// because training raises the permanent score rather than the current one.
    /// </remarks>
    public int GetMaximumTrain(int stat)
    {
        if ((uint)stat >= Stats.Count)
        {
            return Stats.Minimum;
        }

        if (IsNpc || Level > Levels.Immortal)
        {
            return Stats.Maximum;
        }

        PlayerRace? race = RaceTable.At(Race);
        int maximum = race is null ? Stats.Default : race.MaxStats[stat];

        if (ClassTable.PrimeAttribute(Class) == stat)
        {
            maximum += race is not null && race.Name == "human" ? 3 : 2;
        }

        return Math.Min(maximum, Stats.Maximum);
    }

    /// <summary>
    /// Learned percentage per skill slot, matching <c>pcdata-&gt;learned</c>.
    /// </summary>
    /// <remarks>
    /// Stored densely, because skill checks index it directly. Mobiles never allocate
    /// it: <see cref="GetLearned"/> answers zero for them, which is what
    /// <c>get_skill</c> does for a mobile with no <c>pcdata</c>.
    /// </remarks>
    public int[] Learned { get; private set; } = [];

    /// <summary>Learned percentage for a skill.</summary>
    /// <param name="skill">Skill slot.</param>
    /// <returns>The percentage, or 0 when the skill is unknown.</returns>
    public int GetLearned(int skill) =>
        (uint)skill < (uint)Learned.Length ? Learned[skill] : 0;

    /// <summary>Records a learned percentage.</summary>
    /// <param name="skill">Skill slot.</param>
    /// <param name="value">New percentage.</param>
    /// <returns>The stored value.</returns>
    public int SetLearned(int skill, int value)
    {
        if ((uint)skill >= (uint)SkillTable.Count)
        {
            return 0;
        }

        EnsureLearnedCapacity();
        Learned[skill] = value;
        return value;
    }

    /// <summary>
    /// Replaces every learned percentage at once, which is how a saved character is
    /// hydrated.
    /// </summary>
    /// <param name="learned">Percentages in skill-slot order.</param>
    /// <remarks>
    /// A document written by a different skill table is truncated to the shorter of the
    /// two lengths rather than refused, because a slot it no longer has has nothing to
    /// say and a slot it predates is simply unknown.
    /// </remarks>
    public void LoadLearned(ReadOnlySpan<int> learned)
    {
        if (learned.IsEmpty)
        {
            return;
        }

        EnsureLearnedCapacity();
        learned[..Math.Min(learned.Length, Learned.Length)].CopyTo(Learned);
    }

    /// <summary>Whether the character knows the skill well enough to practise it.</summary>
    /// <param name="skill">Skill slot.</param>
    /// <returns>Whether the learned percentage is above zero.</returns>
    public bool KnowsSkill(int skill) => GetLearned(skill) > 0;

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

    private void EnsureLearnedCapacity()
    {
        if (Learned.Length == SkillTable.Count)
        {
            return;
        }

        int[] grown = new int[SkillTable.Count];
        Learned.CopyTo(grown, 0);
        Learned = grown;
    }

    /// <summary>
    /// Groups this character has been granted, matching <c>pcdata-&gt;group_known</c>.
    /// </summary>
    /// <remarks>
    /// Kept beside the learned table rather than derived from it, because the source
    /// distinguishes "knows every skill of a group" from "has been trained in the
    /// group", and <c>gain</c> refuses a group the character already holds even when a
    /// member skill is still at one percent.
    /// </remarks>
    public bool[] KnownGroups { get; private set; } = [];

    /// <summary>Whether a group has been granted to this character.</summary>
    /// <param name="group">Group index.</param>
    /// <returns><see langword="false"/> when the group is unknown or unheld.</returns>
    public bool KnowsGroup(int group) =>
        (uint)group < (uint)KnownGroups.Length && KnownGroups[group];

    /// <summary>Records a group as held.</summary>
    /// <param name="group">Group index.</param>
    /// <returns><see langword="true"/> when the flag was newly set.</returns>
    public bool LearnGroup(int group)
    {
        if ((uint)group >= (uint)GroupTable.Count)
        {
            return false;
        }

        EnsureGroupCapacity();

        if (KnownGroups[group])
        {
            return false;
        }

        KnownGroups[group] = true;
        return true;
    }

    /// <summary>Clears a group the character holds.</summary>
    /// <param name="group">Group index.</param>
    /// <returns><see langword="true"/> when the flag was set and is now clear.</returns>
    public bool ForgetGroup(int group)
    {
        if ((uint)group >= (uint)KnownGroups.Length || !KnownGroups[group])
        {
            return false;
        }

        KnownGroups[group] = false;
        return true;
    }

    /// <summary>Replaces the held groups at once, which is how a saved character is hydrated.</summary>
    /// <param name="known">Flags in group-slot order.</param>
    public void LoadKnownGroups(ReadOnlySpan<bool> known)
    {
        if (known.IsEmpty)
        {
            return;
        }

        EnsureGroupCapacity();
        known[..Math.Min(known.Length, KnownGroups.Length)].CopyTo(KnownGroups);
    }

    private void EnsureGroupCapacity()
    {
        if (KnownGroups.Length == GroupTable.Count)
        {
            return;
        }

        bool[] grown = new bool[GroupTable.Count];
        KnownGroups.CopyTo(grown, 0);
        KnownGroups = grown;
    }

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
    /// Quest points, the source's <c>pcdata-&gt;qps</c>.
    /// </summary>
    /// <remarks>
    /// The quest system that spends them is not ported yet, but the pill that grants one is, so
    /// the counter is kept and saved rather than thrown away.
    /// </remarks>
    public int QuestPoints { get; set; }

    /// <summary>The tier a rerolled character is rebuilt in, <c>load_char_reroll</c>'s value.</summary>
    /// <remarks>
    /// The source sets <c>pcdata-&gt;tier = 1</c> in two places, both part of reroll: the verb
    /// itself and the blank loader <c>nanny</c> runs when it sees <c>PLR_REROLL</c>. Zero is
    /// the ordinary case and offers the first half of the class table.
    /// </remarks>
    public const int RerollTier = 1;

    /// <summary>
    /// The class tier the character was created in, matching <c>pcdata-&gt;tier</c>.
    /// </summary>
    /// <remarks>
    /// Only creation reads it: zero offers and accepts the first seven classes, and
    /// <see cref="RerollTier"/> offers and accepts the second seven. It is saved, because the
    /// source keeps it in the player document under the <c>Tier</c> key.
    /// </remarks>
    public int Tier { get; set; }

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

    /// <summary>
    /// The four <c>COND_*</c> counters, matching <c>pcdata-&gt;condition</c>. Order is
    /// <see cref="Conditions.Drunk"/>, <see cref="Conditions.Full"/>,
    /// <see cref="Conditions.Thirst"/>, and <see cref="Conditions.Hunger"/>.
    /// </summary>
    /// <remarks>
    /// A condition climbs to <see cref="Conditions.Maximum"/> as a character eats and drinks
    /// and falls towards zero on the tick, and zero is what makes the character hungry or
    /// thirsty. A mobile has no conditions at all, so the tick skips the mobiles.
    /// </remarks>
    public int[] Conditions { get; set; } = Domain.Conditions.CreateDefault();

    /// <summary>Damage modifier applied to each successful hit.</summary>
    public int DamRoll { get; set; }

    /// <summary>Damage dice rolled for each successful hit.</summary>
    public DiceRoll Damage { get; set; }

    /// <summary>
    /// The live affect list, in the source's newest-first order.
    /// </summary>
    /// <remarks>
    /// Every entry holds a duration that counts down and a modifier that is already folded
    /// into <see cref="HitRoll"/>, <see cref="DamRoll"/>, <see cref="ArmorClass"/>, and
    /// <see cref="ModStats"/>, so nothing else needs to scan this list to find them.
    /// Mutated only through <c>RotMud.Core.Affects.AffectEngine</c>.
    /// </remarks>
    public List<Affect> Affects { get; } = [];

    /// <summary>
    /// Saving throw modifier, matching <c>char_data.saving_throw</c>. A lower value is better
    /// and the sign is inverted, which is why bless stores a negative modifier.
    /// </summary>
    public int SavingThrow { get; set; }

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

    /// <summary>Room currently occupied, or null when nowhere or inside an object.</summary>
    public Room? InRoom { get; set; }

    /// <summary>Room occupied before the last move, used by recall and teleport.</summary>
    public Room? WasInRoom { get; set; }

    /// <summary>Head of the carried object list, linked through <see cref="GameObject.NextContent"/>.</summary>
    public GameObject? Carrying { get; set; }

    /// <summary>Furniture currently occupied.</summary>
    public GameObject? On { get; set; }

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

    /// <summary>
    /// The object worn in one slot, the <c>get_eq_char</c> scan.
    /// </summary>
    /// <param name="slot">Slot from <see cref="WearSlots"/>.</param>
    /// <returns>The equipped object, or null when the slot is empty.</returns>
    public GameObject? GetEquipment(int slot)
    {
        if (!WearSlots.IsValid(slot))
        {
            return null;
        }

        for (GameObject? item = Carrying; item is not null; item = item.NextContent)
        {
            if (item.WearLoc == slot)
            {
                return item;
            }
        }

        return null;
    }

    /// <summary>
    /// Whether a character may use an object at all, the <c>clan_can_use</c>,
    /// <c>class_can_use</c>, and alignment tests at the top of <c>equip_char</c>.
    /// </summary>
    /// <param name="item">Object being considered.</param>
    /// <returns><see langword="true"/> when the object may be worn.</returns>
    /// <remarks>
    /// <para>
    /// An immortal passes everything, which is the source's <c>level &lt; LEVEL_IMMORTAL</c>
    /// gate around the whole block. A mobile has no clan or class to compare, so only the
    /// alignment flags apply to one.
    /// </para>
    /// <para>
    /// A clan or class of zero on the object means "anybody", and is why the two tests are
    /// written as plain equality rather than as a range check.
    /// </para>
    /// </remarks>
    public bool CanUse(GameObject item)
    {
        ArgumentNullException.ThrowIfNull(item);

        if (Level >= Levels.Immortal)
        {
            return true;
        }

        ExtraFlags flags = item.ExtraFlags;
        AlignmentBand alignment = CombatMath.AlignmentOf(this);

        if (((flags & ExtraFlags.AntiEvil) != 0 && alignment == AlignmentBand.Evil)
            || ((flags & ExtraFlags.AntiGood) != 0 && alignment == AlignmentBand.Good)
            || ((flags & ExtraFlags.AntiNeutral) != 0 && alignment == AlignmentBand.Neutral))
        {
            return false;
        }

        return IsNpc
            || ((item.Clan == 0 || Clan == item.Clan)
                && (item.Prototype.Class == 0 || Class == item.Prototype.Class));
    }

    /// <summary>
    /// Puts an object in a slot, the <c>equip_char</c> port from <c>handler.c:1696</c>.
    /// </summary>
    /// <param name="item">Object to wear; it must already be carried.</param>
    /// <param name="slot">Slot from <see cref="WearSlots"/>.</param>
    /// <returns>Whether the object was equipped.</returns>
    /// <remarks>
    /// <para>
    /// Three things happen, in this order: the armour contribution of the piece is subtracted
    /// from the four armour slots, the slot is taken, and every affect the object carries is
    /// applied to the wearer. An enchanted object skips its prototype's list, because the
    /// instance list is then the whole truth.
    /// </para>
    /// <para>
    /// An object the wearer may not use is refused rather than equipped; the calling verb is
    /// what says so and drops it, because the source's zap writes to the room.
    /// </para>
    /// <para>
    /// An <c>ITEM_QUESTPOINT</c> object pays out here, before it is worn: the flag is cleared
    /// and the point banked. The wearer and the room are told by the calling verb, for the same
    /// reason the zap is.
    /// </para>
    /// </remarks>
    public bool Wear(GameObject item, int slot)
    {
        ArgumentNullException.ThrowIfNull(item);

        if (!CanUse(item))
        {
            return false;
        }

        if (!WearSlots.IsValid(slot)
            || !ReferenceEquals(item.CarriedBy, this)
            || GetEquipment(slot) is not null)
        {
            return false;
        }

        if ((item.ExtraFlags & ExtraFlags.QuestPoint) != 0 && !IsNpc)
        {
            item.ExtraFlags &= ~ExtraFlags.QuestPoint;
            QuestPoints++;
        }

        for (int armorSlot = 0; armorSlot < ArmorClass.Length; armorSlot++)
        {
            ArmorClass[armorSlot] -= CombatMath.ApplyArmorBonus(Level, item, slot, armorSlot);
        }

        item.WearLoc = slot;

        if (!item.Enchanted)
        {
            foreach (AffectData data in item.Prototype.Affects)
            {
                if (data.Location == ApplyLocations.SpellAffect)
                {
                    continue;
                }

                AffectEngine.Modify(this, AffectEngine.FromData(data), true);
            }
        }

        foreach (Affect affect in item.Affects)
        {
            if (affect.Location == ApplyLocations.SpellAffect)
            {
                AffectEngine.Add(this, affect);
            }
            else
            {
                AffectEngine.Modify(this, affect, true);
            }
        }

        if (item.ItemType == ItemTypes.Light && item.Value[2] != 0 && InRoom is not null)
        {
            InRoom.Light++;
        }

        return true;
    }

    /// <summary>
    /// Drops the wielded weapon when a strength change has left it too heavy, the check at the
    /// end of <c>affect_modify</c> (<c>handler.c:1078</c>).
    /// </summary>
    /// <returns>The weapon that was dropped, or null when the character can still lift it.</returns>
    /// <remarks>
    /// <para>
    /// The source runs this after every affect it applies, whatever the location, which is why a
    /// plain strength change is enough to cost a warrior their weapon. The threshold is
    /// <c>str_app[STR].wield * 10</c>, the same one <c>wear_obj</c> reads before a wield.
    /// </para>
    /// <para>
    /// A mobile never drops anything and a character with empty hands has nothing to check. The
    /// two lines the source writes need a sink, so the caller writes them and Core does not.
    /// </para>
    /// </remarks>
    public GameObject? DropOverweightWeapon()
    {
        if (IsNpc)
        {
            return null;
        }

        GameObject? wield = GetEquipment(WearSlots.Wield);

        if (wield is null
            || wield.TotalWeight <= AttributeTables.WieldWeight(GetCurrentStat(Stats.Strength)) * 10)
        {
            return null;
        }

        Unwear(wield);
        InRoom?.AddObject(wield);

        return wield;
    }

    /// <summary>
    /// Takes an object out of its slot, the <c>unequip_char</c> port from <c>handler.c:1765</c>.
    /// </summary>
    /// <param name="item">Object to remove.</param>
    /// <returns>Whether the object was worn.</returns>
    /// <remarks>
    /// The undo is exact rather than approximate: the armour contribution goes back, every
    /// affect the object laid on the wearer is removed, and the flag bits are re-checked
    /// afterwards so a bit another affect still carries survives. A spell affect the object
    /// created is removed by matching type, level, and location, which is how the source finds
    /// the character affect it made on equip.
    /// </remarks>
    public bool Unwear(GameObject item)
    {
        ArgumentNullException.ThrowIfNull(item);

        if (item.WearLoc == WearSlots.None)
        {
            return false;
        }

        int slot = item.WearLoc;

        for (int armorSlot = 0; armorSlot < ArmorClass.Length; armorSlot++)
        {
            ArmorClass[armorSlot] += CombatMath.ApplyArmorBonus(Level, item, slot, armorSlot);
        }

        item.WearLoc = WearSlots.None;

        if (!item.Enchanted)
        {
            foreach (AffectData data in item.Prototype.Affects)
            {
                Affect affect = AffectEngine.FromData(data);

                if (affect.Location == ApplyLocations.SpellAffect)
                {
                    StripSpellAffects(affect);
                    continue;
                }

                AffectEngine.Modify(this, affect, false);
                AffectEngine.Check(this, affect.Where, affect.BitVector);
            }
        }

        foreach (Affect affect in item.Affects)
        {
            if (affect.Location == ApplyLocations.SpellAffect)
            {
                StripSpellAffects(affect);
                continue;
            }

            AffectEngine.Modify(this, affect, false);
            AffectEngine.Check(this, affect.Where, affect.BitVector);
        }

        if (item.ItemType == ItemTypes.Light
            && item.Value[2] != 0
            && InRoom is { } room
            && room.Light > 0)
        {
            room.Light--;
        }

        return true;
    }

    /// <summary>
    /// Removes the character affects an equipped object created for a spell affect template.
    /// </summary>
    /// <param name="template">Prototype or instance affect carrying the spell's type and level.</param>
    /// <remarks>
    /// The source walks the character's affect list looking for the same type, level, and
    /// <c>APPLY_SPELL_AFFECT</c> location, and removes each match. The list is collected first
    /// because removal mutates it.
    /// </remarks>
    private void StripSpellAffects(Affect template)
    {
        List<Affect> matches = [];

        foreach (Affect affect in Affects)
        {
            if (affect.Type == template.Type
                && affect.Level == template.Level
                && affect.Location == ApplyLocations.SpellAffect)
            {
                matches.Add(affect);
            }
        }

        foreach (Affect match in matches)
        {
            AffectEngine.Remove(this, match);
        }
    }

    /// <summary>Number of inventory slots the carried objects occupy, the <c>carry_number</c> total.</summary>
    public int CarryNumber
    {
        get
        {
            int number = 0;

            for (GameObject? item = Carrying; item is not null; item = item.NextContent)
            {
                number += item.TotalNumber;
            }

            return number;
        }
    }

    /// <summary>Total carried weight, the <c>get_carry_weight</c> port.</summary>
    public int CarryWeight
    {
        get
        {
            int weight = 0;

            for (GameObject? item = Carrying; item is not null; item = item.NextContent)
            {
                weight += item.TotalWeight;
            }

            return weight;
        }
    }

    /// <summary>
    /// How many objects the character can carry, the <c>can_carry_n</c> port.
    /// </summary>
    /// <remarks>
    /// Immortals are unlimited for practical purposes and a pet carries nothing, which are
    /// the source's two exceptions. Otherwise it is
    /// <c>MAX_WEAR + 2 * dex + level</c>.
    /// </remarks>
    public int CarryCapacityNumber
    {
        get
        {
            if (IsImmortal)
            {
                return 1000;
            }

            if (IsNpc && (Act & ActFlags.Pet) != 0)
            {
                return 0;
            }

            return WearSlots.Count + (2 * GetCurrentStat(Stats.Dexterity)) + Level;
        }
    }

    /// <summary>
    /// How much weight the character can carry, the <c>can_carry_w</c> port. Immortals and
    /// pets follow the same exceptions as <see cref="CarryCapacityNumber"/>.
    /// </summary>
    public int CarryCapacityWeight
    {
        get
        {
            if (IsImmortal)
            {
                return 10_000_000;
            }

            if (IsNpc && (Act & ActFlags.Pet) != 0)
            {
                return 0;
            }

            return (AttributeTables.CarryCapacity(GetCurrentStat(Stats.Strength)) * 10) + (Level * 25);
        }
    }

    /// <summary>
    /// Which carry limit taking one more of an object would break, the pair of tests
    /// <c>do_get</c> and its five copies each spelled out.
    /// </summary>
    /// <param name="item">Object being taken.</param>
    /// <returns><see cref="CarryLimit.None"/> when the pickup fits.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is null.</exception>
    public CarryLimit CheckCarry(GameObject item) => CheckCarry(item, 1);

    /// <summary>
    /// Which carry limit taking <paramref name="count"/> of an object would break.
    /// </summary>
    /// <param name="item">Object being taken.</param>
    /// <param name="count">How many of it, for a shop's quantity or a container's contents.</param>
    /// <returns><see cref="CarryLimit.None"/> when the pickup fits.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is null.</exception>
    /// <remarks>
    /// The count and the per-item figures multiply in <see cref="long"/>, because both are
    /// unbounded integers and a wrapped product would pass the gate it is meant to stop. The
    /// slot count is tested before the weight, as the source does.
    /// </remarks>
    public CarryLimit CheckCarry(GameObject item, long count)
    {
        ArgumentNullException.ThrowIfNull(item);

        if (CarryNumber + (count * item.TotalNumber) > CarryCapacityNumber)
        {
            return CarryLimit.Count;
        }

        if (CarryWeight + (count * item.TotalWeight) > CarryCapacityWeight)
        {
            return CarryLimit.Weight;
        }

        return CarryLimit.None;
    }

    /// <summary>
    /// Instances a mobile from its prototype, following the new-format branch of
    /// <c>create_mobile</c> (<c>db.c:2033</c>). Hit and mana maxima are rolled
    /// from the prototype dice and current values start full; movement stays at
    /// the <c>new_char</c> default of 100 because mobiles carry no move dice.
    /// </summary>
    /// <param name="prototype">Mobile prototype to copy.</param>
    /// <param name="id">Unique runtime identifier for the new instance.</param>
    /// <param name="random">Generator used for the hit and mana rolls, seeded in tests.</param>
    /// <returns>A character that is not yet placed in a room.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="prototype"/> is null.</exception>
    public static Character FromPrototype(MobileData prototype, long id, Random? random = null)
    {
        ArgumentNullException.ThrowIfNull(prototype);
        random ??= GameplayRandom.Shared;

        short maxHit = RollVital(prototype.Hit, random);
        short maxMana = RollVital(prototype.Mana, random);

        Vitals vitals = Vitals.CreateDefault();
        vitals.MaxHit = maxHit;
        vitals.Hit = maxHit;
        vitals.MaxMana = maxMana;
        vitals.Mana = maxMana;

        Character character = new(id, prototype.PlayerName)
        {
            Prototype = prototype,
            ShortDescription = prototype.ShortDescription,
            LongDescription = prototype.LongDescription,
            Description = prototype.Description,
            Level = prototype.Level,
            Sex = prototype.Sex == 3 ? random.Next(1, 3) : prototype.Sex,
            Race = prototype.Race,
            Group = prototype.Group,
            Position = prototype.StartPosition,
            DefaultPosition = prototype.DefaultPosition,
            Act = prototype.Act,
            AffectedBy = prototype.AffectedBy,
            ShieldedBy = prototype.ShieldedBy,
            Alignment = prototype.Alignment,
            HitRoll = prototype.HitRoll,
            DamRoll = prototype.Damage.Bonus,
            Damage = prototype.Damage,
            DamageType = prototype.DamageType == 0 ? RollDamageType(random) : prototype.DamageType,
            ArmorClass = (int[])prototype.ArmorClass.Clone(),
            Offense = prototype.Offense,
            Immunity = prototype.Immunity,
            Resistance = prototype.Resistance,
            Vulnerability = prototype.Vulnerability,
            Form = prototype.Form,
            Parts = prototype.Parts,
            Size = prototype.Size,
            Material = prototype.Material,
            Currency = Currency.Zero,
        };

        character.Vitals = vitals;
        return character;
    }

    /// <summary>Links a carried object, mirroring <c>obj_to_char</c>.</summary>
    /// <param name="item">Detached object to carry.</param>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is null.</exception>
    public void AddCarried(GameObject item)
    {
        ArgumentNullException.ThrowIfNull(item);

        // obj_to_char unlinks the object from a room or container first, so a pick-up does
        // not leave it listed twice.
        item.Detach();
        item.NextContent = Carrying;
        Carrying = item;
        item.CarriedBy = this;
    }

    /// <summary>Unlinks a carried object, the <c>obj_from_char</c> port from <c>handler.c:1583</c>.</summary>
    /// <param name="item">Object currently carried by this character.</param>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is null.</exception>
    /// <remarks>
    /// <c>obj_from_char</c> reaches <c>unequip_char</c> before it unlinks, so an object that
    /// leaves the inventory leaves its slot too. Without that step a misaligned piece zapped to
    /// the floor, or any other drop that skips the verb, keeps its <see cref="GameObject.WearLoc"/>
    /// and still contributes its affects to the wearer; the next pick-up then looks already worn.
    /// </remarks>
    public void RemoveCarried(GameObject item)
    {
        ArgumentNullException.ThrowIfNull(item);

        if (!ReferenceEquals(item.CarriedBy, this))
        {
            return;
        }

        if (item.WearLoc != WearSlots.None)
        {
            Unwear(item);
        }

        if (ReferenceEquals(Carrying, item))
        {
            Carrying = item.NextContent;
        }
        else
        {
            GameObject? previous = Carrying;
            while (previous is not null && !ReferenceEquals(previous.NextContent, item))
            {
                previous = previous.NextContent;
            }

            if (previous is not null)
            {
                previous.NextContent = item.NextContent;
            }
        }

        item.NextContent = null;
        item.CarriedBy = null;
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

    private static int[] CreateStats(int value)
    {
        int[] stats = new int[Stats.Count];

        for (int index = 0; index < stats.Length; index++)
        {
            stats[index] = value;
        }

        return stats;
    }

    private static short RollVital(DiceRoll dice, Random random)
    {
        int rolled = dice.Roll(random);
        return (short)Math.Clamp(rolled, Vitals.MinValue, Vitals.MaxValue);
    }

    /// <summary>
    /// Picks the attack type used when a prototype declares none, from the
    /// <c>number_range(1,3)</c> switch in <c>create_mobile</c>: slash, pound, or
    /// pierce.
    /// </summary>
    private static int RollDamageType(Random random) => random.Next(1, 4) switch
    {
        1 => 3,
        2 => 7,
        _ => 11,
    };
}
