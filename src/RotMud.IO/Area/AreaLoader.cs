using System.Buffers;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.IO.Lexing;

namespace RotMud.IO.Area;

/// <summary>
/// Loads one ROT 1.4 <c>.are</c> file and normalizes ROM 2.4 flag semantics.
/// Section dispatch, field order, and the legacy conversions mirror
/// <c>boot_db</c>, <c>db2.c</c>, and the loaders in <c>ROT1_4Src/src/db.c</c>.
/// </summary>
/// <remarks>
/// <para>
/// Sections may appear in any order. Resets are attached after parsing so a
/// <c>#RESETS</c> block can precede <c>#ROOMS</c>, and MobProg vnums are bound
/// after every section is read.
/// </para>
/// <para>
/// Cross-file references are not resolved here. A reset whose room is absent
/// from this file is left unattached, and a MobProg binding whose code is in
/// another file keeps a null <see cref="MobProgBinding.Code"/>. The world
/// builder performs those links across the full corpus.
/// </para>
/// <para>
/// Legacy <c>#OBJOLD</c> records stay in their pre-conversion form. The C
/// <c>convert_objects</c> and <c>convert_object</c> step needs every area's
/// resets, mobiles, and shops, so it runs during Phase 2.4 world assembly
/// rather than in this single-file loader.
/// </para>
/// <para>
/// Files such as <c>help.are</c> and <c>social.are</c> contain only
/// <c>#HELPS</c> or <c>#SOCIALS</c> and no area header. The C loader keeps that
/// data in global lists outside any area; this loader returns a synthesized
/// header so every file produces an <see cref="AreaFile"/>.
/// </para>
/// <para>
/// The returned area records its source in <see cref="AreaFile.Flavor"/>. A
/// ROM 2.4 flavored file is passed through <see cref="Rom24Normalizer"/> before
/// it is returned.
/// </para>
/// </remarks>
public static class AreaLoader
{
    /// <summary>Loads an area file from disk.</summary>
    /// <exception cref="AreaFormatException">The file does not match the ROT 1.4 grammar.</exception>
    public static AreaFile Load(string path)
    {
        string text = File.ReadAllText(path);
        return Load(text, Path.GetFileName(path));
    }

    /// <summary>Loads an area from already-read text.</summary>
    /// <param name="text">Full file contents.</param>
    /// <param name="sourceName">Name used in diagnostics and the synthesized header.</param>
    /// <exception cref="AreaFormatException">The text does not match the ROT 1.4 grammar.</exception>
    public static AreaFile Load(ReadOnlySpan<char> text, string sourceName)
    {
        var context = new LoadContext(sourceName);
        var lexer = new AreaSpanLexer(text, sourceName);
        context.Parse(ref lexer);
        return Rom24Normalizer.Normalize(context.Build());
    }

    private sealed class LoadContext
    {
        private static readonly SearchValues<char> Separators = SearchValues.Create(" \t\n\r\f\v");

        private const int ItemScroll = 2;
        private const int ItemWand = 3;
        private const int ItemStaff = 4;
        private const int ItemWeapon = 5;
        private const int ItemArmor = 9;
        private const int ItemPotion = 10;
        private const int ItemContainer = 15;
        private const int ItemDrinkCon = 17;
        private const int ItemFountain = 25;
        private const int ItemPill = 26;
        private const int ItemPit = 37;

        private const int PositionSleeping = 4;
        private const int PositionStanding = 8;
        private const int SizeMedium = 2;
        private const int DoorCount = DoorData.DirectionCount;

        // convert_mobile squares the level to derive dice and armour class. A value this far
        // outside the game overflows the int arithmetic and hands DiceRoll a negative side count,
        // which throws a raw argument exception out of the loader.
        private const int MaxLegacyMobileLevel = 1000;

        // load_socials reads one name then eight message lines per record.
        private const int SocialFieldCount = 8;

        // load_resets applies door resets only to the six standard directions.
        private const int ResetDoorCount = 6;

        private readonly string _sourceName;
        private readonly List<MobileData> _mobiles = [];
        private readonly Dictionary<int, MobileData> _mobilesByVnum = [];
        private readonly List<ObjectData> _objects = [];
        private readonly Dictionary<int, ObjectData> _objectsByVnum = [];
        private readonly List<RoomData> _rooms = [];
        private readonly Dictionary<int, RoomData> _roomsByVnum = [];
        private readonly List<ShopData> _shops = [];
        private readonly List<MobProgData> _mobProgs = [];
        private readonly Dictionary<int, MobProgData> _mobProgsByVnum = [];
        private readonly Dictionary<int, string> _specials = [];
        private readonly List<HelpData> _helps = [];
        private readonly List<SocialData> _socials = [];
        private readonly List<(int RoomVnum, ResetData Reset)> _pendingResets = [];
        private readonly List<(int RoomVnum, int Door, int LockState)> _pendingDoorResets = [];
        private readonly List<OrphanReset> _orphanResets = [];
        private readonly List<OrphanDoorReset> _orphanDoorResets = [];

        private AreaHeader? _header;
        private AreaFlavor _flavor = AreaFlavor.Rot14;

        public LoadContext(string sourceName)
        {
            _sourceName = sourceName;
        }

