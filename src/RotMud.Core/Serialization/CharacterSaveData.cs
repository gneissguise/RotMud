using System.Text.Json.Serialization;
using RotMud.Core.Affects;
using RotMud.Core.Ansi;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Money;
using RotMud.Core.Progression;

namespace RotMud.Core.Serialization;

/// <summary>
/// The persisted half of a character: every field <c>save_char_obj</c> writes,
/// flattened for one JSON document.
/// </summary>
/// <remarks>
/// <para>
/// The document is stored in a single column and read back with one index seek,
/// so it trades normal form for hydration speed. Room references travel as vnums
/// rather than identities, and transient runtime links (<see cref="Character.Fighting"/>,
/// <see cref="Character.NextInRoom"/>, the prototype pointer, the action queue)
/// have no representation at all.
/// </para>
/// <para>
/// Deliberately absent, matching <c>save_char_obj</c> and this engine's state:
/// the stun counter is a combat-round value that a restart must not restore, and clan,
/// playtime, and last-opponent tracking have no domain fields yet.
/// </para>
/// <para>
/// The JSON context is source generated, so the serializer never reflects over
/// the type and never allocates metadata at runtime.
/// </para>
/// </remarks>
public sealed record CharacterSaveData
{
    /// <summary>Current schema version of the document body.</summary>
    /// <remarks>
    /// Version 2 is the first real shape change: it records when the race bonus groups
    /// became part of creation, so a body written before that gains them on load. Version 3
    /// carries the four condition counters that <c>Cnd</c> writes, which is the body that
    /// predates <see cref="Conditions"/> here. Version 4 carries the instance half of a carried
    /// object: its own strings, extra descriptions, affects, flags, clan, class, cost, and
    /// weight, which <c>fwrite_obj</c> writes and the earlier document dropped. Version 5 carries
    /// the character's own affect list, the <c>Affc</c> lines, which no earlier body stored while
    /// it stored the flag vectors those affects set. Version 6 carries <c>Ityp</c>, the one
    /// object column a death cry can diverge from its prototype.
    /// </remarks>
    public const int CurrentVersion = 6;

    /// <summary>Document version, so a later change can migrate old rows.</summary>
    /// <remarks>
    /// <see cref="FromCharacter"/> stamps every body this build writes with
    /// <see cref="CurrentVersion"/>. The property deliberately has no initialiser: a body that has
    /// no <c>version</c> property at all must read back as zero, and the source-generated reader
    /// preserves an initialiser for an absent member (unlike the .NET 10 generator, which assigned
    /// the default), so an initialiser here would silently upgrade every pre-version row to the
    /// current shape. Zero is what <see cref="SaveDataMigrator"/> treats as the oldest shape.
    /// </remarks>
    public int Version { get; init; }

    /// <summary>Keyword name, matching <c>char_data.name</c>.</summary>
    public string Name { get; init; } = "";

    /// <summary>Lowercased name used as the login key.</summary>
    public string NameNormalized { get; init; } = "";

    /// <summary>Short description.</summary>
    public string ShortDescription { get; init; } = "";

    /// <summary>Long description.</summary>
    public string LongDescription { get; init; } = "";

    /// <summary>Look description.</summary>
    public string Description { get; init; } = "";

    /// <summary>Level.</summary>
    public int Level { get; init; }

    /// <summary>Trust level.</summary>
    public int Trust { get; init; }

    /// <summary>Sex index.</summary>
    public int Sex { get; init; }

    /// <summary>Class index.</summary>
    public int Class { get; init; }

    /// <summary>Race index.</summary>
    public int Race { get; init; }

    /// <summary>Position at save time.</summary>
    public int Position { get; init; } = Positions.Standing;

    /// <summary>Position restored after combat.</summary>
    public int DefaultPosition { get; init; } = Positions.Standing;

    /// <summary>The shared <c>act</c> word.</summary>
    public ulong Act { get; init; }

    /// <summary>The <c>affected_by</c> vector.</summary>
    public ulong AffectedBy { get; init; }

    /// <summary>The <c>shielded_by</c> vector.</summary>
    public ulong ShieldedBy { get; init; }

    /// <summary>The <c>comm</c> word.</summary>
    public ulong Comm { get; init; }

    /// <summary>The <c>wiznet</c> word.</summary>
    public ulong Wiznet { get; init; }

    /// <summary>Prompt template.</summary>
    public string Prompt { get; init; } = "";

    /// <summary>Creation point total, which scales the experience cost of a level.</summary>
    public int CreationPoints { get; init; }

    /// <summary>Earned title, including the leading space <c>set_title</c> adds.</summary>
    public string Title { get; init; } = "";

    /// <summary>The ten-column card the <c>who</c> listing prints.</summary>
    public string WhoDescription { get; init; } = "";

