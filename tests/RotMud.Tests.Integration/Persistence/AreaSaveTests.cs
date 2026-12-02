// Ported from RoT 1.4 (rot14-src/src/olc_save.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using Microsoft.Extensions.Logging.Abstractions;
using RotMud.Commands.Interp;
using RotMud.Commands.Olc;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.IO.Area;
using RotMud.Server.Persistence;
using Xunit;

namespace RotMud.Tests.Integration;

/// <summary>
/// The area writer and the <c>asave</c> row that calls it: what the file says, and whether an
/// area survives being written, read back, and written again.
/// </summary>
/// <remarks>
/// The corpus half loads every file the shipped <c>area.lst</c> lists, writes it, reads that
/// text back, and compares the two loads record by record. A section the writer drops, or a
/// column it spells differently from what <see cref="AreaLoader"/> accepts, shows up there
/// rather than on a builder's disk.
/// </remarks>
[Collection("Sqlite")]
[Trait("Suite", "Integration")]
[Trait("Speed", "Fast")]
public class AreaSaveTests
{
    [Fact]
    public void Write_EmitsEverySectionInTheSourceOrder()
    {
        Area area = BuildTestArea();

        string text = AreaWriter.Write(area);

        Assert.StartsWith("#AREADATA\nName The Test Area~\n", text, StringComparison.Ordinal);
        Assert.Contains("VNUMs 3000 3999\nCredits Nobody~\nSecurity 1\nEnd\n", text, StringComparison.Ordinal);

        int mobiles = text.IndexOf("#MOBILES", StringComparison.Ordinal);
        int objects = text.IndexOf("#OBJECTS", StringComparison.Ordinal);
        int rooms = text.IndexOf("#ROOMS", StringComparison.Ordinal);
        int specials = text.IndexOf("#SPECIALS", StringComparison.Ordinal);
        int resets = text.IndexOf("#RESETS", StringComparison.Ordinal);
        int shops = text.IndexOf("#SHOPS", StringComparison.Ordinal);
        int mobprogs = text.IndexOf("#MOBPROGS", StringComparison.Ordinal);
        int end = text.IndexOf("#$\n", StringComparison.Ordinal);

        Assert.True(mobiles < objects, "mobiles precede objects");
        Assert.True(objects < rooms, "objects precede rooms");
        Assert.True(rooms < specials, "rooms precede specials");
        Assert.True(specials < resets, "specials precede resets");
        Assert.True(resets < shops, "resets precede shops");
        Assert.True(shops < mobprogs, "shops precede MobProgs");
        Assert.True(mobprogs < end, "the file ends with the terminator");
    }