        public void Parse(ref AreaSpanLexer lexer)
        {
            while (true)
            {
                char marker = lexer.ReadLetter();
                if (marker == AreaSpanLexer.Eof)
                {
                    break;
                }

                if (marker != '#')
                {
                    throw Error(ref lexer, $"Expected '#', found '{marker}'.");
                }

                ReadOnlySpan<char> section = lexer.ReadWordSpan();
                if (section.Length > 0 && section[0] == '$')
                {
                    break;
                }

                if (section.Equals("AREADATA", StringComparison.OrdinalIgnoreCase))
                {
                    ParseAreaData(ref lexer);
                }
                else if (section.Equals("AREA", StringComparison.OrdinalIgnoreCase))
                {
                    ParseLegacyArea(ref lexer);
                }
                else if (section.Equals("MOBILES", StringComparison.OrdinalIgnoreCase))
                {
                    ParseMobiles(ref lexer);
                }
                else if (section.Equals("MOBOLD", StringComparison.OrdinalIgnoreCase))
                {
                    ParseOldMobiles(ref lexer);
                }
                else if (section.Equals("OBJECTS", StringComparison.OrdinalIgnoreCase))
                {
                    ParseObjects(ref lexer);
                }
                else if (section.Equals("OBJOLD", StringComparison.OrdinalIgnoreCase))
                {
                    ParseOldObjects(ref lexer);
                }
                else if (section.Equals("ROOMS", StringComparison.OrdinalIgnoreCase))
                {
                    ParseRooms(ref lexer);
                }
                else if (section.Equals("RESETS", StringComparison.OrdinalIgnoreCase))
                {
                    ParseResets(ref lexer);
                }
                else if (section.Equals("MOBPROGS", StringComparison.OrdinalIgnoreCase))
                {
                    ParseMobProgs(ref lexer);
                }
                else if (section.Equals("SHOPS", StringComparison.OrdinalIgnoreCase))
                {
                    ParseShops(ref lexer);
                }
                else if (section.Equals("SPECIALS", StringComparison.OrdinalIgnoreCase))
                {
                    ParseSpecials(ref lexer);
                }
                else if (section.Equals("HELPS", StringComparison.OrdinalIgnoreCase))
                {
                    LoadHelps(ref lexer);
                }
                else if (section.Equals("SOCIALS", StringComparison.OrdinalIgnoreCase))
                {
                    LoadSocials(ref lexer);
                }
                else
                {
                    throw Error(ref lexer, $"Unknown section '#{section.ToString()}'.");
                }
            }
        }

        public AreaFile Build()
        {
            AttachResets();
            ApplyDoorResets();
            ResolveMobProgs();

            return new AreaFile
            {
                Header = _header ?? SynthesizeHeader(),
                Flavor = _flavor,
                Mobiles = _mobiles,
                Objects = _objects,
                Rooms = _rooms,
                Shops = _shops,
                MobProgs = _mobProgs,
                Specials = _specials,
                Helps = _helps,
                Socials = _socials,
                OrphanResets = _orphanResets,
                OrphanDoorResets = _orphanDoorResets,
            };
        }

        private void ParseAreaData(ref AreaSpanLexer lexer)
        {
            RequireNoHeader(ref lexer);
            _flavor = AreaFlavor.Rot14;

            string name = "New Area";
            string builders = "";
            string credits = "";
            int security = 9;
            int minVnum = 0;
            int maxVnum = 0;

            while (true)
            {
                ReadOnlySpan<char> key = lexer.ReadWordSpan();
                if (key.Equals("End", StringComparison.OrdinalIgnoreCase))
                {
                    break;
                }

                if (key.Equals("Name", StringComparison.OrdinalIgnoreCase))
                {
                    name = ReadString(ref lexer);
                }
                else if (key.Equals("Builders", StringComparison.OrdinalIgnoreCase))
                {
                    builders = ReadString(ref lexer);
                }
                else if (key.Equals("Credits", StringComparison.OrdinalIgnoreCase))
                {
                    credits = ReadString(ref lexer);
                }
                else if (key.Equals("Security", StringComparison.OrdinalIgnoreCase))
                {
                    security = lexer.ReadNumber();
                }
                else if (key.Equals("VNUMs", StringComparison.OrdinalIgnoreCase))
                {
                    minVnum = lexer.ReadNumber();
                    maxVnum = lexer.ReadNumber();
                }
                else
                {
                    throw Error(ref lexer, $"Unknown #AREADATA key '{key.ToString()}'.");
                }
            }

            _header = new AreaHeader
            {
                FileName = _sourceName,
                Name = name,
                Builders = builders,
                Credits = credits,
                Security = security,
                MinVnum = minVnum,
                MaxVnum = maxVnum,
            };
        }

        private void ParseLegacyArea(ref AreaSpanLexer lexer)
        {
            RequireNoHeader(ref lexer);

            ReadOnlySpan<char> formatString = lexer.ReadTildeString();
            _flavor = Rom24Normalizer.DetectFlavor(formatString);
            string fileName = ReadString(ref lexer);
            string name = ReadString(ref lexer);
            string credits = ReadString(ref lexer);
            int minVnum = lexer.ReadNumber();
            int maxVnum = lexer.ReadNumber();

            _header = new AreaHeader
            {
                FileName = fileName,
                Name = name,
                Builders = "None",
                Credits = credits,
                Security = 9,
                MinVnum = minVnum,
                MaxVnum = maxVnum,
            };
        }