    /// <summary>Unspent practices.</summary>
    public int Practice { get; init; }

    /// <summary>
    /// Learned percentage per skill slot, matching <c>pcdata-&gt;learned</c>.
    /// </summary>
    /// <remarks>
    /// Dense and parallel to <c>skill_table</c>, so a slot index means the same thing in
    /// the document as it does in the table. The array grows with the table, which is why
    /// it is normalised on load rather than assumed to match.
    /// </remarks>
    public int[] Learned { get; init; } = [];

    /// <summary>Unspent training sessions.</summary>
    public int Train { get; init; }

    /// <summary>
    /// Groups the character holds, matching <c>pcdata-&gt;group_known</c>.
    /// </summary>
    /// <remarks>
    /// Parallel to <c>group_table</c> and normalised on load, for the same reason as
    /// <see cref="Learned"/>.
    /// </remarks>
    public bool[] KnownGroups { get; init; } = [];

    /// <summary>
    /// Epoch stamp of the newest note read on each board, matching the
    /// <c>pcdata-&gt;last_note</c> family.
    /// </summary>
    /// <remarks>
    /// Dense by board kind, so a board someone never opened reads zero and every
    /// note on it counts as unread.
    /// </remarks>
    public long[] NoteReadStamps { get; init; } = [];

    /// <summary>Prompt prefix.</summary>
    public string Prefix { get; init; } = "";

    /// <summary>
    /// Defined aliases, in creation order, matching <c>pcdata-&gt;alias</c> and
    /// <c>pcdata-&gt;alias_sub</c>.
    /// </summary>
    public List<AliasSaveData> Aliases { get; init; } = [];

    /// <summary>Names screened out of channels, matching <c>pcdata-&gt;forget</c>.</summary>
    public List<string> Forgotten { get; init; } = [];

    /// <summary>Alternate characters recorded by <c>dupe</c>, in the order they were added.</summary>
    public List<string> Dupes { get; init; } = [];

    /// <summary>Arrival line <c>goto</c> shows, matching <c>pcdata-&gt;bamfin</c>.</summary>
    public string BamfIn { get; init; } = "";

    /// <summary>Departure line <c>goto</c> shows, matching <c>pcdata-&gt;bamfout</c>.</summary>
    public string BamfOut { get; init; } = "";

    /// <summary>Personal goto point <c>gset</c> writes, matching <c>pcdata-&gt;recall</c>.</summary>
    public int GotoPoint { get; init; }

    /// <summary>Stored colour selection.</summary>
    public byte Color { get; init; }

    /// <summary>
    /// Per-channel colour overrides, in <c>AnsiChannel</c> order, where 0 keeps the channel's own
    /// colour. Empty or short arrays leave the rest at their defaults.
    /// </summary>
    public byte[] ChannelColours { get; init; } = [];

    /// <summary>Experience points.</summary>
    public long Experience { get; init; }

    /// <summary>Alignment.</summary>
    public int Alignment { get; init; }

    /// <summary>Accuracy modifier.</summary>
    public int HitRoll { get; init; }

    /// <summary>Clan index, matching <c>char_data.clan</c>.</summary>
    public int Clan { get; init; }

    /// <summary>Clan this character leads, matching <c>char_data.clead</c>.</summary>
    public int Clead { get; init; }

    /// <summary>Quest points earned.</summary>
    public int QuestPoints { get; init; }

    /// <summary>Class tier the character was created in, matching <c>pcdata-&gt;tier</c>.</summary>
    /// <remarks>
    /// Only creation reads it, so an older document without the field loads as tier zero, which
    /// is the first half of the class table.
    /// </remarks>
    public int Tier { get; init; }

    /// <summary>Clan this character has been invited to, matching <c>char_data.invited</c>.</summary>
    public int Invited { get; init; }

    /// <summary>
    /// Page length, the <c>Scro</c> key of the source's player file.
    /// </summary>
    /// <remarks>
    /// The source reads and writes <c>ch-&gt;lines</c> under that key, so the name is kept. Zero
    /// means paging is off, which an older document without the field never means, because the
    /// default matches the value <c>db.c</c> boots a new character with.
    /// </remarks>
    public int Lines { get; init; } = PageLengths.Default;

    /// <summary>Damage modifier.</summary>
    public int DamRoll { get; init; }

    /// <summary>Damage dice count.</summary>
    public int DamageCount { get; init; }

    /// <summary>Damage dice sides.</summary>
    public int DamageSides { get; init; }

    /// <summary>Damage dice bonus.</summary>
    public int DamageBonus { get; init; }

    /// <summary>Attack type index.</summary>
    public int DamageType { get; init; }

    /// <summary>Four armour class slots.</summary>
    public int[] ArmorClass { get; init; } = [];