    [Fact]
    public void Write_MobileCarriesItsFlagsAndTakesBackTheRaceBitsItDoesNotWant()
    {
        Area area = BuildTestArea();

        string text = AreaWriter.Write(area);

        // An elf grants affected_by 'J' and vulnerability 'Z' (vuln_flags 'Z' is a real bit),
        // and this mobile wants neither, so both come back as F lines.
        Assert.Contains("elf~\n", text, StringComparison.Ordinal);
        Assert.Contains("F aff J\n", text, StringComparison.Ordinal);
        Assert.Contains("crusader~\n", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Write_LightKeepsItsRawDurationInsteadOfTheSourcesBackstop()
    {
        Area lightArea = BuildTestArea();
        lightArea.Objects.Add(new ObjectData
        {
            Vnum = 3007,
            Name = "lantern",
            ShortDescription = "a lantern",
            Description = "A lantern hangs here.",
            Material = "brass",
            ItemType = ItemTypes.Light,
            Value = [0, 0, 0, 0, 0],
        });

        string text = AreaWriter.Write(lightArea);

        Assert.Contains("light 0 0\n0 0 0 0 0\n0 0 0 P\n", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Write_RoomWritesTheDoorColumnsTheLoaderReads()
    {
        Area area = BuildTestArea();

        string text = AreaWriter.Write(area);

        Assert.Contains("D2\nA heavy oak door.~\ndoor oak~\n2 3006 3002\n", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Write_ClosedDoorAlsoBecomesADoorReset()
    {
        Area area = BuildTestArea();

        string text = AreaWriter.Write(area);

        Assert.Contains("#RESETS\nD 0 3001 2 1\n", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Write_ListsTheFiveFixedEntriesThenTheAreas()
    {
        string text = AreaWriter.WriteAreaList([BuildTestArea()]);

        Assert.Equal(
            "help.are\nsocial.are\nrot.are\ngroup.are\nolc.hlp\ntest.are\n$\n",
            text.Replace("\r\n", "\n", StringComparison.Ordinal));
    }

    [Fact]
    public void Load_ReadsBackEverythingTheFixtureWriterWrote()
    {
        Area area = BuildTestArea();
        AreaFile first = Load(AreaWriter.Write(area), "test.are");

        Assert.Equal("The Test Area", first.Header.Name);
        Assert.Equal(3000, first.Header.MinVnum);
        Assert.Equal(1, first.Header.Security);

        MobileData mob = Assert.Single(first.Mobiles);
        Assert.Equal("elf", Races.NameOf(mob.Race));
        Assert.Equal((ulong)0, (ulong)mob.AffectedBy);
        Assert.Equal((ulong)1UL << 25, (ulong)mob.Vulnerability);
        Assert.Equal([-10, -20, -30, -40], mob.ArmorClass);
        Assert.Equal("brass", mob.Material);

        ObjectData sword = Assert.Single(first.Objects);
        Assert.Equal(ItemTypes.Weapon, sword.ItemType);
        Assert.Equal([1, 2, 6, 3, 0], sword.Value);
        Assert.Equal(50, sword.Weight);
        Assert.Equal(1UL, (ulong)sword.WearFlags);
        Assert.Equal(100, sword.Condition);
        Assert.Equal("steel", sword.Material);
        Assert.Equal("blade sword", Assert.Single(sword.ExtraDescriptions).Keywords);

        RoomData room = first.Rooms[0];
        Assert.Equal(1, room.HealRate);
        Assert.Equal(2, room.ManaRate);
        Assert.Equal("Tester", room.Owner);

        DoorData door = Assert.IsType<DoorData>(room.Exits[2]);
        Assert.Equal(3002, door.ToVnum);
        Assert.Equal(3006, door.Key);
        Assert.Equal(
            ExitFlags.IsDoor | ExitFlags.Closed | ExitFlags.PickProof,
            door.ExitInfo);
    }

    [Fact]
    public void Write_AWeaponValueOfMinusOneStaysADecimal()
    {
        Area area = BuildTestArea();
        area.Objects[0].Value[4] = -1;

        string text = AreaWriter.Write(area);

        // Widening the slot to a flag vector would write 32 letters, and the loader would read
        // back a different weapon.
        Assert.Contains(" -1\n", text, StringComparison.Ordinal);
        Assert.Equal(-1, Load(text, "test.are").Objects[0].Value[4]);
    }

    [Fact]
    public void Write_ObjectKeepsTheClanAndClassBlocksTheSourceWriterDrops()
    {
        Area area = BuildTestArea();
        area.Objects.Add(new ObjectData
        {
            Vnum = 3008,
            Name = "token clan",
            ShortDescription = "a clan token",
            Description = "A clan token lies here.",
            ItemType = ItemTypes.Trash,
            Clan = 14,
            Class = 1,
        });

        string text = AreaWriter.Write(area);
        Assert.Contains("C rot~\nG cleric~\n", text, StringComparison.Ordinal);

        ObjectData token = Load(text, "test.are").Objects[1];
        Assert.Equal(14, token.Clan);
        Assert.Equal(1, token.Class);
    }

    [Fact]
    public void Load_EveryCorpusAreaSurvivesAWriteAndAReadBack()
    {
        IReadOnlyList<AreaFile> files = AreaCorpusLoader.LoadDirectory(CorpusAreaDirectory());

        Assert.NotEmpty(files);

        foreach (AreaFile first in files)
        {
            string file = Path.GetFileName(first.Header.FileName);
            AreaFile second = Load(AreaWriter.Write(ToArea(first)), file);

            AssertSame(first, second, file);
        }
    }

    [Fact]
    public void Save_WithNoAreaDirectoryAnswersThatTheFilesAreNotAvailable()
    {
        Fixture f = new(withSaver: false);

        f.Command("asave world");

        Assert.Equal("Area files are not available here.\n", f.Output);
    }

    [Fact]
    public void Save_WithNoArgumentPrintsTheSyntaxTheSourcePrints()
    {
        Fixture f = new();

        f.Command("asave");

        Assert.Equal(
            "Syntax:\n" +
            "  asave <vnum>   - saves a particular area\n" +
            "  asave list     - saves the area.lst file\n" +
            "  asave area     - saves the area being edited\n" +
            "  asave changed  - saves all changed zones\n" +
            "  asave world    - saves the world! (db dump)\n" +
            "\n",
            f.Output);
        Assert.Empty(f.Saver.Saved);
    }

    [Fact]
    public void Save_WorldWritesTheListingAndEveryAreaTheBuilderOwns()
    {
        Fixture f = new();

        f.Command("asave world");

        Assert.Equal(1, f.Saver.Lists);
        Assert.Single(f.Saver.Saved);
        Assert.Equal("You saved the world.\n", f.Output);
    }

    [Fact]
    public void Save_NumberedAreaWritesThatAreaAndItsListing()
    {
        Fixture f = new();

        f.Command("asave 0");

        Assert.Equal(1, f.Saver.Lists);
        Assert.Same(f.Area, Assert.Single(f.Saver.Saved));
        Assert.Equal("Area saved.\n", f.Output);
    }

    [Fact]
    public void Save_NumberedAreaRefusesANonBuilderAndWritesNothing()
    {
        Fixture f = new(builders: "None", security: 2);
        f.Character.Security = 0;

        f.Command("asave 0");

        Assert.Equal("You are not a builder for this area.\n", f.Output);
        Assert.Empty(f.Saver.Saved);
    }

    [Fact]
    public void Save_NumberedAreaAnswersAnUnknownNumber()
    {
        Fixture f = new();

        f.Command("asave 1234");

        Assert.Equal("That area does not exist.\n", f.Output);
    }

    [Fact]
    public void Save_ChangedNamesTheZonesItWroteAndSaysNoneWhenNothingChanged()
    {
        Fixture f = new();

        f.Command("asave changed");
        Assert.Equal("Saved zones:\nNone.\n", f.Output);

        f.Sink.Reset();
        f.Area.Changed = true;
        f.Command("asave changed");

        Assert.Equal("Saved zones:\n           The Test Area - 'test.are'\n", f.Output);
        Assert.Single(f.Saver.Saved);
    }

    [Fact]
    public void Save_AreaNeedsAnOpenEditorUntilOneIsOpen()
    {
        Fixture f = new();

        f.Command("asave area");
        Assert.Equal(
            "You are not editing an area, therefore an area vnum is required.\n",
            f.Output);

        f.Sink.Reset();
        f.Session.Open(OlcState.Area, f.Area.Vnum);
        f.Command("asave area");

        Assert.Equal("Area saved.\n", f.Output);
        Assert.Single(f.Saver.Saved);
    }

    [Fact]
    public void Save_ReportsTheWriterFailureInsteadOfSuccess()
    {
        Fixture f = new();
        f.Saver.Failure = "Area save failed: disk is full";
        f.Session.Open(OlcState.Area, f.Area.Vnum);

        f.Command("asave area");

        Assert.Equal("Area save failed: disk is full\n", f.Output);
    }

    [Fact]
    public void Save_QueuesTheAreaTextAndTheWorkerWritesARow()
    {
        using TempDatabase database = new();
        AreaStore store = new(database.Database);
        AreaSaver saver = new(NullLogger<AreaSaver>.Instance);
        Area area = BuildTestArea();

        Assert.Null(saver.Save(area));
        Drain(saver, store);

        StoredArea document = Assert.Single(store.LoadAreas());
        Assert.Equal(area.Vnum, document.AreaVnum);
        Assert.Equal("test.are", document.FileName);
        Assert.StartsWith("#AREADATA\nName The Test Area~\n", document.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void SaveList_StoresTheListingAndReadsItBack()
    {
        using TempDatabase database = new();
        AreaStore store = new(database.Database);
        AreaSaver saver = new(NullLogger<AreaSaver>.Instance);
        Area area = BuildTestArea();

        Assert.Null(saver.SaveList([area]));
        Drain(saver, store);

        string? text = store.LoadList();

        Assert.NotNull(text);
        Assert.Equal(AreaWriter.WriteAreaList([area]), text);
        Assert.Contains("test.are", AreaCorpusLoader.ParseAreaList(text!), StringComparer.Ordinal);
    }

    [Fact]
    public void ParseAreaList_DropsARepeatedName()
    {
        IReadOnlyList<string> names = AreaCorpusLoader.ParseAreaList(
            "help.are\nlimbo.are\nhelp.are\n$");

        Assert.Equal(["help.are", "limbo.are"], names);
    }

    [Fact]
    public void Save_ReturnsARefusalWhenTheQueueIsClosed()
    {
        AreaSaver saver = new(NullLogger<AreaSaver>.Instance);

        saver.Complete();
        string? failure = saver.Save(BuildTestArea());

        Assert.NotNull(failure);
        Assert.Contains("shutting down", failure!, StringComparison.Ordinal);
    }

    [Fact]
    public void Overlay_ReplacesTheCorpusCopyWithTheStoredDocument()
    {
        using TempDatabase database = new();
        AreaStore store = new(database.Database);
        AreaFile corpus = Load(TestAreaText(), "test.are");
        string edited = TestAreaText().Replace(
            "The Test Room~\n",
            "The Renamed Room~\n",
            StringComparison.Ordinal);

        store.SaveArea(0, "test.are", edited);

        AreaFile applied = Assert.Single(AreaOverlay.Apply([corpus], store, NullLogger.Instance));

        Assert.True(applied.FromDatabase);
        Assert.Equal("The Renamed Room", applied.Rooms[0].Name);
    }

    [Fact]
    public void Overlay_KeepsTheHelpEntriesTheWriterDoesNotCarry()
    {
        using TempDatabase database = new();
        AreaStore store = new(database.Database);
        AreaFile corpus = Load(TestAreaText(), "test.are") with
        {
            Helps = [new HelpData { Level = -1, Keywords = "help", Text = "Body." }],
        };

        store.SaveArea(0, "test.are", TestAreaText());

        AreaFile applied = Assert.Single(AreaOverlay.Apply([corpus], store, NullLogger.Instance));

        Assert.True(applied.FromDatabase);
        Assert.Single(applied.Helps);
        Assert.Equal("help", applied.Helps[0].Keywords);
    }

    [Fact]
    public void Overlay_KeepsTheCorpusCopyWhenTheStoredDocumentDoesNotParse()
    {
        using TempDatabase database = new();
        AreaStore store = new(database.Database);
        AreaFile corpus = Load(TestAreaText(), "test.are");

        store.SaveArea(0, "test.are", "not an area at all");

        AreaFile kept = Assert.Single(AreaOverlay.Apply([corpus], store, NullLogger.Instance));

        Assert.False(kept.FromDatabase);
        Assert.Equal("The Test Area", kept.Header.Name);
    }

    [Fact]
    public void Overlay_IgnoresADocumentThatMatchesNoArea()
    {
        using TempDatabase database = new();
        AreaStore store = new(database.Database);
        AreaFile corpus = Load(TestAreaText(), "test.are");

        store.SaveArea(0, "elsewhere.are", TestAreaText());

        AreaFile kept = Assert.Single(AreaOverlay.Apply([corpus], store, NullLogger.Instance));

        Assert.False(kept.FromDatabase);
        Assert.Equal("The Test Area", kept.Header.Name);
    }

    [Fact]
    public void Overlay_LeavesTheCorpusAloneWhenNothingIsStored()
    {
        using TempDatabase database = new();
        AreaStore store = new(database.Database);
        AreaFile corpus = Load(TestAreaText(), "test.are");

        AreaFile kept = Assert.Single(AreaOverlay.Apply([corpus], store, NullLogger.Instance));

        Assert.False(kept.FromDatabase);
    }

    private static void Drain(AreaSaver saver, AreaStore store)
    {
        while (saver.TryRead(out AreaWork? work) && work is not null)
        {
            AreaSaver.Apply(work, store);
        }
    }

    /// <summary>Builds an area that touches every section the writer emits.</summary>
    /// <returns>The assembled area.</returns>
    private static Area BuildTestArea() => WorldAssembler.Assemble(
        [Load(TestAreaText(), "test.are")]).Areas[0];

    private static string TestAreaText() =>

            "#AREADATA\n" +
            "Name The Test Area~\n" +
            "Builders All~\n" +
            "VNUMs 3000 3999\n" +
            "Credits Nobody~\n" +
            "Security 1\n" +
            "End\n\n" +
            "#MOBILES\n" +
            "#3003\n" +
            "crusader guard~\n" +
            "the crusader~\n" +
            "A crusader stands here.~\n" +
            "A tall crusader watches the door.~\n" +
            "elf~\n" +
            "AB 0 0 0 0\n" +
            "10 0\n" +
            "5d12+20 1d6+2 1d4+1 punch\n" +
            "-1 -2 -3 -4\n" +
            "0 0 0 0\n" +
            "standing standing male 0\n" +
            "0 0 medium brass\n" +
            "F aff J\n" +
            "#0\n\n" +
            "#OBJECTS\n" +
            "#3004\n" +
            "sword long~\n" +
            "a long sword~\n" +
            "A long sword lies here.~\n" +
            "steel~\n" +
            "weapon 0 A\n" +
            "sword 2 6 slash 0\n" +
            "10 50 500 P\n" +
            "A\n" +
            "1 3\n" +
            "E\n" +
            "blade sword~\n" +
            "The blade is long and keen.~\n" +
            "#0\n\n" +
            "#ROOMS\n" +
            "#3001\n" +
            "The Test Room~\n" +
            "A plain room.~\n" +
            "0 0 0\n" +
            "D2\n" +
            "A heavy oak door.~\n" +
            "door oak~\n" +
            "2 3006 3002\n" +
            "M 2 H 1\n" +
            "O Tester~\n" +
            "S\n" +
            "#3002\n" +
            "The Other Room~\n" +
            "Another plain room.~\n" +
            "0 0 0\n" +
            "S\n" +
            "#0\n\n" +
            "#SPECIALS\n" +
            "M 3003 spec_guard\n" +
            "S\n\n" +
            "#RESETS\n" +
            "D 0 3001 2 1\n" +
            "M 0 3003 1 3001 0\n" +
            "O 0 3004 0 3001\n" +
            "S\n\n" +
            "#SHOPS\n" +
            "3003 5 9 0 0 0 120 90 6 20\n" +
            "0\n\n" +
            "#MOBPROGS\n" +
            "#3500\n" +
            "say hello~\n" +
            "#0\n\n" +
            "#$\n";

    private static AreaFile Load(string text, string name) => AreaLoader.Load(text, name);

    private static Area ToArea(AreaFile file) => WorldAssembler.Assemble([file]).Areas[0];

    /// <summary>Compares two loads of the same area, record by record.</summary>
    /// <param name="first">Load of the file on disk.</param>
    /// <param name="second">Load of the text the writer produced from <paramref name="first"/>.</param>
    /// <param name="file">File name, used in the failure message.</param>
    private static void AssertSame(AreaFile first, AreaFile second, string file)
    {
        Assert.Equal(first.Header.Name, second.Header.Name);
        Assert.Equal(first.Header.Builders, second.Header.Builders);
        Assert.Equal(first.Header.Credits, second.Header.Credits);
        Assert.Equal(first.Header.Security, second.Header.Security);
        Assert.Equal(first.Header.MinVnum, second.Header.MinVnum);
        Assert.Equal(first.Header.MaxVnum, second.Header.MaxVnum);

        Same(Digest(first.Mobiles), Digest(second.Mobiles), file, "mobiles");
        Same(Digest(first.Objects), Digest(second.Objects), file, "objects");
        Same(Digest(first.Rooms), Digest(second.Rooms), file, "rooms");
        Same(Digest(first.Shops), Digest(second.Shops), file, "shops");
        Same(Digest(first.MobProgs), Digest(second.MobProgs), file, "MobProgs");
        Same(
            string.Join('\n', first.Specials.OrderBy(pair => pair.Key).Select(pair => $"{pair.Key}={pair.Value}")),
            string.Join('\n', second.Specials.OrderBy(pair => pair.Key).Select(pair => $"{pair.Key}={pair.Value}")),
            file,
            "specials");
    }

    /// <summary>Compares one section's digest and names the section in the failure.</summary>
    /// <param name="expected">Digest of the file on disk.</param>
    /// <param name="actual">Digest of the text the writer produced.</param>
    /// <param name="file">File name.</param>
    /// <param name="section">Section name.</param>
    private static void Same(string expected, string actual, string file, string section) =>
        Assert.True(
            string.Equals(expected, actual, StringComparison.Ordinal),
            $"{file}: {section} changed across the write and read-back.");

    private static string Digest(List<MobileData> mobiles) =>
        string.Join('\n', mobiles.Select(mob => string.Join(
            '|',
            mob.Vnum,
            mob.PlayerName,
            mob.ShortDescription,
            mob.LongDescription,
            mob.Description,
            Races.NameOf(mob.Race),
            (ulong)mob.Act,
            (ulong)mob.AffectedBy,
            (ulong)mob.ShieldedBy,
            mob.Alignment,
            mob.Group,
            mob.Level,
            mob.HitRoll,
            mob.Hit,
            mob.Mana,
            mob.Damage,
            mob.DamageType,
            string.Join(',', mob.ArmorClass),
            (ulong)mob.Offense,
            (ulong)mob.Immunity,
            (ulong)mob.Resistance,
            (ulong)mob.Vulnerability,
            mob.StartPosition,
            mob.DefaultPosition,
            mob.Sex,
            mob.Wealth,
            (ulong)mob.Form,
            (ulong)mob.Parts,
            mob.Size,
            mob.Material,
            mob.DeathDescription,
            mob.SayDescription,
            string.Join(',', mob.MobProgs.Select(prog => $"{prog.Trigger}:{prog.Vnum}:{prog.Phrase}")))));

    private static string Digest(List<ObjectData> objects) =>
        string.Join('\n', objects.Select(item => string.Join(
            '|',
            item.Vnum,
            item.Name,
            item.ShortDescription,
            item.Description,
            item.Material,
            item.ItemType,
            (ulong)item.ExtraFlags,
            (ulong)item.WearFlags,
            string.Join(',', item.Value),
            item.Level,
            item.Weight,
            item.Cost,
            item.Condition,
            item.Clan,
            item.Class,
            string.Join(',', item.Affects.Select(affect =>
                $"{affect.Where}:{affect.Location}:{affect.Modifier}:{affect.BitVector}")),
            string.Join(',', item.ExtraDescriptions.Select(extra => $"{extra.Keywords}:{extra.Description}")))));

    private static string Digest(List<RoomData> rooms) =>
        string.Join('\n', rooms.Select(room => string.Join(
            '|',
            room.Vnum,
            room.Name,
            room.Description,
            (ulong)room.Flags,
            room.SectorType,
            room.HealRate,
            room.ManaRate,
            room.Clan,
            room.Owner,
            string.Join(',', room.Exits.Select(door => door is null
                ? "-"
                : $"{door.Direction}:{door.Description}:{door.Keywords}:{(ulong)door.ExitInfo}:{door.Key}:{door.ToVnum}")),
            string.Join(',', room.ExtraDescriptions.Select(extra => $"{extra.Keywords}:{extra.Description}")),
            string.Join(',', room.Resets.Select(reset =>
                $"{reset.Command}:{reset.Arg1}:{reset.Arg2}:{reset.Arg3}:{reset.Arg4}")))));

    private static string Digest(List<ShopData> shops) =>
        string.Join('\n', shops.Select(shop => string.Join(
            '|',
            shop.Keeper,
            string.Join(',', shop.BuyTypes),
            shop.ProfitBuy,
            shop.ProfitSell,
            shop.OpenHour,
            shop.CloseHour)));

    private static string Digest(List<MobProgData> progs) =>
        string.Join('\n', progs.Select(prog => $"{prog.Vnum}|{prog.Source}"));

    private static string CorpusAreaDirectory()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);

        while (directory is not null)
        {
            string candidate = Path.Combine(directory.FullName, "rot14-src", "area");

            if (File.Exists(Path.Combine(candidate, "area.lst")))
            {
                return candidate;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Could not find rot14-src/area/area.lst.");
    }

    /// <summary>An in-memory <see cref="IAreaSaver"/> that records what a command asked for.</summary>
    private sealed class RecordingSaver : IAreaSaver
    {
        public List<Area> Saved { get; } = [];

        public int Lists { get; private set; }

        public string? Failure { get; set; }

        public string? Save(Area area)
        {
            if (Failure is not null)
            {
                return Failure;
            }

            Saved.Add(area);
            return null;
        }

        public string? SaveList(IEnumerable<Area> areas)
        {
            Lists += 1;
            return Failure;
        }
    }

    private sealed class Fixture
    {
        public Fixture(string builders = "All", int security = 1, bool withSaver = true)
        {
            Area area = new(new AreaHeader
            {
                FileName = "test.are",
                Name = "The Test Area",
                MinVnum = 3000,
                MaxVnum = 3999,
                Builders = builders,
                Credits = "Nobody",
                Security = security,
            })
            {
                Rooms = [CommandFixtures.CreateRoomData(3001, "The Test Room")],
            };

            World = new MudWorld();
            World.AddArea(area);
            Area = area;

            Character = CommandFixtures.CreatePlayer(
                World, "Tester", World.GetRoom(3001)!, Levels.Immortal);

            Context = new CommandContext(
                Character,
                World,
                Sink,
                editor: Session,
                areas: withSaver ? Saver : null);
        }

        public MudWorld World { get; }

        public Area Area { get; }

        public Character Character { get; }

        public RecordingSink Sink { get; } = new();

        public RecordingSaver Saver { get; } = new();

        public OlcSession Session { get; } = new();

        public CommandContext Context { get; }

        public string Output => Sink.TextFor(Character);

        public void Command(string line) => new Interpreter().Execute(Context, line);
    }
}
