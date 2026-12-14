using System.Buffers;
using System.Collections.Frozen;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.IO.Area.Readers;
using RotMud.IO.Lexing;

namespace RotMud.IO.Area;

/// <summary>
/// Loads one ROT 1.4 <c>.are</c> file and normalizes ROM 2.4 flag semantics.
/// Section dispatch, field order, and the legacy conversions mirror
/// <c>boot_db</c>, <c>db2.c</c>, and the loaders in <c>rot14-src/src/db.c</c>.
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
        LoadContext context = new(sourceName);
        AreaSpanLexer lexer = new(text, sourceName);
        context.Parse(ref lexer);
        return Rom24Normalizer.Normalize(context.Build());
    }

    /// <summary>
    /// Accumulates every record of one file while the section readers run, then links the
    /// pending resets, doors, and MobProgs in <see cref="Build"/>.
    /// </summary>
    internal sealed class LoadContext
    {
        private static readonly SearchValues<char> Separators = SearchValues.Create(" \t\n\r\f\v");

        private static readonly FrozenDictionary<string, ISectionReader> SectionReaders =
            new Dictionary<string, ISectionReader>(StringComparer.OrdinalIgnoreCase)
            {
                ["AREADATA"] = new AreaDataReader(),
                ["AREA"] = new AreaDataReader(),
                ["MOBILES"] = new MobileReader(),
                ["MOBOLD"] = new MobileReader(),
                ["OBJECTS"] = new ObjectReader(),
                ["OBJOLD"] = new ObjectReader(),
                ["ROOMS"] = new RoomReader(),
                ["RESETS"] = new ResetReader(),
                ["MOBPROGS"] = new MobProgReader(),
                ["SHOPS"] = new ShopReader(),
                ["SPECIALS"] = new SpecialReader(),
                ["HELPS"] = new HelpReader(),
                ["SOCIALS"] = new SocialReader(),
            }.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

        private static readonly FrozenDictionary<string, ISectionReader>.AlternateLookup<ReadOnlySpan<char>> SectionLookup =
            SectionReaders.GetAlternateLookup<ReadOnlySpan<char>>();

        internal static IEnumerable<string> KnownSectionNames => SectionReaders.Keys;

        internal static bool Handles(ReadOnlySpan<char> section) => SectionLookup.ContainsKey(section);

        // The item codes and the two positions come from AreaLookups and Positions rather than
        // from private copies, so a correction to a shared table reaches the loader too.
        internal const int SizeMedium = 2;
        internal const int DoorCount = DoorData.DirectionCount;

        // convert_mobile squares the level to derive dice and armour class. A value this far
        // outside the game overflows the int arithmetic and hands DiceRoll a negative side count,
        // which throws a raw argument exception out of the loader.
        internal const int MaxLegacyMobileLevel = 1000;

        // load_socials reads one name then eight message lines per record.
        internal const int SocialFieldCount = 8;

        // load_resets applies door resets only to the six standard directions.
        internal const int ResetDoorCount = 6;

        internal readonly string _sourceName;
        internal readonly List<MobileData> _mobiles = [];
        internal readonly Dictionary<int, MobileData> _mobilesByVnum = [];
        internal readonly List<ObjectData> _objects = [];
        internal readonly Dictionary<int, ObjectData> _objectsByVnum = [];
        internal readonly List<RoomData> _rooms = [];
        internal readonly Dictionary<int, RoomData> _roomsByVnum = [];
        internal readonly List<ShopData> _shops = [];
        internal readonly List<MobProgData> _mobProgs = [];
        internal readonly Dictionary<int, MobProgData> _mobProgsByVnum = [];
        internal readonly Dictionary<int, string> _specials = [];
        internal readonly List<HelpData> _helps = [];
        internal readonly List<SocialData> _socials = [];
        internal readonly List<(int RoomVnum, ResetData Reset)> _pendingResets = [];
        internal readonly List<(int RoomVnum, int Door, int LockState)> _pendingDoorResets = [];
        internal readonly List<OrphanReset> _orphanResets = [];
        internal readonly List<OrphanDoorReset> _orphanDoorResets = [];

        internal AreaHeader? _header;
        internal AreaFlavor _flavor = AreaFlavor.Rot14;
        // Marked ROM headers already supported ROT-shaped mobile records; unmarked ROM omits shields.
        internal bool _romMobileLayout;

        /// <summary>Creates a context for one file.</summary>
        /// <param name="sourceName">File name used in diagnostics.</param>
        public LoadContext(string sourceName) => _sourceName = sourceName;

        /// <summary>Reads sections until the end marker, dispatching each to its reader.</summary>
        /// <param name="lexer">Cursor over the file; advanced to the terminating <c>$</c>.</param>
        /// <exception cref="AreaFormatException">A section marker or name is malformed.</exception>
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

                if (!SectionLookup.TryGetValue(section, out ISectionReader? reader))
                {
                    throw Error(ref lexer, $"Unknown section '#{section}'.");
                }

                reader.Read(section, ref lexer, this);
            }
        }

        /// <summary>Resolves the cross-record links and produces the assembled file.</summary>
        /// <returns>The file with resets, doors, and MobProgs attached to their owners.</returns>
        public AreaFile Build()
        {
            ResetReader.AttachResets(this);
            ResetReader.ApplyDoorResets(this);
            MobProgReader.ResolveMobProgs(this);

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





















        private AreaHeader SynthesizeHeader() => new()
        {
            FileName = _sourceName,
            Name = Path.GetFileNameWithoutExtension(_sourceName),
            Builders = "None",
        };

        internal DiceRoll ReadDice(ref AreaSpanLexer lexer)
        {
            int count = lexer.ReadNumber();
            ExpectLetter(ref lexer, 'd', "dice");
            int sides = lexer.ReadNumber();
            ExpectLetter(ref lexer, '+', "dice");
            int bonus = lexer.ReadNumber();
            return new DiceRoll(count, sides, bonus);
        }

        internal void ExpectLetter(ref AreaSpanLexer lexer, char expected, string context)
        {
            char actual = lexer.ReadLetter();
            if (char.ToLowerInvariant(actual) != char.ToLowerInvariant(expected))
            {
                throw Error(ref lexer, $"Expected '{expected}' in {context}, found '{actual}'.");
            }
        }

        internal void ExpectHash(ref AreaSpanLexer lexer)
        {
            char marker = lexer.ReadLetter();
            if (marker != '#')
            {
                throw Error(ref lexer, $"Expected '#' before a record, found '{marker}'.");
            }
        }

        internal static int ReadCondition(ref AreaSpanLexer lexer) => lexer.ReadLetter() switch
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

        internal AffectWhere ReadAffectWhere(ref AreaSpanLexer lexer) => lexer.ReadLetter() switch
        {
            'A' => AffectWhere.Affects,
            'I' => AffectWhere.Immune,
            'R' => AffectWhere.Resist,
            'V' => AffectWhere.Vulnerable,
            'S' => AffectWhere.Shields,
            _ => throw Error(ref lexer, "Object 'F' block has an unknown affect target."),
        };

        internal static ExitFlags LockFlags(int locks) => locks switch
        {
            1 => ExitFlags.IsDoor,
            2 => ExitFlags.IsDoor | ExitFlags.PickProof,
            3 => ExitFlags.IsDoor | ExitFlags.NoPass,
            4 => ExitFlags.IsDoor | ExitFlags.NoPass | ExitFlags.PickProof,
            _ => ExitFlags.None,
        };

        internal static int Interpolate(int level, int value00, int value32)
            => value00 + (level * (value32 - value00) / 32);

        internal static bool MatchesField(ReadOnlySpan<char> field, string name)
            => name.AsSpan().StartsWith(field, StringComparison.OrdinalIgnoreCase);

        internal static bool IsName(string keywords, string name)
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

        internal static ReadOnlySpan<char> FirstWord(string text)
        {
            ReadOnlySpan<char> remaining = text.AsSpan().TrimStart();
            int end = remaining.IndexOfAny(Separators);
            return end < 0 ? remaining : remaining[..end];
        }

        internal static string ReadString(ref AreaSpanLexer lexer) => lexer.ReadTildeString().ToString();

        internal static string ReadWord(ref AreaSpanLexer lexer) => lexer.ReadWordSpan().ToString();

        internal static string UpperFirst(string text)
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

        internal static string LowerFirst(string text)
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

        internal void RequireHeader(ref AreaSpanLexer lexer)
        {
            if (_header is null)
            {
                throw Error(ref lexer, "Section appears before the area header.");
            }
        }

        internal void RequireNoHeader(ref AreaSpanLexer lexer)
        {
            if (_header is not null)
            {
                throw Error(ref lexer, "Area header appears more than once.");
            }
        }

        internal AreaFormatException Error(ref AreaSpanLexer lexer, string message)
            => new(message, _sourceName, lexer.Line, lexer.Column);
    }
}