    /// <summary>The five <c>perm_stat</c> attributes, in <see cref="Stats"/> order.</summary>
    public int[] PermStats { get; init; } = [];

    /// <summary>The five <c>mod_stat</c> deltas, in <see cref="Stats"/> order.</summary>
    public int[] ModStats { get; init; } = [];

    /// <summary>Offensive flags.</summary>
    public ulong Offense { get; init; }

    /// <summary>Immunity flags.</summary>
    public ulong Immunity { get; init; }

    /// <summary>Resistance flags.</summary>
    public ulong Resistance { get; init; }

    /// <summary>Vulnerability flags.</summary>
    public ulong Vulnerability { get; init; }

    /// <summary>Body form flags.</summary>
    public ulong Form { get; init; }

    /// <summary>Body part flags.</summary>
    public ulong Parts { get; init; }

    /// <summary>Size index.</summary>
    public int Size { get; init; }

    /// <summary>Material name.</summary>
    public string Material { get; init; } = "none";

    /// <summary>Group index.</summary>
    public int Group { get; init; }

    /// <summary>Builder security level.</summary>
    public int Security { get; init; }

    /// <summary>Sex the character returns to when a sex affect is lifted.</summary>
    public int TrueSex { get; init; }

    /// <summary>Staff invisibility level.</summary>
    public int InvisLevel { get; init; }

    /// <summary>Staff incognito level.</summary>
    public int IncogLevel { get; init; }

    /// <summary>Staff ghost level.</summary>
    public int GhostLevel { get; init; }

    /// <summary>
    /// The four condition counters, the <c>Cnd</c> key (<c>save.c:296</c>).
    /// </summary>
    /// <remarks>
    /// Written as the source writes it, one number per <see cref="Conditions"/> slot in that
    /// order: drunk, full, thirst, hunger. An absent array is a body that predates the key, and
    /// <see cref="ApplyTo(Character)"/> reads it as a brand new character's counters rather than
    /// as four zeroes, which would make every login hungry. The source-generated reader leaves an
    /// absent member null despite the initialiser, so every reader pattern-matches instead of
    /// dereferencing.
    /// </remarks>
    public int[] Conditions { get; init; } = [];

    /// <summary>Wimp-out threshold, the <c>Wimp</c> key (<c>save.c:311</c>).</summary>
    public int Wimpy { get; init; }

    /// <summary>
    /// Saving throw modifier, the <c>Save</c> key (<c>save.c:352</c>).
    /// </summary>
    /// <remarks>
    /// A lower value is better, so the sign is the character's rather than an inverted one: the
    /// document stores what <c>set char save</c> and a bless affect leave behind.
    /// </remarks>
    public int SavingThrow { get; init; }

    /// <summary>Current hit points.</summary>
    public short Hit { get; init; }

    /// <summary>Maximum hit points.</summary>
    public short MaxHit { get; init; }

    /// <summary>Current mana.</summary>
    public short Mana { get; init; }

    /// <summary>Maximum mana.</summary>
    public short MaxMana { get; init; }

    /// <summary>Current movement points.</summary>
    public short Move { get; init; }

    /// <summary>Maximum movement points.</summary>
    public short MaxMove { get; init; }

    /// <summary>Platinum carried.</summary>
    public long Platinum { get; init; }

    /// <summary>Gold carried.</summary>
    public long Gold { get; init; }

    /// <summary>Silver carried.</summary>
    public long Silver { get; init; }

    /// <summary>
    /// Whole seconds played including the session, the <c>Plyd</c> key from
    /// <c>fwrite_char</c> (<c>save.c:249</c>).
    /// </summary>
    /// <remarks>
    /// <c>fwrite_char</c> writes <c>played + (current_time - logon)</c> rather than the bare
    /// counter, which is why a save mid-session carries the time spent so far without
    /// mutating the live character. The reader accepts the long <c>Played</c> spelling too.
    /// </remarks>
    public long Played { get; init; }

    /// <summary>
    /// Played hours at the last level change, the <c>LLev</c> key (<c>save.c:340</c>).
    /// </summary>
    /// <remarks>
    /// Also readable as <c>LastLevel</c>, both of which the source accepts. Nothing derives
    /// it from <see cref="Played"/> on load: a character who has not levelled since the last
    /// save keeps the older stamp, which is what <c>stat</c> is meant to show.
    /// </remarks>
    public long LastLevel { get; init; }

    /// <summary>
    /// Carried objects, worn ones included, with containers nested.
    /// </summary>
    /// <remarks>
    /// Captured from the character's carrying chain on the pulse thread and rebuilt against
    /// the world's prototype index on the next login. An object whose vnum the world no
    /// longer loads is dropped, which is the same outcome as a deleted area file.
    /// </remarks>
    public List<ItemSaveData> Items { get; init; } = [];