        private void ParseMobiles(ref AreaSpanLexer lexer)
        {
            RequireHeader(ref lexer);

            while (true)
            {
                ExpectHash(ref lexer);
                int vnum = lexer.ReadNumber();
                if (vnum == 0)
                {
                    break;
                }

                if (_mobilesByVnum.ContainsKey(vnum))
                {
                    throw Error(ref lexer, $"Duplicate mobile vnum {vnum}.");
                }

                string playerName = ReadString(ref lexer);
                string shortDescr = ReadString(ref lexer);
                string longDescr = UpperFirst(ReadString(ref lexer));
                string description = UpperFirst(ReadString(ref lexer));
                int race = AreaLookups.LookupRace(ReadString(ref lexer));
                RaceEntry raceEntry = AreaLookups.GetRace(race);

                ulong act = lexer.ReadFlag() | (ulong)ActFlags.IsNpc | (ulong)raceEntry.Act;
                ulong affected = lexer.ReadFlag() | (ulong)raceEntry.Affected;
                ulong shielded = lexer.ReadFlag() | (ulong)raceEntry.Shielded;
                int alignment = lexer.ReadNumber();
                int group = lexer.ReadNumber();
                int level = lexer.ReadNumber();
                int hitRoll = lexer.ReadNumber();
                DiceRoll hit = ReadDice(ref lexer);
                DiceRoll mana = ReadDice(ref lexer);
                DiceRoll damage = ReadDice(ref lexer);
                int damageType = AreaLookups.LookupAttackType(ReadWord(ref lexer));

                int[] armorClass = new int[MobileData.ArmorClassCount];
                for (int i = 0; i < armorClass.Length; i++)
                {
                    armorClass[i] = lexer.ReadNumber() * 10;
                }

                ulong offense = lexer.ReadFlag() | (ulong)raceEntry.Offense;
                ulong immunity = lexer.ReadFlag() | (ulong)raceEntry.Immunity;
                ulong resistance = lexer.ReadFlag() | (ulong)raceEntry.Resistance;
                ulong vulnerability = lexer.ReadFlag() | (ulong)raceEntry.Vulnerability;
                int startPosition = AreaLookups.LookupPosition(ReadWord(ref lexer));
                int defaultPosition = AreaLookups.LookupPosition(ReadWord(ref lexer));
                int sex = AreaLookups.LookupSex(ReadWord(ref lexer));
                long wealth = lexer.ReadNumber();
                ulong form = lexer.ReadFlag() | (ulong)raceEntry.Form;
                ulong parts = lexer.ReadFlag() | (ulong)raceEntry.Parts;
                int size = AreaLookups.LookupSize(ReadWord(ref lexer));
                string material = ReadWord(ref lexer);

                var mob = new MobileData
                {
                    Vnum = vnum,
                    PlayerName = playerName,
                    ShortDescription = shortDescr,
                    LongDescription = longDescr,
                    Description = description,
                    Race = race,
                    Act = (ActFlags)act,
                    AffectedBy = (AffectedBy)affected,
                    ShieldedBy = (ShieldFlags)shielded,
                    Alignment = alignment,
                    Group = group,
                    Level = level,
                    HitRoll = hitRoll,
                    Hit = hit,
                    Mana = mana,
                    Damage = damage,
                    DamageType = damageType,
                    ArmorClass = armorClass,
                    Offense = (OffenseFlags)offense,
                    Immunity = (ImmunityFlags)immunity,
                    Resistance = (ResistanceFlags)resistance,
                    Vulnerability = (VulnerabilityFlags)vulnerability,
                    StartPosition = startPosition,
                    DefaultPosition = defaultPosition,
                    Sex = sex,
                    Wealth = wealth,
                    Form = (FormFlags)form,
                    Parts = (PartFlags)parts,
                    Size = size,
                    Material = material,
                    NewFormat = true,
                };

                mob = ParseMobileBlocks(ref lexer, mob);

                _mobiles.Add(mob);
                _mobilesByVnum.Add(vnum, mob);
            }
        }

        private MobileData ParseMobileBlocks(ref AreaSpanLexer lexer, MobileData mob)
        {
            while (true)
            {
                char letter = lexer.ReadLetter();

                if (letter == 'F')
                {
                    ReadOnlySpan<char> field = lexer.ReadWordSpan();
                    ulong flags = lexer.ReadFlag();
                    mob = RemoveMobileFlag(ref lexer, mob, field, flags);
                }
                else if (letter == 'D')
                {
                    mob = mob with { DeathDescription = ReadString(ref lexer) };
                }
                else if (letter == 'T')
                {
                    mob = mob with { SayDescription = UpperFirst(ReadString(ref lexer)) };
                }
                else if (letter == 'M')
                {
                    MobProgTrigger trigger = AreaLookups.LookupTrigger(lexer.ReadWordSpan());
                    if (trigger == MobProgTrigger.None)
                    {
                        throw Error(ref lexer, "Unknown MobProg trigger.");
                    }

                    int vnum = lexer.ReadNumber();
                    string phrase = ReadString(ref lexer);

                    // db2.c prepends each binding, so the last record runs first.
                    mob.MobProgs.Insert(0, new MobProgBinding
                    {
                        Trigger = trigger,
                        Vnum = vnum,
                        Phrase = phrase,
                    });
                    mob = mob with { MobProgFlags = mob.MobProgFlags | trigger };
                }
                else
                {
                    lexer.PushBack(letter);
                    return mob;
                }
            }
        }

        private MobileData RemoveMobileFlag(
            ref AreaSpanLexer lexer,
            MobileData mob,
            ReadOnlySpan<char> field,
            ulong flags)
        {
            if (MatchesField(field, "act"))
            {
                return mob with { Act = (ActFlags)((ulong)mob.Act & ~flags) };
            }

            if (MatchesField(field, "aff"))
            {
                return mob with { AffectedBy = (AffectedBy)((ulong)mob.AffectedBy & ~flags) };
            }

            if (MatchesField(field, "shd"))
            {
                return mob with { ShieldedBy = (ShieldFlags)((ulong)mob.ShieldedBy & ~flags) };
            }

            if (MatchesField(field, "off"))
            {
                return mob with { Offense = (OffenseFlags)((ulong)mob.Offense & ~flags) };
            }

            if (MatchesField(field, "imm"))
            {
                return mob with { Immunity = (ImmunityFlags)((ulong)mob.Immunity & ~flags) };
            }

            if (MatchesField(field, "res"))
            {
                return mob with { Resistance = (ResistanceFlags)((ulong)mob.Resistance & ~flags) };
            }

            if (MatchesField(field, "vul"))
            {
                return mob with { Vulnerability = (VulnerabilityFlags)((ulong)mob.Vulnerability & ~flags) };
            }

            if (MatchesField(field, "for"))
            {
                return mob with { Form = (FormFlags)((ulong)mob.Form & ~flags) };
            }

            if (MatchesField(field, "par"))
            {
                return mob with { Parts = (PartFlags)((ulong)mob.Parts & ~flags) };
            }

            throw Error(ref lexer, $"Unknown mobile flag field '{field.ToString()}'.");
        }

