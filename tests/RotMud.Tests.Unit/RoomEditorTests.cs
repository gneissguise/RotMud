// Ported from RoT 1.4 (rot14-src/src/olc_act.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Interp;
using RotMud.Commands.Olc;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests.Unit;

/// <summary>
/// The OLC room editor: <c>redit</c>, its fields, its doors, its extra descriptions, and
/// the reset list it attaches to the room.
/// </summary>
/// <remarks>
/// <para>
/// Every test drives <see cref="ModalInterpreters.Run"/> or a
/// <see cref="RoomEditor"/> handler directly, because the routing that puts the editor in
/// front of the game interpreter is covered by <see cref="OlcStackTests"/>.
/// </para>
/// <para>
/// Expected strings are the source's own, including their spacing, so a change to the
/// wording of <c>olc_act.c</c> shows up here as a failing assertion rather than as a quiet
/// drift.
/// </para>
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class RoomEditorTests
{
    [Fact]
    public void NameSetsTheRoomTitle()
    {
        Fixture f = new();

        Assert.Equal(OlcOutcome.Consumed, f.Run("name The Long Hall"));

        Assert.Equal("The Long Hall", f.Room.Name);
        Assert.Equal("Name set.\n\r", f.Output);
        Assert.True(f.Area.Changed);
    }

    [Fact]
    public void NameWithoutAnArgumentPrintsItsSyntax()
    {
        Fixture f = new();

        f.Run("name");

        Assert.Equal("Syntax:  name [name]\n\r", f.Output);
        Assert.Equal("The Test Room", f.Room.Name);
    }

    [Fact]
    public void HealAndManaSetTheirRates()
    {
        Fixture f = new();

        f.Run("heal 150");
        f.Run("mana 175");

        Assert.Equal(150, f.Room.HealRate);
        Assert.Equal(175, f.Room.ManaRate);
        Assert.Contains("Heal rate set.\n\r", f.Output, StringComparison.Ordinal);
        Assert.Contains("Mana rate set.\n\r", f.Output, StringComparison.Ordinal);
    }

    [Fact]
    public void ABadRatePrintsTheSourceSyntax()
    {
        Fixture f = new();

        f.Run("heal soon");
        f.Run("mana");

        Assert.Equal(100, f.Room.HealRate);
        Assert.Equal(
            "Syntax : heal <#xnumber>\n\rSyntax : mana <#xnumber>\n\r",
            f.Output);
    }

    [Fact]
    public void AnUnknownClanNameClearsTheClan()
    {
        Fixture f = new();

        f.Run("clan dragon");

        Assert.Equal(0, f.Room.Clan);
        Assert.Equal("Clan set.\n\r", f.Output);
    }

    [Fact]
    public void OwnerIsProperCased()
    {
        Fixture f = new();

        f.Run("owner   the steward's guild  ");

        Assert.Equal("The Steward's Guild", f.Room.Owner);
        Assert.Equal("Owner set.\n\r", f.Output);
    }

    [Fact]
    public void DescCapturesTextUntilTheTerminator()
    {
        Fixture f = new();

        f.Run("desc");

        Assert.True(f.Session.IsEditingText);

        f.Type("A vaulted hall of black stone.");
        f.Type("@");

        // string_append continues from the text already on the record.
        Assert.Equal("A plain room.\n\rA vaulted hall of black stone.\n\r", f.Room.Description);
        Assert.False(f.Session.IsEditingText);
    }

    [Fact]
    public void DescWithAnArgumentPrintsItsSyntax()
    {
        Fixture f = new();

        f.Run("desc now");

        Assert.Equal("Syntax:  desc\n\r", f.Output);
        Assert.False(f.Session.IsEditingText);
    }

    [Fact]
    public void FormatRewrapsTheDescription()
    {
        Fixture f = new();
        f.Room.Description = "a plain   sentence.and more";

        f.Run("format");

        Assert.Equal("A plain sentence.  And more", f.Room.Description.TrimEnd());
        Assert.Equal("String formatted.\n\r", f.Output);
    }

    [Fact]
    public void EdAddPutsTheNewDescriptionFirst()
    {
        Fixture f = new();
        f.Room.ExtraDescriptions.Add(new ExtraDescription { Keywords = "mural", Description = "Old.\n\r" });

        f.Run("ed add fresco");
        f.Type("A faded fresco.");
        f.Type("@");

        ExtraDescription first = f.Room.ExtraDescriptions[0];
        Assert.Equal("fresco", first.Keywords);
        Assert.Equal("A faded fresco.\n\r", first.Description);
        Assert.Equal("mural", f.Room.ExtraDescriptions[1].Keywords);
    }

    [Fact]
    public void EdEditAppendsToTheMatchingKeyword()
    {
        Fixture f = new();
        f.Room.ExtraDescriptions.Add(new ExtraDescription { Keywords = "mural", Description = "Old.\n\r" });

        f.Run("ed edit mural");
        f.Type("New.");
        f.Type("@");

        Assert.Equal("Old.\n\rNew.\n\r", f.Room.ExtraDescriptions[0].Description);
    }

    [Fact]
    public void EdDeleteRemovesTheMatch()
    {
        Fixture f = new();
        f.Room.ExtraDescriptions.Add(new ExtraDescription { Keywords = "mural", Description = "Old.\n\r" });

        f.Run("ed delete mural");

        Assert.Empty(f.Room.ExtraDescriptions);
        Assert.Equal("Extra description deleted.\n\r", f.Output);
    }

    [Fact]
    public void EdFormatRewrapsTheMatch()
    {
        Fixture f = new();
        f.Room.ExtraDescriptions.Add(new ExtraDescription { Keywords = "mural", Description = " a   mural. " });

        f.Run("ed format mural");

        Assert.Equal("A mural.", f.Room.ExtraDescriptions[0].Description.Trim());
        Assert.Equal("Extra description formatted.\n\r", f.Output);
    }

    [Fact]
    public void EdWithAnUnknownKeywordSaysSo()
    {
        Fixture f = new();

        f.Run("ed edit nothing");

        Assert.Equal("REdit:  Extra description keyword not found.\n\r", f.Output);
    }

    [Fact]
    public void EdWithoutArgumentsPrintsTheWholeSyntaxBlock()
    {
        Fixture f = new();

        f.Run("ed");

        string text = f.Output;
        Assert.Contains("Syntax:  ed add [keyword]\n\r", text, StringComparison.Ordinal);
        Assert.Contains("         ed edit [keyword]\n\r", text, StringComparison.Ordinal);
        Assert.Contains("         ed delete [keyword]\n\r", text, StringComparison.Ordinal);
        Assert.Contains("         ed format [keyword]\n\r", text, StringComparison.Ordinal);
    }

    [Fact]
    public void ShowPrintsTheRecord()
    {
        Fixture f = new();
        f.Room.Owner = "Nobody";

        f.Run("show");

        string text = f.Output;
        Assert.StartsWith("Description:\n\rA plain room.\n\r", text, StringComparison.Ordinal);
        Assert.Contains("Name:       [The Test Room]\n\r", text, StringComparison.Ordinal);
        Assert.Contains("Vnum:       [ 3001]\n\r", text, StringComparison.Ordinal);
        Assert.Contains("Sector:     [inside]\n\r", text, StringComparison.Ordinal);
        Assert.Contains("Room flags: [none]\n\r", text, StringComparison.Ordinal);
        Assert.Contains("Health recovery:[100]\n\r", text, StringComparison.Ordinal);
        Assert.Contains("Clan : [0] none\n\r", text, StringComparison.Ordinal);
        Assert.Contains("Owner     : [Nobody]\n\r", text, StringComparison.Ordinal);
        Assert.Contains("Characters: [Tester]\n\r", text, StringComparison.Ordinal);
        Assert.Contains("Objects:    [none]\n\r", text, StringComparison.Ordinal);
    }

    [Fact]
    public void ShowPrintsEachDoorWithItsKeyAndFlags()
    {
        Fixture f = new();
        CommandFixtures.Link(
            f.Live,
            Directions.North,
            f.World.GetRoom(3002)!,
            keywords: "oak door",
            flags: ExitFlags.IsDoor | ExitFlags.Closed,
            key: 3004);

        f.Run("show");

        string text = f.Output;
        Assert.Contains("-North to [ 3002] Key: [ 3004]  Exit flags: [door closed]\n\r", text, StringComparison.Ordinal);
        Assert.Contains("Kwds: [oak door]\n\r", text, StringComparison.Ordinal);
    }

    [Fact]
    public void ShowUpperCaseTheFlagsThatDriftedFromTheResetState()
    {
        Fixture f = new();
        CommandFixtures.Link(
            f.Live,
            Directions.North,
            f.World.GetRoom(3002)!,
            flags: ExitFlags.IsDoor);

        f.Live.Exits[Directions.North]!.Flags |= ExitFlags.NoPass;

        f.Run("show");

        Assert.Contains("Exit flags: [door NOPASS]\n\r", f.Output, StringComparison.Ordinal);
    }

    [Fact]
    public void AnEmptyLinePrintsTheRecord()
    {
        Fixture f = new();

        Assert.Equal(OlcOutcome.Consumed, f.Run(""));

        Assert.StartsWith("Description:\n\r", f.Output, StringComparison.Ordinal);
        Assert.True(f.Session.IsEditing);
    }

    [Fact]
    public void ARoomFlagWordTogglesTheBitOnTheRoom()
    {
        Fixture f = new();

        f.Run("dark");

        Assert.True((f.Room.Flags & RoomFlags.Dark) != 0);
        Assert.Equal("Room flag toggled.\n\r", f.Output);
        Assert.True(f.Area.Changed);

        f.Run("dark");

        Assert.True((f.Room.Flags & RoomFlags.Dark) == 0);
    }

    [Fact]
    public void ASectorWordSetsTheSector()
    {
        Fixture f = new();

        f.Run("swim");

        Assert.Equal(Sectors.WaterSwim, f.Room.SectorType);
        Assert.Equal("Sector type set.\n\r", f.Output);
        Assert.True(f.Area.Changed);
    }

    [Fact]
    public void CreateBuildsAnEmptyRoomInTheArea()
    {
        Fixture f = new();

        f.Run("create 3005");

        Room? created = f.World.GetRoom(3005);
        Assert.NotNull(created);
        Assert.Same(f.Area, created.Area);
        Assert.Contains(f.Area.Rooms, room => room.Vnum == 3005);
        Assert.Contains("Room created.\n\r", f.Output, StringComparison.Ordinal);
    }

    [Fact]
    public void CreateRefusesAVnumThatIsTaken()
    {
        Fixture f = new();

        f.Run("create 3001");

        Assert.Contains("Room vnum already exists.", f.Output, StringComparison.Ordinal);
    }

    [Fact]
    public void CreateRefusesAVnumOutsideEveryArea()
    {
        Fixture f = new();

        f.Run("create 9001");

        Assert.Equal("REdit:  That vnum is not assigned an area.\n\r", f.Output);
    }

    [Fact]
    public void CreateWithoutAVnumPrintsItsSyntax()
    {
        Fixture f = new();

        f.Run("create");

        Assert.Equal("Syntax:  create [vnum > 0]\n\r", f.Output);
    }

    [Fact]
    public void NorthLinkBuildsBothSidesOfTheDoor()
    {
        Fixture f = new();

        f.Run("north link 3002");

        Exit north = f.Live.Exits[Directions.North]!;
        Exit south = f.World.GetRoom(3002)!.Exits[Directions.South]!;

        Assert.Same(f.World.GetRoom(3002), north.ToRoom);
        Assert.Same(f.Live, south.ToRoom);
        Assert.Equal(3002, f.Room.Exits[Directions.North]!.ToVnum);
        Assert.Equal("Two-way link established.\n\r", f.Output);
    }

    [Fact]
    public void NorthLinkRefusesANonExistentRoom()
    {
        Fixture f = new();

        f.Run("north link 3999");

        Assert.Equal("REdit:  Cannot link to non-existant room.\n\r", f.Output);
        Assert.Null(f.Live.Exits[Directions.North]);
    }

    [Fact]
    public void NorthLinkRefusesWhenTheFarSideIsTaken()
    {
        Fixture f = new();
        CommandFixtures.Link(f.World.GetRoom(3002)!, Directions.South, f.Live);

        f.Run("north link 3002");

        Assert.Equal("REdit:  Remote side's exit already exists.\n\r", f.Output);
    }

    [Fact]
    public void NorthRoomLinksOneWayOnly()
    {
        Fixture f = new();

        f.Run("north room 3002");

        Assert.Same(f.World.GetRoom(3002), f.Live.Exits[Directions.North]?.ToRoom);
        Assert.Null(f.World.GetRoom(3002)!.Exits[Directions.South]);
        Assert.Equal("One-way link established.\n\r", f.Output);
    }

    [Fact]
    public void NorthDigCreatesTheRoomAndLinksToIt()
    {
        Fixture f = new();

        f.Run("north dig 3006");

        Room created = f.World.GetRoom(3006)!;
        Assert.Same(created, f.Live.Exits[Directions.North]?.ToRoom);
        Assert.Same(f.Live, created.Exits[Directions.South]?.ToRoom);
    }

    [Fact]
    public void NorthDeleteRemovesBothSides()
    {
        Fixture f = new();
        f.Run("north link 3002");

        f.Run("north delete");

        Assert.Null(f.Live.Exits[Directions.North]);
        Assert.Null(f.World.GetRoom(3002)!.Exits[Directions.South]);
        Assert.EndsWith("Exit unlinked.\n\r", f.Output, StringComparison.Ordinal);
    }

    [Fact]
    public void NorthDeleteOnAnEmptySlotSaysSo()
    {
        Fixture f = new();

        f.Run("north delete");

        Assert.Equal("REdit:  Cannot delete a null exit.\n\r", f.Output);
    }

    [Fact]
    public void NorthKeyAcceptsAKeyObject()
    {
        Fixture f = new();
        CommandFixtures.Link(f.Live, Directions.North, f.World.GetRoom(3002)!);

        f.Run("north key 3004");

        Assert.Equal(3004, f.Live.Exits[Directions.North]!.Key);
        Assert.Equal("Exit key set.\n\r", f.Output);
    }

    [Fact]
    public void NorthKeyRefusesAnObjectThatIsNotAKey()
    {
        Fixture f = new();
        CommandFixtures.Link(f.Live, Directions.North, f.World.GetRoom(3002)!);

        f.Run("north key 3007");

        Assert.Equal("REdit:  Key doesn't exist.\n\r", f.Output);
        Assert.Equal(0, f.Live.Exits[Directions.North]!.Key);
    }

    [Fact]
    public void NorthKeyRefusesAVnumWithNoObject()
    {
        Fixture f = new();
        CommandFixtures.Link(f.Live, Directions.North, f.World.GetRoom(3002)!);

        f.Run("north key 3999");

        Assert.Equal("REdit:  Item doesn't exist.\n\r", f.Output);
    }

    [Fact]
    public void NorthNameSetsTheFirstKeywordOnly()
    {
        Fixture f = new();
        CommandFixtures.Link(f.Live, Directions.North, f.World.GetRoom(3002)!);

        // one_argument takes one word, so a two-word name keeps the first.
        f.Run("north name oak");
        Assert.Equal("oak", f.Live.Exits[Directions.North]!.Prototype.Keywords);

        f.Run("north name none");
        Assert.Equal("", f.Live.Exits[Directions.North]!.Prototype.Keywords);
    }

    [Fact]
    public void ADoorFlagWordTogglesBothHalvesOfTheExit()
    {
        Fixture f = new();
        CommandFixtures.Link(f.Live, Directions.North, f.World.GetRoom(3002)!);

        f.Run("north door");

        Exit north = f.Live.Exits[Directions.North]!;
        Assert.True((north.Flags & ExitFlags.IsDoor) != 0);
        Assert.True((north.Prototype.ExitInfo & ExitFlags.IsDoor) != 0);
        Assert.Equal("Exit flag toggled.\n\r", f.Output);
    }

    [Fact]
    public void ADoorFlagWordOnAnEmptySlotSaysTheExitIsMissing()
    {
        Fixture f = new();

        f.Run("north door");

        Assert.Equal("That exit does not exist.\n\r", f.Output);
    }

    [Fact]
    public void MResetAddsTheResetAndLoadsTheMobile()
    {
        Fixture f = new();

        f.Run("mreset 3003 2 1");

        ResetData reset = Assert.Single(f.Room.Resets);
        Assert.Equal('M', reset.Command);
        Assert.Equal(3003, reset.Arg1);
        Assert.Equal(2, reset.Arg2);
        Assert.Equal(3001, reset.Arg3);
        Assert.Equal(1, reset.Arg4);

        Character? loaded = null;

        for (Character? other = f.Live.People; other is not null; other = other.NextInRoom)
        {
            if (other.ShortDescription == "a test mobile")
            {
                loaded = other;
            }
        }

        Assert.NotNull(loaded);
        Assert.Contains("(3003) has been loaded and added to resets.\n\r", f.Output, StringComparison.Ordinal);
        Assert.Contains("There will be a maximum of 2 loaded to this room.\n\r", f.Output, StringComparison.Ordinal);
    }

    [Fact]
    public void MResetWithoutArgumentsPrintsItsSyntax()
    {
        Fixture f = new();

        f.Run("mreset");

        Assert.Equal("Syntax:  mreset <vnum> <max #x> <mix #x>\n\r", f.Output);
        Assert.Empty(f.Room.Resets);
    }

    [Fact]
    public void MResetRefusesAVnumWithNoMobile()
    {
        Fixture f = new();

        f.Run("mreset 3999");

        Assert.Equal("REdit: No mobile has that vnum.\n\r", f.Output);
    }

    [Fact]
    public void ORResetIntoTheRoomAddsAnObjectReset()
    {
        Fixture f = new();

        f.Run("oreset 3004");

        ResetData reset = Assert.Single(f.Room.Resets);
        Assert.Equal('O', reset.Command);
        Assert.Equal(3004, reset.Arg1);
        Assert.Equal(3001, reset.Arg3);
    }

    [Fact]
    public void ORResetIntoAContainerAddsAContainerReset()
    {
        Fixture f = new();
        GameObject box = GameObject.FromPrototype(f.Object(3007));
        f.Live.AddObject(box);

        f.Run("oreset 3004 box");

        ResetData reset = Assert.Single(f.Room.Resets);
        Assert.Equal('P', reset.Command);
        Assert.Equal(3004, reset.Arg1);
        Assert.Equal(3007, reset.Arg3);
        Assert.Equal(1, reset.Arg4);
        Assert.NotNull(box.Contains);
    }

    [Fact]
    public void ORResetWithoutArgumentsPrintsItsSyntax()
    {
        Fixture f = new();

        f.Run("oreset");

        Assert.Contains("Syntax:  oreset <vnum> <args>\n\r", f.Output, StringComparison.Ordinal);
        Assert.Contains("        -no_args               = into room\n\r", f.Output, StringComparison.Ordinal);
        Assert.Empty(f.Room.Resets);
    }

    [Fact]
    public void ORResetRefusesAVnumWithNoObject()
    {
        Fixture f = new();

        f.Run("oreset 3999");

        Assert.Equal("REdit: No object has that vnum.\n\r", f.Output);
    }

    [Fact]
    public void ORResetIntoAMobileAddsAGiveReset()
    {
        Fixture f = new();
        Character guard = f.PlaceMobile(3003);

        Assert.Equal(OlcOutcome.Consumed, f.Run("oreset 3005 guard none"));

        ResetData reset = Assert.Single(f.Room.Resets);
        Assert.Equal('G', reset.Command);
        Assert.Equal(3005, reset.Arg1);
        Assert.Equal(WearSlots.None, reset.Arg2);
        Assert.Equal(WearSlots.None, reset.Arg3);

        GameObject loaded = Assert.Single(Fixture.Carried(guard));
        Assert.Equal(WearSlots.None, loaded.WearLoc);

        // The mobile's level three, then number_fuzzy either side of it.
        Assert.InRange(loaded.Level, 2, 4);
    }

    [Fact]
    public void ORResetOntoAMobileAddsAnEquipReset()
    {
        Fixture f = new();
        Character guard = f.PlaceMobile(3003);

        f.Run("oreset 3005 guard head");

        ResetData reset = Assert.Single(f.Room.Resets);
        Assert.Equal('E', reset.Command);
        Assert.Equal(WearSlots.Head, reset.Arg2);
        Assert.Equal(WearSlots.Head, reset.Arg3);
        Assert.NotNull(guard.GetEquipment(WearSlots.Head));
    }

    [Fact]
    public void ORResetNamesTheSlotAndTheMobile()
    {
        Fixture f = new();
        f.PlaceMobile(3003);

        f.Run("oreset 3005 guard head");

        Assert.Contains(
            "A horned helmet (3005) has been loaded over the head of a test mobile (3003) "
            + "and added to resets.\n\r",
            f.Output,
            StringComparison.Ordinal);
    }

    [Fact]
    public void ORResetSaysWhichWearFlagsTheObjectDoesNotHave()
    {
        Fixture f = new();
        f.PlaceMobile(3003);

        f.Run("oreset 3005 guard feet");

        Assert.Empty(f.Room.Resets);
        Assert.Equal("A horned helmet (3005) has wear flags: [take head]\n\r", f.Output);
    }

    [Fact]
    public void ORResetRefusesAWearLocationTheTableCannotMake()
    {
        // wear_table stops at held, so floating has no row and its bit is zero: nothing can
        // satisfy the membership test, in the source either.
        Fixture f = new();
        f.PlaceMobile(3003);

        f.Run("oreset 3005 guard floating");

        Assert.Empty(f.Room.Resets);
        Assert.Contains("has wear flags:", f.Output, StringComparison.Ordinal);
    }

    [Fact]
    public void ORResetRefusesAWearLocationThatIsNotInTheTable()
    {
        Fixture f = new();
        f.PlaceMobile(3003);

        f.Run("oreset 3005 guard bum");

        Assert.Empty(f.Room.Resets);
        Assert.Equal("REdit: Invalid wear_loc.  '? wear-loc'\n\r", f.Output);
    }

    [Fact]
    public void ORResetRefusesAnOccupiedSlot()
    {
        Fixture f = new();
        Character guard = f.PlaceMobile(3003);
        GameObject worn = GameObject.FromPrototype(f.World.GetObjectPrototype(3005)!);
        guard.AddCarried(worn);
        Assert.True(guard.Wear(worn, WearSlots.Head));

        f.Run("oreset 3005 guard head");

        Assert.Empty(f.Room.Resets);
        Assert.Equal("REdit:  Object already equipped.\n\r", f.Output);
    }

    [Fact]
    public void ORResetRefusesAMobileThatIsNotInTheRoom()
    {
        Fixture f = new();

        f.Run("oreset 3005 wizard head");

        Assert.Empty(f.Room.Resets);
        Assert.Equal("REdit:  That mobile isn't here.\n\r", f.Output);
    }

    [Fact]
    public void TheEditWordResetRunsTheRoomsResetList()
    {
        Fixture f = new();
        f.Room.Resets.Add(new ResetData('M', 3003, 1, 3001, 1));

        int before = Occupants(f.Live);

        OlcEditors.Room(f.Context, "reset");

        Assert.Equal("Room reset.\n\r", f.Output);
        Assert.Equal(before + 1, Occupants(f.Live));
    }

    [Fact]
    public void TheEditWordResetRefusesABuilderBelowTheAreaSecurity()
    {
        // The ordinary fixture lists All as a builder, which opens the area to everyone.
        Fixture f = new(builders: "Nobody");
        f.Character.Security = 0;

        OlcEditors.Room(f.Context, "reset");

        Assert.Equal("Insufficient security to modify rooms.\n\r", f.Output);
    }

    [Fact]
    public void ORResetMarksAShopkeepersShelfStock()
    {
        Fixture f = new();
        Character keeper = f.PlaceMobile(3006);

        f.Run("oreset 3005 keeper none");

        GameObject stock = Assert.Single(Fixture.Carried(keeper));
        Assert.NotEqual(0UL, (ulong)(stock.ExtraFlags & ExtraFlags.Inventory));

        // Armour is created from the stock ladder rather than the keeper's own level.
        Assert.InRange(stock.Level, 5, 15);
    }

    [Fact]
    public void ORResetDoesNotMarkAWornPieceAsShelfStock()
    {
        Fixture f = new();
        Character keeper = f.PlaceMobile(3006);

        f.Run("oreset 3005 keeper head");

        GameObject worn = Assert.Single(Fixture.Carried(keeper));
        Assert.Equal(0UL, (ulong)(worn.ExtraFlags & ExtraFlags.Inventory));
        Assert.Equal(WearSlots.Head, worn.WearLoc);
    }

    [Fact]
    public void ORResetAnnouncesTheObjectToTheRoom()
    {
        Fixture f = new();
        Character guard = f.PlaceMobile(3003);

        f.Run("oreset 3005 guard head");

        Assert.Contains("has created", f.Sink.TextFor(guard), StringComparison.Ordinal);
    }

    [Fact]
    public void ORResetAnnouncesAFloorObjectToTheRoomToo()
    {
        Fixture f = new();
        Character guard = f.PlaceMobile(3003);

        f.Run("oreset 3004");

        Assert.Contains("has created", f.Sink.TextFor(guard), StringComparison.Ordinal);
    }

    [Fact]
    public void RoomListPagesTheAreasRooms()
    {
        Fixture f = new();

        f.Run("rlist");

        Assert.Contains("[ 3001] The Test Room  ", f.Output, StringComparison.Ordinal);
        Assert.Contains("[ 3002] The Other Room", f.Output, StringComparison.Ordinal);
    }

    [Fact]
    public void MobileListNeedsAnArgument()
    {
        Fixture f = new();

        f.Run("mlist");

        Assert.Equal("Syntax:  mlist <all/name>\n\r", f.Output);
    }

    [Fact]
    public void MobileListMatchesByKeyword()
    {
        Fixture f = new();

        f.Run("mlist all");

        Assert.Contains("[ 3003] A test mobile", f.Output, StringComparison.Ordinal);
    }

    [Fact]
    public void ObjectListMatchesByItemTypeWord()
    {
        Fixture f = new();

        f.Run("olist key");

        Assert.Contains("[ 3004] A brass key", f.Output, StringComparison.Ordinal);
    }

    [Fact]
    public void ObjectListNeedsAnArgument()
    {
        Fixture f = new();

        f.Run("olist");

        Assert.Equal("Syntax:  olist <all/name/item_type>\n\r", f.Output);
    }

    [Fact]
    public void CommandsListsTheRoomRows()
    {
        Fixture f = new();

        f.Run("commands");

        string text = f.Output;
        Assert.Contains("mreset", text, StringComparison.Ordinal);
        Assert.Contains("rlist", text, StringComparison.Ordinal);
        Assert.Contains("oreset", text, StringComparison.Ordinal);
    }

    [Fact]
    public void AWordWithNoRowFallsThroughToTheGameInterpreter()
    {
        Fixture f = new();

        Assert.Equal(OlcOutcome.FallThrough, f.Run("flee"));
        Assert.True(f.Session.IsEditing);
    }

    /// <summary>Counts the characters standing in a room.</summary>
    /// <param name="room">Room to read.</param>
    /// <returns>How many occupants it holds.</returns>
    private static int Occupants(Room room)
    {
        int count = 0;

        for (Character? who = room.People; who is not null; who = who.NextInRoom)
        {
            count++;
        }

        return count;
    }

    /// <summary>A one-room area with a builder standing in room 3001.</summary>
    private sealed class Fixture
    {
        public Fixture(string builders = "All")
        {
            Area = new Area(new AreaHeader
            {
                FileName = "test.are",
                Name = "Test",
                MinVnum = 3000,
                MaxVnum = 3999,
                Builders = builders,
            })
            {
                Rooms =
                [
                    CommandFixtures.CreateRoomData(3001, "The Test Room"),
                    CommandFixtures.CreateRoomData(3002, "The Other Room"),
                ],
                Mobiles = [Mobile(), Shopkeeper()],
                Objects = [Key(), Box(), Helmet()],
                Shops = [new ShopData { Keeper = 3006, OpenHour = 0, CloseHour = 23 }],
            };

            World = new MudWorld();
            World.AddArea(Area);

            Character = CommandFixtures.CreatePlayer(
                World, "Tester", World.GetRoom(3001)!, Levels.Immortal);
            Character.Security = 9;

            Context = new CommandContext(Character, World, Sink, editor: Session);
        }

        public Area Area { get; }

        public MudWorld World { get; }

        public Character Character { get; }

        public RecordingSink Sink { get; } = new();

        public OlcSession Session { get; } = new();

        public CommandContext Context { get; }

        public Room Live => Character.InRoom!;

        public RoomData Room => Live.Prototype;

        public string Output => string.Concat(Sink.Writes
            .Where(write => ReferenceEquals(write.Target, Character))
            .Select(write => write.Line ? write.Text + "\n\r" : write.Text));

        public ObjectData Object(int vnum) => vnum == 3004 ? Key() : Box();

        public OlcOutcome Run(string line)
        {
            Session.Open(OlcState.Room, 3001);
            return ModalInterpreters.Run(Session, Context, line);
        }

        /// <summary>Feeds a line to the open string capture.</summary>
        /// <param name="line">Line as typed.</param>
        public void Type(string line) => StringEditorCommands.Add(Session, Context, line);

        /// <summary>Instances a prototype mobile into the room being edited.</summary>
        /// <param name="vnum">Prototype vnum, 3003 or 3006.</param>
        /// <returns>The live mobile.</returns>
        public Character PlaceMobile(int vnum)
        {
            MobileData prototype = World.GetMobilePrototype(vnum)!;
            Character mobile = Character.FromPrototype(prototype, World.NewCharacterId(), new Random(1));

            World.AddCharacter(mobile);
            Live.AddCharacter(mobile);
            return mobile;
        }

        /// <summary>Walks a character's carried list.</summary>
        /// <param name="character">Character to read.</param>
        /// <returns>The carried objects, outermost first.</returns>
        public static IEnumerable<GameObject> Carried(Character character)
        {
            for (GameObject? item = character.Carrying; item is not null; item = item.NextContent)
            {
                yield return item;
            }
        }

        private static MobileData Mobile() => new()
        {
            Vnum = 3003,
            PlayerName = "guard test",
            ShortDescription = "a test mobile",
            LongDescription = "A test mobile stands here.\n\r",
            Description = "It looks like a test.\n\r",
            Level = 5,
            Hit = new DiceRoll(2, 8, 10),
            Mana = new DiceRoll(1, 4, 0),
            StartPosition = Positions.Standing,
            DefaultPosition = Positions.Standing,
        };

        private static MobileData Shopkeeper() => new()
        {
            Vnum = 3006,
            PlayerName = "keeper shopkeep",
            ShortDescription = "a shifty shopkeeper",
            LongDescription = "A shifty shopkeeper eyes your purse.\n\r",
            Description = "He looks like he wants to sell you something.\n\r",
            Level = 30,
            Hit = new DiceRoll(4, 8, 40),
            Mana = new DiceRoll(2, 4, 10),
            StartPosition = Positions.Standing,
            DefaultPosition = Positions.Standing,
        };

        private static ObjectData Helmet() => new()
        {
            Vnum = 3005,
            Name = "helmet horned",
            ShortDescription = "A horned helmet",
            Description = "A helmet with two horns.\n\r",
            ItemType = ItemTypes.Armor,
            WearFlags = WearFlags.Take | WearFlags.WearHead,
        };

        private static ObjectData Key() => new()
        {
            Vnum = 3004,
            Name = "key brass",
            ShortDescription = "A brass key",
            Description = "A small brass key.\n\r",
            ItemType = ItemTypes.Key,
        };

        private static ObjectData Box() => new()
        {
            Vnum = 3007,
            Name = "box wooden",
            ShortDescription = "A wooden box",
            Description = "A plain wooden box.\n\r",
            ItemType = ItemTypes.Container,
        };
    }
}