    /// <summary>
    /// Active affects, or null when the body carries none, the <c>Affc</c> lines of
    /// <c>fwrite_char</c>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Every affect is written, in list order, so a buff, a curse, poison, and the plague all
    /// survive a logout with their durations. The source writes the skill name and resolves it
    /// back with <c>skill_lookup</c> on load; here the slot travels as
    /// <see cref="AffectSaveData.Type"/>.
    /// </para>
    /// <para>
    /// Null rather than an empty list is what a body written before this key reads as, because
    /// the source-generated reader leaves an absent member at its default; both mean the same
    /// thing here, and neither is an error.
    /// </para>
    /// <para>
    /// The source skips an affect whose type falls outside the skill table, because it prints a
    /// name from that table. Nothing here produces one: every affect applied to a character
    /// carries a real slot, including the item affects that arrive through a worn object, so the
    /// guard has nothing to catch and nothing is dropped.
    /// </para>
    /// </remarks>
    public List<AffectSaveData>? Affects { get; init; }

    /// <summary>Room the character stood in, or 0 when nowhere.</summary>
    public int RoomVnum { get; init; }

    /// <summary>Mobile prototype the pet was cloned from, or 0 when there is no pet.</summary>
    /// <remarks>
    /// The pet's identity, in the same spirit as <c>#PET</c>'s first line: a vnum the world
    /// must still load. A document whose vnum no longer resolves logs in without a pet rather
    /// than failing, which is what a deleted area file means.
    /// </remarks>
    public int PetVnum { get; init; }

    /// <summary>The pet's own body, or null when the character has none.</summary>
    /// <remarks>
    /// <para>
    /// A pet is a character, so it rides this same document: the capture and the rehydration
    /// are the ones the staff mobile clone and the login path already use, instead of the
    /// source's forty hand-written fields.
    /// </para>
    /// <para>
    /// The applied document is always null here, because nothing can give a mobile a pet. Two
    /// fields are deliberately blank in the nested body: <see cref="Items"/>, because
    /// <c>fwrite_pet</c> does not write the pet's inventory, and <see cref="RoomVnum"/>,
    /// because a pet stands where its owner stands.
    /// </para>
    /// </remarks>
    public CharacterSaveData? Pet { get; init; }

    /// <summary>ISO 8601 UTC timestamp of the save.</summary>
    public DateTimeOffset SavedAt { get; init; }

    /// <summary>Builds the document from a live character.</summary>
    /// <param name="character">Character to capture.</param>
    /// <param name="savedAt">Timestamp to record, normally the injected clock's now.</param>
    /// <returns>The persisted projection.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="character"/> is null.</exception>
    public static CharacterSaveData FromCharacter(Character character, DateTimeOffset savedAt)
    {
        ArgumentNullException.ThrowIfNull(character);

        return new CharacterSaveData
        {
            Version = CurrentVersion,
            Name = character.Name,
            NameNormalized = NormalizeName(character.Name),
            ShortDescription = character.ShortDescription,
            LongDescription = character.LongDescription,
            Description = character.Description,
            Level = character.Level,
            Trust = character.Trust,
            Sex = character.Sex,
            Class = character.Class,
            Race = character.Race,
            Position = character.Position,
            DefaultPosition = character.DefaultPosition,
            Act = (ulong)character.Act,
            AffectedBy = (ulong)character.AffectedBy,
            ShieldedBy = (ulong)character.ShieldedBy,
            Comm = (ulong)character.Comm,
            Wiznet = (ulong)character.Wiznet,
            Prompt = character.Prompt,
            CreationPoints = character.CreationPoints,
            Title = character.Title,
            WhoDescription = character.WhoDescription,
            Practice = character.Practice,
            Train = character.Train,
            Prefix = character.Prefix,
            Aliases = CaptureAliases(character),
            Forgotten = [.. character.Forgotten],
            Dupes = [.. character.Dupes],
            BamfIn = character.BamfIn,
            BamfOut = character.BamfOut,
            GotoPoint = character.GotoPoint,
            Color = character.Color,
            ChannelColours = CaptureChannelColours(character),
            Experience = character.Experience,
            Alignment = character.Alignment,
            HitRoll = character.HitRoll,
            DamRoll = character.DamRoll,
            Clan = character.Clan,
            Clead = character.Clead,
            Invited = character.Invited,
            QuestPoints = character.QuestPoints,
            Tier = character.Tier,
            Lines = character.Lines,
            DamageCount = character.Damage.Count,
            DamageSides = character.Damage.Sides,
            DamageBonus = character.Damage.Bonus,
            DamageType = character.DamageType,
            ArmorClass = [.. character.ArmorClass],
            PermStats = [.. character.PermStats],
            ModStats = [.. character.ModStats],
            Offense = (ulong)character.Offense,
            Immunity = (ulong)character.Immunity,
            Resistance = (ulong)character.Resistance,
            Vulnerability = (ulong)character.Vulnerability,
            Form = (ulong)character.Form,
            Parts = (ulong)character.Parts,
            Size = character.Size,
            Material = character.Material,
            Group = character.Group,
            Security = character.Security,
            TrueSex = character.TrueSex,
            InvisLevel = character.InvisLevel,
            IncogLevel = character.IncogLevel,
            GhostLevel = character.GhostLevel,
            Conditions = [.. character.Conditions],
            Wimpy = character.Wimpy,
            SavingThrow = character.SavingThrow,
            Hit = character.Vitals.Hit,
            MaxHit = character.Vitals.MaxHit,
            Mana = character.Vitals.Mana,
            MaxMana = character.Vitals.MaxMana,
            Move = character.Vitals.Move,
            MaxMove = character.Vitals.MaxMove,
            Platinum = character.Currency.Platinum,
            Gold = character.Currency.Gold,
            Silver = character.Currency.Silver,
            Played = PlayerClock.ElapsedSeconds(character, savedAt.ToUnixTimeSeconds()),
            LastLevel = character.LastLevel,
            Learned = [.. character.Learned],
            KnownGroups = [.. character.KnownGroups],
            NoteReadStamps = [.. character.NoteReadStamps],
            Items = CaptureItems(character),
            Affects = CaptureAffects(character),
            RoomVnum = character.InRoom?.Vnum ?? 0,
            PetVnum = character.Pet?.Prototype?.Vnum ?? 0,
            Pet = CapturePet(character, savedAt),
            SavedAt = savedAt,
        };
    }