        private void ParseOldMobiles(ref AreaSpanLexer lexer)
        {
            RequireHeader(ref lexer);

            while (true)
            {
                ExpectHash(ref lexer);
                int vnum = lexer.ReadNumber();
                if (vnum == 0)
                {
                    break;
                }

                if (_mobilesByVnum.ContainsKey(vnum))
                {
                    throw Error(ref lexer, $"Duplicate mobile vnum {vnum}.");
                }

                string playerName = ReadString(ref lexer);
                string shortDescr = ReadString(ref lexer);
                string longDescr = UpperFirst(ReadString(ref lexer));
                string description = UpperFirst(ReadString(ref lexer));

                ulong act = lexer.ReadFlag() | (ulong)ActFlags.IsNpc;
                ulong affected = lexer.ReadFlag();
                int alignment = lexer.ReadNumber();

                char sentinel = lexer.ReadLetter();
                if (sentinel is not ('S' or 's'))
                {
                    throw Error(ref lexer, "Legacy mobile is missing the 'S' sentinel.");
                }

                int level = lexer.ReadNumber();

                if (level < 0 || level > MaxLegacyMobileLevel)
                {
                    throw Error(ref lexer, $"Legacy mobile level {level} is out of range.");
                }

                // Unused stat block: three numbers, then d N + N and N d N + N.
                _ = lexer.ReadNumber();
                _ = lexer.ReadNumber();
                _ = lexer.ReadNumber();
                ExpectLetter(ref lexer, 'd', "legacy stat block");
                _ = lexer.ReadNumber();
                ExpectLetter(ref lexer, '+', "legacy stat block");
                _ = lexer.ReadNumber();
                _ = lexer.ReadNumber();
                ExpectLetter(ref lexer, 'd', "legacy stat block");
                _ = lexer.ReadNumber();
                ExpectLetter(ref lexer, '+', "legacy stat block");
                _ = lexer.ReadNumber();

                long wealth = lexer.ReadNumber() / 20;
                _ = lexer.ReadNumber(); // Experience, unused.
                int startPosition = lexer.ReadNumber();
                int defaultPosition = lexer.ReadNumber();
                int sex = lexer.ReadNumber();

                if (startPosition < PositionSleeping)
                {
                    startPosition = PositionStanding;
                }

                if (defaultPosition < PositionSleeping)
                {
                    defaultPosition = PositionStanding;
                }

                ReadOnlySpan<char> firstKeyword = FirstWord(playerName);
                int race = AreaLookups.LookupRace(firstKeyword);
                OffenseFlags offense;
                ImmunityFlags immunity;
                ResistanceFlags resistance;
                VulnerabilityFlags vulnerability;
                FormFlags form;
                PartFlags parts;

                if (firstKeyword.IsEmpty || race == 0)
                {
                    race = AreaLookups.HumanRace;
                    offense = OffenseFlags.Dodge | OffenseFlags.Disarm | OffenseFlags.Trip | OffenseFlags.AssistVnum;
                    immunity = ImmunityFlags.None;
                    resistance = ResistanceFlags.None;
                    vulnerability = VulnerabilityFlags.None;
                    form = FormFlags.Edible | FormFlags.Sentient | FormFlags.Biped | FormFlags.Mammal;
                    parts = PartFlags.Head | PartFlags.Arms | PartFlags.Legs | PartFlags.Heart | PartFlags.Brains | PartFlags.Guts;
                }
                else
                {
                    RaceEntry raceEntry = AreaLookups.GetRace(race);
                    offense = OffenseFlags.Dodge | OffenseFlags.Disarm | OffenseFlags.Trip | OffenseFlags.AssistRace | raceEntry.Offense;
                    immunity = raceEntry.Immunity;
                    resistance = raceEntry.Resistance;
                    vulnerability = raceEntry.Vulnerability;
                    form = raceEntry.Form;
                    parts = raceEntry.Parts;
                }

                // convert_mobile in db2.c derives the modern dice and armor class.
                int type = level * level * 27 / 40;
                int number = Math.Min((type / 40) + 1, 10);
                type = Math.Max(2, type / number);
                int bonus = Math.Max(0, (level * (8 + level) * 9 / 10) - (number * type));
                DiceRoll hit = new(number, type, bonus);

                DiceRoll mana = new(level, 10, 100);

                type = level * 7 / 4;
                number = Math.Min((type / 8) + 1, 5);
                type = Math.Max(2, type / number);
                bonus = Math.Max(0, (level * 9 / 4) - (number * type));
                DiceRoll damage = new(number, type, bonus);

                // number_range(1,4) in C. A load-time random makes boot irreproducible and
                // unseedable, so the record's own vnum picks among the three types instead; the
                // spread across vnums is even, which is what the range gave.
                int damageType = (vnum % 3) switch
                {
                    0 => 3,  // slash
                    1 => 7,  // pound
                    _ => 11, // pierce
                };

                int[] armorClass =
                [
                    Interpolate(level, 100, -100),
                    Interpolate(level, 100, -100),
                    Interpolate(level, 100, -100),
                    Interpolate(level, 100, 0),
                ];

                var mob = new MobileData
                {
                    Vnum = vnum,
                    PlayerName = playerName,
                    ShortDescription = shortDescr,
                    LongDescription = longDescr,
                    Description = description,
                    Race = race,
                    Act = (ActFlags)(act | (ulong)ActFlags.Warrior),
                    AffectedBy = (AffectedBy)affected,
                    ShieldedBy = ShieldFlags.None,
                    Alignment = alignment,
                    Group = 0,
                    Level = level,
                    HitRoll = 0,
                    Hit = hit,
                    Mana = mana,
                    Damage = damage,
                    DamageType = damageType,
                    ArmorClass = armorClass,
                    Offense = offense,
                    Immunity = immunity,
                    Resistance = resistance,
                    Vulnerability = vulnerability,
                    StartPosition = startPosition,
                    DefaultPosition = defaultPosition,
                    Sex = sex,
                    Wealth = wealth / 100,
                    Form = form,
                    Parts = parts,
                    Size = SizeMedium,
                    Material = "none",
                    NewFormat = false,
                };

                _mobiles.Add(mob);
                _mobilesByVnum.Add(vnum, mob);
            }
        }

