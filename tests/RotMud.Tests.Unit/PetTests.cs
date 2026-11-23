using System.Text.Json;
using RotMud.Commands.Combat;
using RotMud.Commands.Comm;
using RotMud.Commands.Interp;
using RotMud.Commands.Verbs;
using RotMud.Core.Combat;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Money;
using RotMud.Core.Resets;
using RotMud.Core.Serialization;
using RotMud.IO.Area;

namespace RotMud.Tests.Unit;

/// <summary>
/// The <c>ACT_PET</c> lifecycle: the shop that sells one, the bits that make it a pet, the
/// decay an abandoned one starts, the nukes that end it, and the record that brings it back.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class PetTests
{
    /// <summary>See <c>WeaponProcTests.ProcRoll</c>: lands the blow and fails every save.</summary>
    private const int ProcRoll = 83;

    [Fact]
    public void Shop_ListPrintsThePetsForSale()
    {
        (MudWorld world, _, _, Character owner, _) = PetShop();

        RecordingSink sink = Run(world, owner, "list");

        Assert.Contains("Pets for sale:", sink.TextFor(owner));
        Assert.Contains("05] ", sink.TextFor(owner));
        Assert.Contains("a puppy", sink.TextFor(owner));
    }

    [Fact]
    public void Shop_ListAnEmptyStockRoomSaysSo()
    {
        (MudWorld world, Room shop, Room stock, Character owner, Character forSale) = PetShop();

        // A stock room with nothing for sale is a room of ordinary mobiles.
        forSale.Act &= ~ActFlags.Pet;
        _ = shop;
        _ = stock;

        Assert.Contains(
            "Sorry, we're out of pets right now.",
            Run(world, owner, "list").TextFor(owner));
    }

    [Fact]
    public void Shop_BuyCreatesAPetThatFollowsItsOwner()
    {
        (MudWorld world, Room shop, _, Character owner, Character forSale) = PetShop();

        RecordingSink sink = Run(world, owner, "buy puppy fluffy");

        Character pet = Assert.IsType<Character>(owner.Pet);

        Assert.Contains("Enjoy your pet.", sink.TextFor(owner));
        Assert.Same(shop, pet.InRoom);
        Assert.Same(owner, pet.Master);
        Assert.Same(owner, pet.Leader);
        Assert.NotEqual(0UL, (ulong)(pet.Act & ActFlags.Pet));
        Assert.NotEqual(0UL, (ulong)(pet.AffectedBy & AffectedBy.Charm));
        Assert.Equal(CommFlags.NoTell | CommFlags.NoShout | CommFlags.NoChannels, pet.Comm);
        Assert.Equal(owner.Alignment, pet.Alignment);
        Assert.Contains(" fluffy", pet.Name);
        Assert.Contains("I belong to Hero", pet.Description);

        // 10 * level * level, and the stock room keeps its own copy on the shelf.
        Assert.Equal(250, 10_000 - owner.Currency.TotalSilver);
        Assert.Contains(forSale, world.Characters);
    }

    [Fact]
    public void Shop_BuyRefusesASecondPet()
    {
        (MudWorld world, _, _, Character owner, _) = PetShop();

        Run(world, owner, "buy puppy");

        Assert.Contains("You already own a pet.", Run(world, owner, "buy puppy").TextFor(owner));
    }

    [Fact]
    public void Shop_BuyRefusesAPetAboveTheBuyersLevel()
    {
        (MudWorld world, _, _, Character owner, _) = PetShop(petLevel: 25);

        Assert.Contains(
            "You're not powerful enough to master this pet.",
            Run(world, owner, "buy puppy").TextFor(owner));
    }

    [Fact]
    public void Shop_BuyRefusesWhatTheBuyerCannotAfford()
    {
        (MudWorld world, _, _, Character owner, _) = PetShop();

        owner.Currency = new Currency(0, 0, 0);

        Assert.Contains("You can't afford it.", Run(world, owner, "buy puppy").TextFor(owner));
    }

    [Fact]
    public void Shop_BuyRefusesAMobileThatIsNotForSale()
    {
        (MudWorld world, _, _, Character owner, Character forSale) = PetShop();

        forSale.Act &= ~ActFlags.Pet;

        Assert.Contains(
            "Sorry, you can't buy that here.",
            Run(world, owner, "buy puppy").TextFor(owner));
    }

    [Fact]
    public void Stop_AnAbandonedPetLosesItsBitAndStartsTheDustTimer()
    {
        (MudWorld world, _, _, Character owner, _) = PetShop();

        Run(world, owner, "buy puppy");

        Character pet = owner.Pet!;
        pet.Timer = 9;

        RecordingSink sink = new();
        Followers.Stop(new CommandContext(pet, world, sink), pet);

        Assert.Equal(0UL, (ulong)(pet.Act & ActFlags.Pet));
        Assert.True(pet.Hastimer);
        Assert.Equal(0, pet.Timer);
        Assert.Null(owner.Pet);
        Assert.Null(pet.Master);
        Assert.Contains("stops following you", sink.TextFor(owner));
    }

    [Fact]
    public void Nuke_DestroysThePetWithWhatItCarried()
    {
        (MudWorld world, Room shop, _, Character owner, _) = PetShop();

        Run(world, owner, "buy puppy");

        Character pet = owner.Pet!;
        Character bystander = CommandFixtures.CreateMobile(world, "bystander", "a bystander", shop);
        GameObject bone = new(new ObjectData
        {
            Vnum = 4001,
            Name = "bone",
            ShortDescription = "a bone",
            Description = "",
        });

        world.AddGameObject(bone);
        pet.AddCarried(bone);

        RecordingSink sink = new();
        Followers.NukePet(new CommandContext(owner, world, sink), owner);

        Assert.Null(owner.Pet);
        Assert.DoesNotContain(pet, world.Characters);
        Assert.Null(pet.InRoom);
        Assert.DoesNotContain(bone, world.GameObjects);

        // TO_NOTVICT skips the actor as well as the victim, so the owner does not watch their
        // own pet fade; everybody else in the room does.
        Assert.Contains("slowly fades away", sink.TextFor(bystander));
        Assert.DoesNotContain("slowly fades away", sink.TextFor(owner));
    }

    [Fact]
    public void Quit_TakesThePetWithIt()
    {
        (MudWorld world, _, _, Character owner, _) = PetShop();

        Run(world, owner, "buy puppy");

        Character pet = owner.Pet!;

        RecordingSink sink = new();
        QuitCommand.Execute(new CommandContext(owner, world, sink), default);

        Assert.Contains(owner, sink.ClosedSessions);
        Assert.Null(owner.Pet);
        Assert.DoesNotContain(pet, world.Characters);
    }

    [Fact]
    public void Remove_ADemonStoneSendsTheDemonHome()
    {
        MobileData demon = new()
        {
            Vnum = MobVnums.Demon,
            PlayerName = "demon",
            ShortDescription = "a demon",
            LongDescription = "A demon stands here.",
            Description = "",
            Level = 20,
            Act = ActFlags.IsNpc | ActFlags.Pet,
        };

        (MudWorld world, Room shop, _, Character owner, _) = PetShop(extraMobile: demon);

        Character summoned = Character.FromPrototype(demon, world.NewCharacterId(), new ScriptedRandom(1));
        world.AddCharacter(summoned);
        shop.AddCharacter(summoned);

        Followers.Add(new CommandContext(summoned, world, new RecordingSink()), summoned, owner);
        summoned.Leader = owner;
        owner.Pet = summoned;

        GameObject stone = new(new ObjectData
        {
            Vnum = 4002,
            Name = "stone",
            ShortDescription = "a demon stone",
            Description = "",
            ItemType = ItemTypes.DemonStone,
            WearFlags = WearFlags.Take | WearFlags.Hold,
        });

        world.AddGameObject(stone);
        stone.MoveToCharacter(owner);
        owner.Wear(stone, WearSlots.Hold);

        RecordingSink sink = new();
        RemoveCommand.Execute(new CommandContext(owner, world, sink), "stone");

        Assert.Null(owner.Pet);
        Assert.DoesNotContain(summoned, world.Characters);
        Assert.Contains("slowly fades away", sink.TextFor(owner));
    }

    [Fact]
    public void Save_APetSurvivesARoundTrip()
    {
        (MudWorld world, _, _, Character owner, _) = PetShop();

        Run(world, owner, "buy puppy fluffy");

        Character pet = owner.Pet!;

        pet.Vitals.MaxHit = 20;
        pet.Vitals.Hit = 7;
        pet.Level = 6;
        pet.Alignment = 250;

        CharacterSaveData document = CharacterSaveData.FromCharacter(owner, DateTimeOffset.UnixEpoch);

        Assert.Equal(pet.Prototype!.Vnum, document.PetVnum);
        Assert.NotNull(document.Pet);
        Assert.Empty(document.Pet!.Items);

        RecordingSink sink = new();
        CommandContext context = new(owner, world, sink);
        Character restored = Assert.IsType<Character>(
            Followers.RestorePet(context, owner, document.PetVnum, document.Pet));

        Assert.Same(owner, restored.Master);
        Assert.Same(restored, owner.Pet);
        Assert.Same(owner.InRoom, restored.InRoom);
        Assert.NotEqual(0UL, (ulong)(restored.Act & ActFlags.Pet));
        Assert.Equal(6, restored.Level);
        Assert.Equal(7, restored.Vitals.Hit);
        Assert.Equal(250, restored.Alignment);
        Assert.Contains(" fluffy", restored.Name);
    }

    [Fact]
    public void Save_APetWhosePrototypeIsGoneCostsThePlayerOnlyThePet()
    {
        (MudWorld world, _, _, Character owner, _) = PetShop();

        RecordingSink sink = new();
        CommandContext context = new(owner, world, sink);

        Assert.Null(Followers.RestorePet(context, owner, 9999, new CharacterSaveData()));
        Assert.Null(owner.Pet);
    }

    [Fact]
    public void Carry_APetCanCarryNothing()
    {
        (MudWorld world, _, _, Character owner, _) = PetShop();

        Run(world, owner, "buy puppy");

        Character pet = owner.Pet!;

        Assert.Equal(0, pet.CarryCapacityNumber);
        Assert.Equal(0, pet.CarryCapacityWeight);
    }

    [Fact]
    public void Vampiric_DragsThePetAlignmentAlong()
    {
        (MudWorld world, Room shop, _, Character owner, _) = PetShop();

        Run(world, owner, "buy puppy");

        Character pet = owner.Pet!;
        Character victim = CommandFixtures.CreateMobile(world, "victim", "the victim", shop);

        victim.Level = 10;
        victim.Vitals.Hit = 500;
        victim.Vitals.MaxHit = 500;

        GameObject weapon = new(new ObjectData
        {
            Vnum = 4003,
            Name = "sword",
            ShortDescription = "a long sword",
            Description = "",
            ItemType = ItemTypes.Weapon,
            WearFlags = WearFlags.Take | WearFlags.Wield,
            Level = 40,
            Value = [0, 2, 6, 0, (int)WeaponFlags.Vampiric],
        })
        {
            Level = 40,
        };

        world.AddGameObject(weapon);
        weapon.MoveToCharacter(owner);
        owner.Wear(weapon, WearSlots.Wield);

        RecordingSink sink = new();
        new Fight(world, sink, new ScriptedRandom(ProcRoll))
            .OneHit(owner, victim, AttackTable.TypeUndefined, secondary: false);

        Assert.Equal(-1, owner.Alignment);
        Assert.Equal(owner.Alignment, pet.Alignment);
    }

    [Fact]
    public void Corpus_APetBoughtFromTheMidgaardShopSurvivesARelog()
    {
        MudWorld world = CorpusWorld();
        Room shop = world.GetRoom(MidgaardPetShop)!;
        Character owner = CommandFixtures.CreatePlayer(world, "Hero", shop, level: 30);

        owner.Currency = new Currency(100, 0, 0);

        RecordingSink listing = Run(world, owner, "list");

        Assert.Contains("Pets for sale:", listing.TextFor(owner));

        Character stock = FirstPetForSale(world, MidgaardPetShop + 1);

        Run(world, owner, string.Concat("buy ", FirstWord(stock.Name), " tag"));

        Character pet = Assert.IsType<Character>(owner.Pet);

        Assert.Equal(stock.Prototype!.Vnum, pet.Prototype!.Vnum);
        Assert.Contains(" tag", pet.Name);

        // The relog: the document goes through the serializer, and a second world has to
        // resolve the pet's prototype from the same area files to rebuild it.
        CharacterSaveData document = CharacterSaveData.FromCharacter(owner, DateTimeOffset.UnixEpoch);

        string json = JsonSerializer.Serialize(document, CharacterSaveJsonContext.Default.CharacterSaveData);
        CharacterSaveData reloaded = JsonSerializer.Deserialize(json, CharacterSaveJsonContext.Default.CharacterSaveData)!;

        MudWorld next = CorpusWorld();
        Character returning = new(next.NewCharacterId(), reloaded.Name);

        reloaded.ApplyTo(returning, next);

        Room home = next.GetRoom(MidgaardPetShop)!;

        next.AddCharacter(returning);
        home.AddCharacter(returning);

        Character restored = Assert.IsType<Character>(
            Followers.RestorePet(
                new CommandContext(returning, next, new RecordingSink()),
                returning,
                reloaded.PetVnum,
                reloaded.Pet!));

        Assert.Same(returning, restored.Master);
        Assert.Same(home, restored.InRoom);
        Assert.Equal(pet.Prototype.Vnum, restored.Prototype!.Vnum);
        Assert.Contains(" tag", restored.Name);
        Assert.Contains("I belong to Hero", restored.Description);
    }

    private const int MidgaardPetShop = 3031;

    private static string FirstWord(string text)
    {
        int space = text.IndexOf(' ', StringComparison.Ordinal);

        return space < 0 ? text : text[..space];
    }

    private static Character FirstPetForSale(MudWorld world, int stockVnum)
    {
        Room stock = world.GetRoom(stockVnum)
            ?? throw new InvalidOperationException($"Room {stockVnum} is missing.");

        for (Character? pet = stock.People; pet is not null; pet = pet.NextInRoom)
        {
            if ((pet.Act & ActFlags.Pet) != 0)
            {
                return pet;
            }
        }

        throw new InvalidOperationException("The pet shop has no stock.");
    }

    private static MudWorld CorpusWorld()
    {
        MudWorld world = WorldAssembler.Assemble(AreaCorpusLoader.LoadDirectory(CorpusAreaDirectory()));
        Random random = new(1);

        foreach (Area area in world.Areas)
        {
            AreaReset.ResetArea(world, area, random);
        }

        return world;
    }

    private static string CorpusAreaDirectory()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);

        while (directory is not null)
        {
            string candidate = Path.Combine(directory.FullName, "ROT1_4Src", "area");

            if (File.Exists(Path.Combine(candidate, "area.lst")))
            {
                return candidate;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("ROT1_4Src/area/area.lst was not found.");
    }

    private static RecordingSink Run(MudWorld world, Character ch, string line)
    {
        RecordingSink sink = new();
        CommandContext context = new(ch, world, sink, new ScriptedRandom(0));
        new Interpreter().Execute(context, line);

        return sink;
    }

    private static (MudWorld World, Room Shop, Room Stock, Character Owner, Character ForSale) PetShop(
        int petLevel = 5,
        MobileData? extraMobile = null)
    {
        MudWorld world = CommandFixtures.CreateWorld(
            CommandFixtures.CreateRoomData(3001, flags: RoomFlags.PetShop),
            CommandFixtures.CreateRoomData(3002));

        MobileData puppy = new()
        {
            Vnum = 4000,
            PlayerName = "puppy",
            ShortDescription = "a puppy",
            LongDescription = "A puppy yaps here.",
            Description = "",
            Level = petLevel,
            Act = ActFlags.IsNpc | ActFlags.Pet,
        };

        Area area = new(new AreaHeader
        {
            FileName = "pets.are",
            Name = "Pets",
            MinVnum = 4000,
            MaxVnum = 4099,
        })
        {
            Mobiles = extraMobile is null ? [puppy] : [puppy, extraMobile],
        };

        world.AddArea(area);

        Room shop = world.GetRoom(3001)!;
        Room stock = world.GetRoom(3002)!;
        Character owner = CommandFixtures.CreatePlayer(world, "Hero", shop, level: 10);

        owner.Currency = new Currency(0, 100, 0);

        Character forSale = Character.FromPrototype(puppy, world.NewCharacterId(), new ScriptedRandom(1));

        world.AddCharacter(forSale);
        stock.AddCharacter(forSale);

        return (world, shop, stock, owner, forSale);
    }
}