    /// <summary>Captures the pet as a nested body, the <c>fwrite_pet</c> section.</summary>
    /// <param name="character">Character whose pet is written.</param>
    /// <param name="savedAt">Timestamp to record.</param>
    /// <returns>The pet's body, or null when the character has no pet.</returns>
    private static CharacterSaveData? CapturePet(Character character, DateTimeOffset savedAt) =>
        character.Pet is Character pet
            ? FromCharacter(pet, savedAt) with { Items = [], RoomVnum = 0 }
            : null;

    private static byte[] CaptureChannelColours(Character character)
    {
        byte[] overrides = new byte[AnsiChannelPalette.Count];

        for (int index = 0; index < overrides.Length; index++)
        {
            overrides[index] = character.ChannelColours[(AnsiChannel)index];
        }

        return overrides;
    }

    private static List<AliasSaveData> CaptureAliases(Character character)
    {
        List<AliasSaveData> aliases = [];

        foreach (CommandAlias alias in character.Aliases)
        {
            aliases.Add(new AliasSaveData { Name = alias.Name, Substitution = alias.Substitution });
        }

        return aliases;
    }

    private static List<AffectSaveData> CaptureAffects(Character character)
    {
        List<AffectSaveData> affects = [];

        foreach (Affect affect in character.Affects)
        {
            affects.Add(new AffectSaveData
            {
                Where = affect.Where,
                Type = affect.Type,
                Level = affect.Level,
                Duration = affect.Duration,
                Location = affect.Location,
                Modifier = affect.Modifier,
                BitVector = affect.BitVector,
            });
        }

        return affects;
    }

    private static List<ItemSaveData> CaptureItems(Character character)
    {
        List<ItemSaveData> items = [];

        for (GameObject? item = character.Carrying; item is not null; item = item.NextContent)
        {
            if (CaptureItem(item, character.Level) is ItemSaveData saved)
            {
                items.Add(saved);
            }
        }

        return items;
    }

    private static ItemSaveData? CaptureItem(GameObject item, int characterLevel)
    {
        // fwrite_obj's castrate list: an over-level item is dropped unless it is a container
        // or pit, a key is never written, and a map with no value is never written.
        if ((characterLevel < item.Level - 2
                && item.Level > 19
                && item.ItemType != ItemTypes.Container
                && item.ItemType != ItemTypes.Pit)
            || item.ItemType == ItemTypes.Key
            || (item.ItemType == ItemTypes.Map && item.Value[0] == 0))
        {
            return null;
        }

        List<ItemSaveData> contents = [];

        for (GameObject? nested = item.Contains; nested is not null; nested = nested.NextContent)
        {
            if (CaptureItem(nested, characterLevel) is ItemSaveData saved)
            {
                contents.Add(saved);
            }
        }

        return new ItemSaveData
        {
            Vnum = item.Vnum,
            Level = item.Level,
            WearLoc = item.WearLoc,
            Timer = item.Timer,
            Enchanted = item.Enchanted,
            Value = item.Value,
            Keywords = item.Keywords,
            ShortDescription = item.ShortDescription,
            Description = item.Description,
            ExtraDescriptions = CaptureExtraDescriptions(item),
            Affects = CaptureItemAffects(item),
            ExtraFlags = (ulong)item.ExtraFlags,
            WearFlags = (ulong)item.WearFlags,
            Clan = item.Clan,
            Class = item.Class,
            Cost = item.Cost,
            Weight = item.Weight,
            ItemType = item.ItemType == item.Prototype.ItemType ? null : item.ItemType,
            Contents = contents,
        };
    }

