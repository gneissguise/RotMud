using RotMud.Commands.Interp;
using RotMud.Commands.Verbs;
using RotMud.Core.Domain;
using RotMud.Core.Progression;

namespace RotMud.Tests.Unit;

[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class NewbieEquipmentTests
{
    private static ObjectData CreatePrototype(int vnum, string shortDescription) =>
        new()
        {
            Vnum = vnum,
            Name = "object",
            ShortDescription = shortDescription,
            Description = "Something lies here.",
        };

    private static MudWorld CreateWorldWithObjects(bool includeMaps = true)
    {
        List<ObjectData> objects =
        [
            CreatePrototype(NewbieEquipment.SurvivalPackVnum, "a survival pack"),
            CreatePrototype(1304, "a loaf of bread"),
        ];

        if (includeMaps)
        {
            objects.AddRange(NewbieEquipment.MapVnums.ToArray().Select(vnum => CreatePrototype(vnum, "a map")));
        }

        MudWorld world = new();
        Area area = new(new AreaHeader
        {
            FileName = "test.are",
            Name = "Test",
            MinVnum = 1000,
            MaxVnum = 3999,
        })
        {
            Rooms = [CommandFixtures.CreateRoomData(3001)],
            Objects = objects,
        };

        world.AddArea(area);
        return world;
    }

    private static (MudWorld World, Character Actor, RecordingSink Sink) Setup(bool includeMaps = true)
    {
        MudWorld world = CreateWorldWithObjects(includeMaps);
        Room room = world.GetRoom(3001)!;
        Character actor = CommandFixtures.CreatePlayer(world, "Tester", room);
        actor.Race = RaceTable.Lookup("human")!.Index;
        actor.Class = 3;

        return (world, actor, new RecordingSink());
    }

    [Fact]
    public void GiveSurvivalPack_CreatesThePackWithItsContents()
    {
        (MudWorld world, Character actor, RecordingSink _) = Setup(includeMaps: false);

        GameObject? pack = NewbieEquipment.GiveSurvivalPack(world, actor);

        Assert.NotNull(pack);
        Assert.Equal(NewbieEquipment.SurvivalPackVnum, pack.Vnum);
        Assert.Same(pack, actor.Carrying);

        // Only the two prototypes this world knows are spawned, so the pack holds the
        // seven loaves and nothing else, each stamped with the supply level.
        Assert.Equal(7, pack.ContentsCount);
        Assert.Equal(NewbieEquipment.SupplyLevel, pack.Level);
        Assert.Equal(NewbieEquipment.SupplyLevel, pack.Contains!.Level);
    }

    [Fact]
    public void GiveSurvivalPack_WithoutAPrototype_GivesNothing()
    {
        (MudWorld _, Character actor, RecordingSink _) = Setup();
        MudWorld empty = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3002));

        Assert.Null(NewbieEquipment.GiveSurvivalPack(empty, actor));
        Assert.Null(actor.Carrying);
    }

    [Fact]
    public void CanPack_RefusesASecondPack()
    {
        (MudWorld world, Character actor, RecordingSink _) = Setup();

        Assert.True(NewbieEquipment.CanPack(actor));
        NewbieEquipment.GiveSurvivalPack(world, actor);
        Assert.False(NewbieEquipment.CanPack(actor));
    }

    [Fact]
    public void CanPack_AlwaysAllowsAHero()
    {
        (MudWorld world, Character actor, RecordingSink _) = Setup();
        NewbieEquipment.GiveSurvivalPack(world, actor);
        actor.Level = Levels.Hero + 1;

        Assert.True(NewbieEquipment.CanPack(actor));
    }

    [Fact]
    public void GiveStartingEquipment_HandsOutTheMapsAndThePack()
    {
        (MudWorld world, Character actor, RecordingSink _) = Setup();

        Assert.NotNull(NewbieEquipment.GiveStartingEquipment(world, actor));

        int carried = 0;

        for (GameObject? item = actor.Carrying; item is not null; item = item.NextContent)
        {
            carried++;
        }

        Assert.Equal(NewbieEquipment.MapVnums.Length + 1, carried);
    }

    [Fact]
    public void GiveStartingEquipment_ToAPackCarrier_LeavesThePackAlone()
    {
        (MudWorld world, Character actor, RecordingSink _) = Setup();
        NewbieEquipment.GiveSurvivalPack(world, actor);

        Assert.Null(NewbieEquipment.GiveStartingEquipment(world, actor));

        int packs = 0;

        for (GameObject? item = actor.Carrying; item is not null; item = item.NextContent)
        {
            if (item.Vnum == NewbieEquipment.SurvivalPackVnum)
            {
                packs++;
            }
        }

        Assert.Equal(1, packs);
    }

    [Fact]
    public void Inventory_ListsWhatTheCharacterCarries()
    {
        (MudWorld world, Character actor, RecordingSink sink) = Setup();
        NewbieEquipment.GiveStartingEquipment(world, actor);

        InventoryCommand.Execute(new CommandContext(actor, world, sink), "");

        string text = sink.TextFor(actor);

        Assert.Contains("You are carrying:", text, StringComparison.Ordinal);
        Assert.Contains("a survival pack", text, StringComparison.Ordinal);
        Assert.Contains("a map", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Inventory_ShowsAContainerWithoutItsContents()
    {
        (MudWorld world, Character actor, RecordingSink sink) = Setup(includeMaps: false);
        NewbieEquipment.GiveSurvivalPack(world, actor);

        InventoryCommand.Execute(new CommandContext(actor, world, sink), "");

        string text = sink.TextFor(actor);

        // The count the first cut appended to a container was a port invention: the source
        // lists what the character carries and nothing about what the containers hold.
        Assert.Contains("a survival pack", text, StringComparison.Ordinal);
        Assert.DoesNotContain("a loaf of bread", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Inventory_WithNothingCarried_SaysNothing()
    {
        (MudWorld world, Character actor, RecordingSink sink) = Setup();

        InventoryCommand.Execute(new CommandContext(actor, world, sink), "");

        Assert.Equal("You are carrying:\nNothing.\n", sink.TextFor(actor));
    }

    [Fact]
    public void Finish_GrantsStartingSkills()
    {
        (MudWorld _, Character actor, RecordingSink _) = Setup();

        CharacterCreation.Finish(actor);

        Assert.Equal(CharacterCreation.StartingPractice, actor.Practice);
        Assert.Equal(CharacterCreation.StartingTrain, actor.Train);
        Assert.True(actor.KnowsSkill(SkillTable.Lookup("recall")));
    }
}