        private void ParseObjects(ref AreaSpanLexer lexer)
        {
            RequireHeader(ref lexer);

            while (true)
            {
                ExpectHash(ref lexer);
                int vnum = lexer.ReadNumber();
                if (vnum == 0)
                {
                    break;
                }

                if (_objectsByVnum.ContainsKey(vnum))
                {
                    throw Error(ref lexer, $"Duplicate object vnum {vnum}.");
                }

                string name = ReadString(ref lexer);
                string shortDescr = ReadString(ref lexer);
                string description = ReadString(ref lexer);
                string material = ReadString(ref lexer);
                int itemType = AreaLookups.LookupItemType(ReadWord(ref lexer));
                ulong extraFlags = lexer.ReadFlag();
                ulong wearFlags = lexer.ReadFlag();

                int[] value = ReadObjectValues(ref lexer, itemType);

                int level = lexer.ReadNumber();
                int weight = lexer.ReadNumber();
                int cost = lexer.ReadNumber();
                int condition = ReadCondition(ref lexer);

                List<AffectData> affects = [];
                List<ExtraDescription> extras = [];
                int clan = 0;
                int classNumber = 0;
                bool clanSeen = false;
                bool classSeen = false;

                while (true)
                {
                    char letter = lexer.ReadLetter();

                    if (letter == 'A')
                    {
                        affects.Add(new AffectData
                        {
                            Where = AffectWhere.Object,
                            Level = level,
                            Location = lexer.ReadNumber(),
                            Modifier = lexer.ReadNumber(),
                        });
                    }
                    else if (letter == 'F')
                    {
                        AffectWhere where = ReadAffectWhere(ref lexer);
                        int location = lexer.ReadNumber();
                        int modifier = lexer.ReadNumber();
                        ulong bitVector = lexer.ReadFlag();
                        affects.Add(new AffectData
                        {
                            Where = where,
                            Level = level,
                            Location = location,
                            Modifier = modifier,
                            BitVector = bitVector,
                        });
                    }
                    else if (letter == 'E')
                    {
                        extras.Add(new ExtraDescription
                        {
                            Keywords = ReadString(ref lexer),
                            Description = ReadString(ref lexer),
                        });
                    }
                    else if (letter == 'C')
                    {
                        if (clanSeen)
                        {
                            throw Error(ref lexer, $"Duplicate clan block on object {vnum}.");
                        }

                        clanSeen = true;
                        clan = AreaLookups.LookupClan(ReadString(ref lexer));

                        if (itemType == ItemArmor)
                        {
                            value[0] = 0;
                            value[1] = 0;
                            value[2] = 0;
                            value[3] = 0;
                            level = 1;
                            cost = 0;
                        }
                        else if (itemType == ItemWeapon)
                        {
                            value[1] = 1;
                            value[2] = 1;
                            level = 1;
                            cost = 0;
                        }
                    }
                    else if (letter == 'G')
                    {
                        if (classSeen)
                        {
                            throw Error(ref lexer, $"Duplicate class block on object {vnum}.");
                        }

                        classSeen = true;
                        classNumber = AreaLookups.LookupClass(ReadString(ref lexer));
                    }
                    else
                    {
                        lexer.PushBack(letter);
                        break;
                    }
                }

                var obj = new ObjectData
                {
                    Vnum = vnum,
                    Name = name,
                    ShortDescription = shortDescr,
                    Description = description,
                    Material = material,
                    ItemType = itemType,
                    ExtraFlags = (ExtraFlags)extraFlags,
                    WearFlags = (WearFlags)wearFlags,
                    Value = value,
                    Level = level,
                    Weight = weight,
                    Cost = cost,
                    Condition = condition,
                    Affects = affects,
                    ExtraDescriptions = extras,
                    Clan = clan,
                    Class = classNumber,
                    NewFormat = true,
                };

                _objects.Add(obj);
                _objectsByVnum.Add(vnum, obj);
            }
        }

        private int[] ReadObjectValues(ref AreaSpanLexer lexer, int itemType)
        {
            int[] value = new int[ObjectData.ValueCount];

            switch (itemType)
            {
                case ItemWeapon:
                    value[0] = AreaLookups.LookupWeaponType(ReadWord(ref lexer));
                    value[1] = lexer.ReadNumber();
                    value[2] = lexer.ReadNumber();
                    value[3] = AreaLookups.LookupAttackType(ReadWord(ref lexer));
                    value[4] = (int)lexer.ReadFlag();
                    break;

                case ItemContainer:
                case ItemPit:
                    value[0] = lexer.ReadNumber();
                    value[1] = (int)lexer.ReadFlag();
                    value[2] = lexer.ReadNumber();
                    value[3] = lexer.ReadNumber();
                    value[4] = lexer.ReadNumber();
                    break;

                case ItemDrinkCon:
                case ItemFountain:
                    value[0] = lexer.ReadNumber();
                    value[1] = lexer.ReadNumber();
                    value[2] = AreaLookups.LookupLiquid(ReadWord(ref lexer));
                    value[3] = lexer.ReadNumber();
                    value[4] = lexer.ReadNumber();
                    break;

                case ItemWand:
                case ItemStaff:
                    value[0] = lexer.ReadNumber();
                    value[1] = lexer.ReadNumber();
                    value[2] = lexer.ReadNumber();
                    value[3] = AreaLookups.LookupSkill(ReadWord(ref lexer));
                    value[4] = lexer.ReadNumber();
                    break;

                case ItemScroll:
                case ItemPotion:
                case ItemPill:
                    value[0] = lexer.ReadNumber();
                    value[1] = AreaLookups.LookupSkill(ReadWord(ref lexer));
                    value[2] = AreaLookups.LookupSkill(ReadWord(ref lexer));
                    value[3] = AreaLookups.LookupSkill(ReadWord(ref lexer));
                    value[4] = AreaLookups.LookupSkill(ReadWord(ref lexer));
                    break;

                default:
                    for (int i = 0; i < value.Length; i++)
                    {
                        value[i] = (int)lexer.ReadFlag();
                    }

                    break;
            }

            return value;
        }