    private static List<ItemExtraDescriptionSaveData> CaptureExtraDescriptions(GameObject item)
    {
        List<ItemExtraDescriptionSaveData> descriptions = [];

        foreach (ExtraDescription extra in item.ExtraDescriptions)
        {
            descriptions.Add(new ItemExtraDescriptionSaveData
            {
                Keywords = extra.Keywords,
                Description = extra.Description,
            });
        }

        return descriptions;
    }

    private static List<AffectSaveData> CaptureItemAffects(GameObject item)
    {
        List<AffectSaveData> affects = [];

        foreach (Affect affect in item.Affects)
        {
            affects.Add(new AffectSaveData
            {
                Where = affect.Where,
                Type = affect.Type,
                Level = affect.Level,
                Duration = affect.Duration,
                Location = affect.Location,
                Modifier = affect.Modifier,
                BitVector = affect.BitVector,
            });
        }

        return affects;
    }

    /// <summary>
    /// Copies the document back onto a character.
    /// </summary>
    /// <param name="character">Character to hydrate.</param>
    /// <remarks>
    /// Identity, the prototype pointer, and every runtime link are left alone, so
    /// the caller keeps whatever object it already created. The stun counter is
    /// reset, because a restart is not a combat round.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="character"/> is null.</exception>
    public void ApplyTo(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);

        character.Name = Name;
        character.ShortDescription = ShortDescription;
        character.LongDescription = LongDescription;
        character.Description = Description;
        character.Level = Level;
        character.Trust = Trust;
        character.Sex = Sex;
        character.Class = Class;
        character.Race = Race;
        character.Position = Position;
        character.DefaultPosition = DefaultPosition;
        character.Act = (ActFlags)Act;
        character.AffectedBy = (AffectedBy)AffectedBy;
        character.ShieldedBy = (ShieldFlags)ShieldedBy;
        character.Comm = (CommFlags)Comm;
        character.Wiznet = (WiznetFlags)Wiznet;
        character.Prompt = Prompt;
        character.CreationPoints = CreationPoints;
        character.Title = Title;
        character.WhoDescription = WhoDescription;
        character.Practice = Practice;
        character.Train = Train;
        ApplyLearned(character);
        character.LoadKnownGroups(KnownGroups);
        character.LoadNoteReadStamps(NoteReadStamps);
        character.Prefix = Prefix;
        character.Aliases.Clear();

        foreach (AliasSaveData alias in Aliases)
        {
            if (character.Aliases.Count >= PlayerLimits.MaxAliases)
            {
                break;
            }

            character.Aliases.Add(new CommandAlias(alias.Name, alias.Substitution));
        }

        character.Forgotten.Clear();

        foreach (string name in Forgotten)
        {
            if (character.Forgotten.Count >= PlayerLimits.MaxForget)
            {
                break;
            }

            character.Forgotten.Add(name);
        }

        character.Dupes.Clear();

        foreach (string name in Dupes)
        {
            if (character.Dupes.Count >= PlayerLimits.MaxDupes)
            {
                break;
            }

            character.Dupes.Add(name);
        }

        character.BamfIn = BamfIn;
        character.BamfOut = BamfOut;
        character.GotoPoint = GotoPoint;

        character.Color = Color;

        for (int index = 0; index < AnsiChannelPalette.Count && index < ChannelColours.Length; index++)
        {
            byte selection = ChannelColours[index];

            character.ChannelColours[(AnsiChannel)index] = selection <= 16 ? selection : (byte)0;
        }
        character.Experience = Experience;
        character.Alignment = Alignment;
        character.HitRoll = HitRoll;
        character.Clan = Clan;
        character.Clead = Clead;
        character.Invited = Invited;
        character.QuestPoints = QuestPoints;
        character.Tier = Tier;
        character.Lines = Lines;
        character.DamRoll = DamRoll;
        character.Damage = new DiceRoll(DamageCount, DamageSides, DamageBonus);
        character.DamageType = DamageType;
        character.ArmorClass = ArmorClass.Length == MobileData.ArmorClassCount
            ? [.. ArmorClass]
            : new int[MobileData.ArmorClassCount];
        character.PermStats = NormalizeStats(PermStats, Stats.Default);
        character.ModStats = NormalizeStats(ModStats, 0);
        character.Offense = (OffenseFlags)Offense;
        character.Immunity = (ImmunityFlags)Immunity;
        character.Resistance = (ResistanceFlags)Resistance;
        character.Vulnerability = (VulnerabilityFlags)Vulnerability;
        character.Form = (FormFlags)Form;
        character.Parts = (PartFlags)Parts;
        character.Size = Size;
        character.Material = Material;
        character.Group = Group;
        character.Security = Security;
        character.TrueSex = TrueSex;
        character.InvisLevel = InvisLevel;
        character.IncogLevel = IncogLevel;
        character.GhostLevel = GhostLevel;
        character.Conditions = NormalizeConditions(Conditions);
        character.Wimpy = Wimpy;
        character.SavingThrow = SavingThrow;