        private void ParseOldObjects(ref AreaSpanLexer lexer)
        {
            RequireHeader(ref lexer);

            // Parse the file columns only; convert_objects/convert_object run
            // during Phase 2.4 world assembly.
            while (true)
            {
                ExpectHash(ref lexer);
                int vnum = lexer.ReadNumber();
                if (vnum == 0)
                {
                    break;
                }

                if (_objectsByVnum.ContainsKey(vnum))
                {
                    throw Error(ref lexer, $"Duplicate object vnum {vnum}.");
                }

                string name = ReadString(ref lexer);
                string shortDescr = LowerFirst(ReadString(ref lexer));
                string description = UpperFirst(ReadString(ref lexer));
                _ = ReadString(ref lexer); // Action description, discarded.

                int itemType = lexer.ReadNumber();
                ulong extraFlags = lexer.ReadFlag();
                ulong wearFlags = lexer.ReadFlag();

                int[] value = new int[ObjectData.ValueCount];
                value[0] = lexer.ReadNumber();
                value[1] = lexer.ReadNumber();
                value[2] = lexer.ReadNumber();
                value[3] = lexer.ReadNumber();
                value[4] = 0;

                int weight = lexer.ReadNumber();
                int cost = lexer.ReadNumber();
                _ = lexer.ReadNumber(); // Cost per day, discarded.

                if (itemType == ItemWeapon
                    && (IsName(name, "two") || IsName(name, "two-handed") || IsName(name, "claymore")))
                {
                    value[4] |= AreaLookups.TwoHandsWeaponFlag;
                }

                List<AffectData> affects = [];
                List<ExtraDescription> extras = [];

                while (true)
                {
                    char letter = lexer.ReadLetter();

                    if (letter == 'A')
                    {
                        affects.Add(new AffectData
                        {
                            Where = AffectWhere.Object,
                            Level = 20, // db.c uses a fixed level for legacy applies.
                            Location = lexer.ReadNumber(),
                            Modifier = lexer.ReadNumber(),
                        });
                    }
                    else if (letter == 'E')
                    {
                        extras.Add(new ExtraDescription
                        {
                            Keywords = ReadString(ref lexer),
                            Description = ReadString(ref lexer),
                        });
                    }
                    else
                    {
                        lexer.PushBack(letter);
                        break;
                    }
                }

                if (itemType == ItemArmor)
                {
                    value[1] = value[0];
                    value[2] = value[1];
                }

                switch (itemType)
                {
                    case ItemPill:
                    case ItemPotion:
                    case ItemScroll:
                        value[1] = AreaLookups.LookupSlot(value[1]);
                        value[2] = AreaLookups.LookupSlot(value[2]);
                        value[3] = AreaLookups.LookupSlot(value[3]);
                        value[4] = AreaLookups.LookupSlot(value[4]);
                        break;

                    case ItemStaff:
                    case ItemWand:
                        value[3] = AreaLookups.LookupSlot(value[3]);
                        break;
                }

                var obj = new ObjectData
                {
                    Vnum = vnum,
                    Name = name,
                    ShortDescription = shortDescr,
                    Description = description,
                    Material = "",
                    ItemType = itemType,
                    ExtraFlags = (ExtraFlags)extraFlags,
                    WearFlags = (WearFlags)wearFlags,
                    Value = value,
                    Level = 0,
                    Weight = weight,
                    Cost = cost,
                    Condition = 100,
                    Affects = affects,
                    ExtraDescriptions = extras,
                    NewFormat = false,
                };

                _objects.Add(obj);
                _objectsByVnum.Add(vnum, obj);
            }
        }

        private void ParseRooms(ref AreaSpanLexer lexer)
        {
            RequireHeader(ref lexer);

            while (true)
            {
                ExpectHash(ref lexer);
                int vnum = lexer.ReadNumber();
                if (vnum == 0)
                {
                    break;
                }

                if (_roomsByVnum.ContainsKey(vnum))
                {
                    throw Error(ref lexer, $"Duplicate room vnum {vnum}.");
                }

                string name = ReadString(ref lexer);
                string description = ReadString(ref lexer);
                _ = lexer.ReadNumber(); // Area number, discarded.
                ulong flags = lexer.ReadFlag();

                if (vnum is >= 2900 and < 3400)
                {
                    flags |= (ulong)RoomFlags.Law;
                }

                if (vnum is >= 20000 and < 21000)
                {
                    flags |= (ulong)RoomFlags.Nowhere;
                }

                int sectorType = lexer.ReadNumber();
                int healRate = 100;
                int manaRate = 100;
                int clan = 0;
                bool clanSeen = false;
                string? owner = null;
                DoorData?[] exits = new DoorData?[DoorCount];
                List<ExtraDescription> extras = [];

                while (true)
                {
                    char letter = lexer.ReadLetter();

                    if (letter == 'S')
                    {
                        break;
                    }

                    if (letter == 'H')
                    {
                        healRate = lexer.ReadNumber();
                    }
                    else if (letter == 'M')
                    {
                        manaRate = lexer.ReadNumber();
                    }
                    else if (letter == 'C')
                    {
                        if (clanSeen)
                        {
                            throw Error(ref lexer, $"Duplicate clan block on room {vnum}.");
                        }

                        clanSeen = true;
                        clan = AreaLookups.LookupClan(ReadString(ref lexer));
                    }
                    else if (letter == 'D')
                    {
                        int door = lexer.ReadNumber();
                        if (door < 0 || door >= DoorCount)
                        {
                            throw Error(ref lexer, $"Room {vnum} has bad door number {door}.");
                        }

                        string doorDescription = ReadString(ref lexer);
                        string doorKeywords = ReadString(ref lexer);
                        int locks = lexer.ReadNumber();
                        int key = lexer.ReadNumber();
                        int toVnum = lexer.ReadNumber();

                        exits[door] = new DoorData
                        {
                            Direction = door,
                            Keywords = doorKeywords,
                            Description = doorDescription,
                            ExitInfo = LockFlags(locks),
                            Key = key,
                            ToVnum = toVnum,
                        };
                    }
                    else if (letter == 'E')
                    {
                        extras.Add(new ExtraDescription
                        {
                            Keywords = ReadString(ref lexer),
                            Description = ReadString(ref lexer),
                        });
                    }
                    else if (letter == 'O')
                    {
                        if (owner is not null)
                        {
                            throw Error(ref lexer, $"Duplicate owner on room {vnum}.");
                        }

                        owner = ReadString(ref lexer);
                    }
                    else
                    {
                        throw Error(ref lexer, $"Room {vnum} has unknown block '{letter}'.");
                    }
                }

                var room = new RoomData
                {
                    Vnum = vnum,
                    Name = name,
                    Description = description,
                    Flags = (RoomFlags)flags,
                    SectorType = sectorType,
                    HealRate = healRate,
                    ManaRate = manaRate,
                    Clan = clan,
                    Owner = owner ?? "",
                    Exits = exits,
                    ExtraDescriptions = extras,
                };

                _rooms.Add(room);
                _roomsByVnum.Add(vnum, room);
            }
        }