        ref Vitals vitals = ref character.Vitals;
        vitals.Hit = Hit;
        vitals.MaxHit = MaxHit;
        vitals.Mana = Mana;
        vitals.MaxMana = MaxMana;
        vitals.Move = Move;
        vitals.MaxMove = MaxMove;
        vitals.Stun = 0;
        vitals.Clamp();

        character.Currency = new Currency(Platinum, Gold, Silver);
        character.Played = Played;
        character.LastLevel = LastLevel;
        RestoreAffects(character);
    }

    /// <summary>
    /// Puts the stored affect records back on the character and sets the bits they claim.
    /// </summary>
    /// <param name="character">Character being hydrated.</param>
    /// <remarks>
    /// <para>
    /// The source links each node onto <c>ch->affected</c> and then leans on <c>reset_char</c> to
    /// walk the list once through <c>affect_modify</c>, which is how it re-derives armour, hit
    /// roll, damage roll, the stat modifiers, and the saving throw from their base values. This
    /// document stores those fields as they stood, modifiers included, so re-applying them would
    /// count every buff twice; what is missing after a restore is the records, and with them the
    /// reason a flag bit expires, so the records are what goes back. The bit is set again anyway,
    /// which is idempotent, so a document whose vectors were written before this list existed
    /// still ends up with every bit its records claim.
    /// </para>
    /// <para>
    /// Nothing is announced. A cast prints its own messages around <c>affect_to_char</c>, and a
    /// login must not replay them, which is why this does not go through
    /// <see cref="RotMud.Core.Affects.AffectEngine.Add(Character, Affect)"/>.
    /// </para>
    /// </remarks>
    private void RestoreAffects(Character character)
    {
        if (Affects is not { } affects)
        {
            return;
        }

        foreach (AffectSaveData saved in affects)
        {
            Affect affect = new()
            {
                Where = saved.Where,
                Type = saved.Type,
                Level = saved.Level,
                Duration = saved.Duration,
                Location = saved.Location,
                Modifier = saved.Modifier,
                BitVector = saved.BitVector,
            };

            // The source prepends both while reading and while applying, so the newest affect is
            // the head of the list and the last one written comes back first.
            character.Affects.Insert(0, affect);
            AffectEngine.SetBit(character, affect.Where, affect.BitVector);
        }
    }

    /// <summary>
    /// Copies the document onto a character and rebuilds the carried objects.
    /// </summary>
    /// <param name="character">Character to hydrate.</param>
    /// <param name="world">World supplying the object prototypes and the object list.</param>
    /// <remarks>
    /// This is the login path. <see cref="ApplyTo(Character)"/> alone leaves the character
    /// empty-handed, which is what most tests want; a live session needs the objects, and
    /// only the world can turn a vnum back into an instance.
    /// </remarks>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    public void ApplyTo(Character character, MudWorld world)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(world);

        ApplyTo(character);

        // AddCarried prepends, and fwrite_obj writes the carried list tail first, so walking
        // the saved list backwards restores the order the character had before the save.
        if (Items is { } items)
        {
            for (int index = items.Count - 1; index >= 0; index--)
            {
                ItemSaveData saved = items[index];

                if (RestoreItem(world, saved) is GameObject restored)
                {
                    character.AddCarried(restored);

                    if (WearSlots.IsValid(saved.WearLoc))
                    {
                        character.SetWearLoc(restored, saved.WearLoc);
                    }
                }
            }
        }

        // A save written by an older build, or edited by hand, can carry two objects in one
        // slot. Rebuild normalizes that and keeps the first object the source scan would have
        // returned.
        character.RebuildEquipment();
    }

    private static GameObject? RestoreItem(MudWorld world, ItemSaveData saved)
    {
        if (world.GetObjectPrototype(saved.Vnum) is not ObjectData prototype)
        {
            // The area file that defined the object is gone. Dropping the item keeps the
            // character playable rather than failing the login.
            return null;
        }

        GameObject item = GameObject.FromPrototype(prototype);
        world.AddGameObject(item);

        item.Level = saved.Level;
        item.Timer = saved.Timer;
        item.Enchanted = saved.Enchanted;

        // The one type change the port can make, and the reason the key exists: a death cry can
        // turn a body part of something inedible into trash, and that has to survive the relog.
        item.ItemType = saved.ItemType ?? prototype.ItemType;

        // Every column below was absent from a document written before version 4, and each one is
        // something a builder can edit, so null means "take the prototype's value" rather than an
        // empty default: a restring may legitimately write an empty description.
        item.Keywords = saved.Keywords ?? prototype.Name;
        item.ShortDescription = saved.ShortDescription ?? prototype.ShortDescription;
        item.Description = saved.Description ?? prototype.Description;
        item.ExtraFlags = saved.ExtraFlags is { } extraFlags ? (ExtraFlags)extraFlags : prototype.ExtraFlags;
        item.WearFlags = saved.WearFlags is { } wearFlags ? (WearFlags)wearFlags : prototype.WearFlags;
        item.Clan = saved.Clan ?? prototype.Clan;
        item.Class = saved.Class ?? prototype.Class;
        item.Cost = saved.Cost ?? prototype.Cost;
        item.Weight = saved.Weight ?? prototype.Weight;

        if (saved.ExtraDescriptions is { } extras)
        {
            foreach (ItemExtraDescriptionSaveData extra in extras)
            {
                item.ExtraDescriptions.Add(new ExtraDescription
                {
                    Keywords = extra.Keywords,
                    Description = extra.Description,
                });
            }
        }

        if (saved.Affects is { } affects)
        {
            foreach (AffectSaveData savedAffect in affects)
            {
                item.Affects.Add(new Affect
                {
                    Where = savedAffect.Where,
                    Type = savedAffect.Type,
                    Level = savedAffect.Level,
                    Duration = savedAffect.Duration,
                    Location = savedAffect.Location,
                    Modifier = savedAffect.Modifier,
                    BitVector = savedAffect.BitVector,
                });
            }
        }

        if (saved.Value.Length > 0)
        {
            int count = Math.Min(saved.Value.Length, item.Value.Length);
            saved.Value.AsSpan(0, count).CopyTo(item.Value.AsSpan());
        }

        for (int index = saved.Contents.Count - 1; index >= 0; index--)
        {
            if (RestoreItem(world, saved.Contents[index]) is GameObject content)
            {
                item.AddContent(content);
            }
        }

        return item;
    }

    /// <summary>
    /// Copies the learned percentages onto a character, which sizes its array to the
    /// current skill table.
    /// </summary>
    /// <param name="character">Character being hydrated.</param>
    private void ApplyLearned(Character character) => character.LoadLearned(Learned);

    /// <summary>
    /// Pads, truncates, and clamps the stored counters to the four slots the domain keeps.
    /// </summary>
    /// <param name="conditions">Counters as they were stored, or null when the body has no key.</param>
    /// <returns>An array of <see cref="RotMud.Core.Domain.Conditions.Count"/> counters.</returns>
    /// <remarks>
    /// Anything the array does not carry keeps the value a new character starts at, so a body
    /// written before the key existed logs in full and slaked rather than starving.
    /// </remarks>
    private static int[] NormalizeConditions(int[]? conditions)
    {
        int[] normalized = RotMud.Core.Domain.Conditions.CreateDefault();

        if (conditions is null)
        {
            return normalized;
        }

        for (int index = 0; index < normalized.Length && index < conditions.Length; index++)
        {
            normalized[index] = Math.Clamp(
                conditions[index],
                RotMud.Core.Domain.Conditions.Minimum,
                RotMud.Core.Domain.Conditions.Maximum);
        }

        return normalized;
    }

    /// <summary>
    /// Normalises a name into the login key: trimmed, then lowercased with the
    /// invariant culture.
    /// </summary>
    /// <param name="name">Name as typed or stored.</param>
    /// <returns>The normalised key.</returns>
    public static string NormalizeName(string name) =>
        name.Trim().ToLowerInvariant();

    /// <summary>Copies a stat array, filling in a default when the length is wrong.</summary>
    /// <param name="stats">Stored array, possibly empty from an older document.</param>
    /// <param name="fallback">Value to use for every slot when the length is wrong.</param>
    /// <returns>An array of exactly <see cref="Stats.Count"/> values.</returns>
    private static int[] NormalizeStats(int[] stats, int fallback)
    {
        if (stats.Length == Stats.Count)
        {
            return [.. stats];
        }

        int[] normalized = new int[Stats.Count];
        Array.Fill(normalized, fallback);
        return normalized;
    }
}

/// <summary>Source-generated serializer context for the save document.</summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    WriteIndented = false)]
[JsonSerializable(typeof(CharacterSaveData))]
public sealed partial class CharacterSaveJsonContext : JsonSerializerContext
{
}