        private void ParseResets(ref AreaSpanLexer lexer)
        {
            RequireHeader(ref lexer);

            int lastRoom = 0;
            int lastObj = 0;

            while (true)
            {
                char command = lexer.ReadLetter();
                if (command == 'S')
                {
                    break;
                }

                if (command == '*')
                {
                    lexer.ReadToEol();
                    continue;
                }

                _ = lexer.ReadNumber(); // if_flag, ignored.
                int arg1 = lexer.ReadNumber();
                int arg2 = lexer.ReadNumber();
                int arg3 = command is 'G' or 'R' ? 0 : lexer.ReadNumber();
                int arg4 = command is 'P' or 'M' ? lexer.ReadNumber() : 0;
                lexer.ReadToEol();

                var reset = new ResetData(command, arg1, arg2, arg3, arg4);
                int roomVnum;

                switch (command)
                {
                    case 'M':
                        roomVnum = arg3;
                        lastRoom = arg3;
                        break;

                    case 'O':
                        roomVnum = arg3;
                        lastObj = arg3;
                        break;

                    case 'P':
                        roomVnum = lastObj;
                        break;

                    case 'G':
                    case 'E':
                        roomVnum = lastRoom;
                        lastObj = lastRoom;
                        break;

                    case 'D':
                        if (arg2 < 0 || arg2 >= ResetDoorCount)
                        {
                            throw Error(ref lexer, $"'D' reset has bad door number {arg2}.");
                        }

                        _pendingDoorResets.Add((arg1, arg2, arg3));
                        continue; // Door resets adjust the door and are not stored in the room list.

                    case 'R':
                        if (arg2 < 0 || arg2 > 6)
                        {
                            throw Error(ref lexer, $"'R' reset has bad exit number {arg2}.");
                        }

                        roomVnum = arg1;
                        break;

                    default:
                        throw Error(ref lexer, $"Unknown reset command '{command}'.");
                }

                _pendingResets.Add((roomVnum, reset));
            }
        }

        private void ParseMobProgs(ref AreaSpanLexer lexer)
        {
            RequireHeader(ref lexer);

            while (true)
            {
                ExpectHash(ref lexer);
                int vnum = lexer.ReadNumber();
                if (vnum == 0)
                {
                    break;
                }

                if (_mobProgsByVnum.ContainsKey(vnum))
                {
                    throw Error(ref lexer, $"Duplicate MobProg vnum {vnum}.");
                }

                var prog = new MobProgData { Vnum = vnum, Source = ReadString(ref lexer) };
                _mobProgs.Add(prog);
                _mobProgsByVnum.Add(vnum, prog);
            }
        }

        private void ParseShops(ref AreaSpanLexer lexer)
        {
            RequireHeader(ref lexer);

            while (true)
            {
                int keeper = lexer.ReadNumber();
                if (keeper == 0)
                {
                    break;
                }

                int[] buyTypes = new int[ShopData.TradeTypeCount];
                for (int i = 0; i < buyTypes.Length; i++)
                {
                    buyTypes[i] = lexer.ReadNumber();
                }

                int profitBuy = lexer.ReadNumber();
                int profitSell = lexer.ReadNumber();
                int openHour = lexer.ReadNumber();
                int closeHour = lexer.ReadNumber();
                lexer.ReadToEol();

                _shops.Add(new ShopData
                {
                    Keeper = keeper,
                    BuyTypes = buyTypes,
                    ProfitBuy = profitBuy,
                    ProfitSell = profitSell,
                    OpenHour = openHour,
                    CloseHour = closeHour,
                });
            }
        }

        private void ParseSpecials(ref AreaSpanLexer lexer)
        {
            RequireHeader(ref lexer);

            while (true)
            {
                char letter = lexer.ReadLetter();

                if (letter == 'S')
                {
                    break;
                }

                if (letter == '*')
                {
                    lexer.ReadToEol();
                    continue;
                }

                if (letter != 'M')
                {
                    throw Error(ref lexer, $"'#SPECIALS' has unknown letter '{letter}'.");
                }

                int vnum = lexer.ReadNumber();
                string procedure = ReadWord(ref lexer);
                lexer.ReadToEol();
                _specials[vnum] = procedure;
            }
        }

        private void LoadHelps(ref AreaSpanLexer lexer)
        {
            while (true)
            {
                int level = lexer.ReadNumber();
                string keywords = lexer.ReadTildeString().ToString();

                if (keywords.Length > 0 && keywords[0] == '$')
                {
                    break;
                }

                string text = lexer.ReadTildeString().ToString();
                _helps.Add(new HelpData { Level = level, Keywords = keywords, Text = text });
            }
        }

        private void LoadSocials(ref AreaSpanLexer lexer)
        {
            while (true)
            {
                ReadOnlySpan<char> name = lexer.ReadWordSpan();

                if (name.SequenceEqual("#0"))
                {
                    break;
                }

                // Anything after the name on its line is discarded, matching the
                // fread_to_eol in load_socials.
                lexer.ReadToEol();

                string[] messages = new string[SocialFieldCount];
                bool truncated = false;

                for (int field = 0; field < SocialFieldCount; field++)
                {
                    messages[field] = "";

                    if (truncated)
                    {
                        continue;
                    }

                    ReadOnlySpan<char> line = lexer.ReadLineSpan().TrimEnd();

                    if (line.SequenceEqual("#"))
                    {
                        truncated = true;
                        continue;
                    }

                    if (!line.IsEmpty && !line.SequenceEqual("$"))
                    {
                        messages[field] = line.ToString();
                    }
                }

                _socials.Add(new SocialData
                {
                    Name = name.ToString(),
                    CharNoArg = messages[0],
                    OthersNoArg = messages[1],
                    CharFound = messages[2],
                    OthersFound = messages[3],
                    VictFound = messages[4],
                    CharNotFound = messages[5],
                    CharAuto = messages[6],
                    OthersAuto = messages[7],
                });
            }
        }


        private void AttachResets()
        {
            foreach ((int roomVnum, ResetData reset) in _pendingResets)
            {
                if (_roomsByVnum.TryGetValue(roomVnum, out RoomData? room))
                {
                    room.Resets.Add(reset);
                }
                else
                {
                    _orphanResets.Add(new OrphanReset(roomVnum, reset));
                }
            }
        }

        private void ApplyDoorResets()
        {
            foreach ((int roomVnum, int doorNumber, int lockState) in _pendingDoorResets)
            {
                if (!_roomsByVnum.TryGetValue(roomVnum, out RoomData? room))
                {
                    _orphanDoorResets.Add(new OrphanDoorReset(roomVnum, doorNumber, lockState));
                    continue;
                }

                DoorData? door = room.Exits[doorNumber];
                if (door is null || !door.ExitInfo.HasFlag(ExitFlags.IsDoor))
                {
                    throw new AreaFormatException(
                        $"Reset targets door {doorNumber} in room {roomVnum}, which is not a door.",
                        _sourceName,
                        1,
                        1);
                }

                ExitFlags added = lockState switch
                {
                    1 => ExitFlags.Closed,
                    2 => ExitFlags.Closed | ExitFlags.Locked,
                    _ => ExitFlags.None,
                };

                room.Exits[doorNumber] = door with { ExitInfo = door.ExitInfo | added };
            }
        }

        private void ResolveMobProgs()
        {
            foreach (MobileData mob in _mobiles)
            {
                for (int i = 0; i < mob.MobProgs.Count; i++)
                {
                    MobProgBinding binding = mob.MobProgs[i];
                    if (_mobProgsByVnum.TryGetValue(binding.Vnum, out MobProgData? code))
                    {
                        mob.MobProgs[i] = binding with { Code = code };
                    }
                }
            }
        }

        private AreaHeader SynthesizeHeader() => new()
        {
            FileName = _sourceName,
            Name = Path.GetFileNameWithoutExtension(_sourceName),
            Builders = "None",
        };

        private DiceRoll ReadDice(ref AreaSpanLexer lexer)
        {
            int count = lexer.ReadNumber();
            ExpectLetter(ref lexer, 'd', "dice");
            int sides = lexer.ReadNumber();
            ExpectLetter(ref lexer, '+', "dice");
            int bonus = lexer.ReadNumber();
            return new DiceRoll(count, sides, bonus);
        }

        private void ExpectLetter(ref AreaSpanLexer lexer, char expected, string context)
        {
            char actual = lexer.ReadLetter();
            if (char.ToLowerInvariant(actual) != char.ToLowerInvariant(expected))
            {
                throw Error(ref lexer, $"Expected '{expected}' in {context}, found '{actual}'.");
            }
        }

        private void ExpectHash(ref AreaSpanLexer lexer)
        {
            char marker = lexer.ReadLetter();
            if (marker != '#')
            {
                throw Error(ref lexer, $"Expected '#' before a record, found '{marker}'.");
            }
        }

        private int ReadCondition(ref AreaSpanLexer lexer) => lexer.ReadLetter() switch
        {
            'P' => 100,
            'G' => 90,
            'A' => 75,
            'W' => 50,
            'D' => 25,
            'B' => 10,
            'R' => 0,
            _ => 100,
        };

        private AffectWhere ReadAffectWhere(ref AreaSpanLexer lexer) => lexer.ReadLetter() switch
        {
            'A' => AffectWhere.Affects,
            'I' => AffectWhere.Immune,
            'R' => AffectWhere.Resist,
            'V' => AffectWhere.Vulnerable,
            'S' => AffectWhere.Shields,
            _ => throw Error(ref lexer, "Object 'F' block has an unknown affect target."),
        };

        private static ExitFlags LockFlags(int locks) => locks switch
        {
            1 => ExitFlags.IsDoor,
            2 => ExitFlags.IsDoor | ExitFlags.PickProof,
            3 => ExitFlags.IsDoor | ExitFlags.NoPass,
            4 => ExitFlags.IsDoor | ExitFlags.NoPass | ExitFlags.PickProof,
            _ => ExitFlags.None,
        };

        private static int Interpolate(int level, int value00, int value32)
            => value00 + (level * (value32 - value00) / 32);

        private static bool MatchesField(ReadOnlySpan<char> field, string name)
            => name.AsSpan().StartsWith(field, StringComparison.OrdinalIgnoreCase);

        private static bool IsName(string keywords, string name)
        {
            ReadOnlySpan<char> remaining = keywords;
            while (!remaining.IsEmpty)
            {
                remaining = remaining.TrimStart();
                if (remaining.IsEmpty)
                {
                    break;
                }

                int end = remaining.IndexOfAny(Separators);
                ReadOnlySpan<char> word = end < 0 ? remaining : remaining[..end];
                if (word.StartsWith(name, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }

                remaining = end < 0 ? default : remaining[(end + 1)..];
            }

            return false;
        }

        private static ReadOnlySpan<char> FirstWord(string text)
        {
            ReadOnlySpan<char> remaining = text.AsSpan().TrimStart();
            int end = remaining.IndexOfAny(Separators);
            return end < 0 ? remaining : remaining[..end];
        }

        private static string ReadString(ref AreaSpanLexer lexer) => lexer.ReadTildeString().ToString();

        private static string ReadWord(ref AreaSpanLexer lexer) => lexer.ReadWordSpan().ToString();

        private static string UpperFirst(string text)
        {
            if (text.Length == 0)
            {
                return text;
            }

            return string.Create(text.Length, text, static (span, source) =>
            {
                source.AsSpan().CopyTo(span);
                span[0] = char.ToUpperInvariant(span[0]);
            });
        }

        private static string LowerFirst(string text)
        {
            if (text.Length == 0)
            {
                return text;
            }

            return string.Create(text.Length, text, static (span, source) =>
            {
                source.AsSpan().CopyTo(span);
                span[0] = char.ToLowerInvariant(span[0]);
            });
        }

        private void RequireHeader(ref AreaSpanLexer lexer)
        {
            if (_header is null)
            {
                throw Error(ref lexer, "Section appears before the area header.");
            }
        }

        private void RequireNoHeader(ref AreaSpanLexer lexer)
        {
            if (_header is not null)
            {
                throw Error(ref lexer, "Area header appears more than once.");
            }
        }

        private AreaFormatException Error(ref AreaSpanLexer lexer, string message)
            => new(message, _sourceName, lexer.Line, lexer.Column);
    }
}
