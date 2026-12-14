using System.Text.Json;
using RotMud.Commands.Spells;
using RotMud.Commands.World;
using RotMud.Core.Affects;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Money;
using RotMud.Core.Serialization;

namespace RotMud.Tests.Unit;

[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class CharacterSaveDataTests
{
    private static readonly DateTimeOffset StoredAt = new(2026, 10, 25, 12, 0, 0, TimeSpan.Zero);

    private static Character BuildCharacter()
    {
        Character character = new(7, "Ameroth")
        {
            ShortDescription = "Ameroth the Swift",
            LongDescription = "Ameroth stands here.",
            Description = "A lean figure.",
            Level = 42,
            Trust = 0,
            Sex = 1,
            Class = 3,
            Race = 5,
            Position = Positions.Sitting,
            DefaultPosition = Positions.Standing,
            Act = (ActFlags)(ulong)PlayerFlags.Colour,
            AffectedBy = AffectedBy.DetectInvis,
            ShieldedBy = ShieldFlags.Sanctuary,
            Comm = CommFlags.Compact | CommFlags.Prompt,
            Prompt = "<%h> ",
            Prefix = ">",
            BamfIn = "Ameroth steps out of the shadows.",
            BamfOut = "Ameroth fades into the shadows.",
            GotoPoint = 3502,
            Color = 7,
            Experience = 123456,
            Alignment = -250,
            HitRoll = 4,
            DamRoll = 6,
            Damage = new DiceRoll(3, 8, 12),
            DamageType = 3,
            ArmorClass = [10, 20, 30, 40],
            Offense = OffenseFlags.Fast,
            Immunity = ImmunityFlags.Fire,
            Resistance = ResistanceFlags.Cold,
            Vulnerability = VulnerabilityFlags.Lightning,
            Form = FormFlags.Biped,
            Parts = PartFlags.Head,
            Size = 2,
            Material = "flesh",
            Group = 5,
            InvisLevel = 0,
            IncogLevel = 0,
            Conditions = [12, 30, 48, 7],
            Wimpy = 25,
            SavingThrow = -10,
            Currency = new Currency(2, 35, 90),
        };

        character.Vitals.Hit = 900;
        character.Vitals.MaxHit = 1000;
        character.Vitals.Mana = 300;
        character.Vitals.MaxMana = 400;
        character.Vitals.Move = 80;
        character.Vitals.MaxMove = 120;
        character.Vitals.Stun = 3;

        character.Dupes.Add("Shade");
        character.Dupes.Add("Echo");
        character.Tier = Character.RerollTier;

        return character;
    }

    /// <summary>One room and one object prototype, which is all an item restore needs.</summary>
    /// <param name="prototypes">Objects the world should load.</param>
    /// <returns>The assembled world.</returns>
    private static MudWorld CreateWorldWith(params ObjectData[] prototypes)
    {
        MudWorld world = new();

        Area area = new(new AreaHeader
        {
            FileName = "test.are",
            Name = "Test",
            MinVnum = 3000,
            MaxVnum = 3999,
        })
        {
            Rooms = [CommandFixtures.CreateRoomData(3001)],
            Objects = [.. prototypes],
        };

        world.AddArea(area);
        return world;
    }

    /// <summary>The world the carried-tree cases read back: a vest, a pack, and a loaf inside it.</summary>
    /// <returns>A world with the three prototypes.</returns>
    private static MudWorld CarriedWorld() => CreateWorldWith(
        new ObjectData
        {
            Vnum = 3101,
            Name = "vest leather",
            ShortDescription = "a leather vest",
            Description = "A leather vest lies here.",
            ItemType = ItemTypes.Clothing,
            WearFlags = WearFlags.Take | WearFlags.WearBody,
        },
        new ObjectData
        {
            Vnum = 3102,
            Name = "pack backpack",
            ShortDescription = "a backpack",
            Description = "A backpack lies here.",
            ItemType = ItemTypes.Container,
            WearFlags = WearFlags.Take,
        },
        new ObjectData
        {
            Vnum = 3103,
            Name = "bread loaf",
            ShortDescription = "a loaf of bread",
            Description = "A loaf of bread lies here.",
            ItemType = ItemTypes.Food,
            WearFlags = WearFlags.Take,
        });

    private static GameObject Spawn(MudWorld world, int vnum)
    {
        GameObject item = GameObject.FromPrototype(world.GetObjectPrototype(vnum)!);
        world.AddGameObject(item);
        return item;
    }

    /// <summary>A character carrying a vest and a pack, with the vest worn.</summary>
    /// <returns>The world and the character.</returns>
    private static (MudWorld World, Character Actor, GameObject Vest, GameObject Pack) Carrier()
    {
        MudWorld world = CarriedWorld();
        Character actor = CommandFixtures.CreatePlayer(world, "Tester", world.GetRoom(3001)!);
        GameObject vest = Spawn(world, 3101);
        GameObject pack = Spawn(world, 3102);

        actor.AddCarried(vest);
        actor.AddCarried(pack);
        actor.Wear(vest, WearSlots.Body);

        return (world, actor, vest, pack);
    }

    private static GameObject? CarriedCopy(Character character, int vnum)
    {
        for (GameObject? item = character.Carrying; item is not null; item = item.NextContent)
        {
            if (item.Vnum == vnum)
            {
                return item;
            }
        }

        return null;
    }

    /// <summary>A food prototype, which the death cry is the only thing that reclassifies.</summary>
    /// <returns>The prototype.</returns>
    private static ObjectData FoodHaunch() => new()
    {
        Vnum = 3101,
        Name = "haunch meat",
        ShortDescription = "a haunch of meat",
        Description = "A haunch of meat lies here.",
        ItemType = ItemTypes.Food,
        WearFlags = WearFlags.Take,
    };

    [Fact]
    public void NormalizeName_TrimsAndLowercases()
    {
        Assert.Equal("ameroth", CharacterSaveData.NormalizeName("  Ameroth  "));
        Assert.Equal("ameroth", CharacterSaveData.NormalizeName("AMEROTH"));
    }

    [Fact]
    public void FromCharacter_CapturesEveryPersistedField()
    {
        Character character = BuildCharacter();

        CharacterSaveData save = CharacterSaveData.FromCharacter(character, StoredAt);

        Assert.Equal(CharacterSaveData.CurrentVersion, save.Version);
        Assert.Equal("Ameroth", save.Name);
        Assert.Equal("ameroth", save.NameNormalized);
        Assert.Equal(42, save.Level);
        Assert.Equal(1, save.Sex);
        Assert.Equal(Positions.Sitting, save.Position);
        Assert.Equal((ulong)AffectedBy.DetectInvis, save.AffectedBy);
        Assert.Equal((ulong)ShieldFlags.Sanctuary, save.ShieldedBy);
        Assert.Equal(3, save.DamageCount);
        Assert.Equal(8, save.DamageSides);
        Assert.Equal(12, save.DamageBonus);
        Assert.Equal(2L, save.Platinum);
        Assert.Equal(35L, save.Gold);
        Assert.Equal(90L, save.Silver);
        Assert.Equal(900, save.Hit);
        Assert.Equal(0, save.RoomVnum);
        Assert.Equal("Ameroth steps out of the shadows.", save.BamfIn);
        Assert.Equal("Ameroth fades into the shadows.", save.BamfOut);
        Assert.Equal(3502, save.GotoPoint);
        Assert.Equal(Character.RerollTier, save.Tier);
        Assert.Equal([12, 30, 48, 7], save.Conditions);
        Assert.Equal(25, save.Wimpy);
        Assert.Equal(-10, save.SavingThrow);
        Assert.Equal(StoredAt, save.SavedAt);
    }

    [Fact]
    public void FromCharacter_CopiesTheSkillGroupAndNoteTables()
    {
        Character character = BuildCharacter();
        character.SetLearned(0, 40);
        Assert.True(character.LearnGroup(0));

        CharacterSaveData save = CharacterSaveData.FromCharacter(character, StoredAt);

        // The document is written on a worker thread while the pulse thread keeps training
        // skills, so it owns its tables rather than aliasing the live character's arrays.
        Assert.NotSame(character.Learned, save.Learned);
        Assert.NotSame(character.KnownGroups, save.KnownGroups);
        Assert.NotSame(character.NoteReadStamps, save.NoteReadStamps);

        character.SetLearned(0, 99);

        Assert.Equal(40, save.Learned[0]);
        Assert.True(save.KnownGroups[0]);
    }

    [Fact]
    public void ApplyTo_WithWorld_GivesAnEmptyPromptTheLoadedDefault()
    {
        MudWorld world = CreateWorldWith();
        CharacterSaveData save = CharacterSaveData.FromCharacter(
            new Character(1, "Ameroth"),
            StoredAt) with
        {
            Prompt = "",
        };
        Character restored = new(99, "placeholder");

        save.ApplyTo(restored, world);

        Assert.Equal(Character.DefaultPrompt, restored.Prompt);
    }

    [Fact]
    public void ApplyTo_RestoresTheDocumentOntoACharacter()
    {
        Character original = BuildCharacter();
        CharacterSaveData save = CharacterSaveData.FromCharacter(original, StoredAt);
        Character restored = new(99, "placeholder");

        save.ApplyTo(restored);

        Assert.Equal(original.Name, restored.Name);
        Assert.Equal(original.ShortDescription, restored.ShortDescription);
        Assert.Equal(original.Level, restored.Level);
        Assert.Equal(original.Sex, restored.Sex);
        Assert.Equal(original.Class, restored.Class);
        Assert.Equal(original.Race, restored.Race);
        Assert.Equal(original.Position, restored.Position);
        Assert.Equal(original.Act, restored.Act);
        Assert.Equal(original.AffectedBy, restored.AffectedBy);
        Assert.Equal(original.ShieldedBy, restored.ShieldedBy);
        Assert.Equal(original.Comm, restored.Comm);
        Assert.Equal(original.Prompt, restored.Prompt);
        Assert.Equal(original.Color, restored.Color);
        Assert.Equal(original.Experience, restored.Experience);
        Assert.Equal(original.Damage, restored.Damage);
        Assert.Equal(original.ArmorClass, restored.ArmorClass);
        Assert.Equal(original.Offense, restored.Offense);
        Assert.Equal(original.Currency, restored.Currency);
        Assert.Equal(original.Vitals.MaxHit, restored.Vitals.MaxHit);
        Assert.Equal(original.Vitals.Hit, restored.Vitals.Hit);
        Assert.Equal(original.Dupes, restored.Dupes);
        Assert.Equal(original.Tier, restored.Tier);
        Assert.Equal(original.BamfIn, restored.BamfIn);
        Assert.Equal(original.BamfOut, restored.BamfOut);
        Assert.Equal(original.GotoPoint, restored.GotoPoint);
        Assert.Equal(original.Conditions, restored.Conditions);
        Assert.Equal(original.Wimpy, restored.Wimpy);
        Assert.Equal(original.SavingThrow, restored.SavingThrow);
        Assert.Equal(99, restored.Id);
    }

    [Fact]
    public void Learned_RoundTripsThroughTheDocument()
    {
        Character original = BuildCharacter();
        int recall = SkillTable.Lookup("recall");
        original.SetLearned(recall, 63);

        CharacterSaveData save = CharacterSaveData.FromCharacter(original, StoredAt);
        Character restored = new(99, "placeholder");

        save.ApplyTo(restored);

        Assert.Equal(63, restored.GetLearned(recall));
        Assert.Equal(SkillTable.Count, restored.Learned.Length);
    }

    [Fact]
    public void ApplyTo_WithAShorterLearnedArray_TruncatesRatherThanThrowing()
    {
        CharacterSaveData save = CharacterSaveData.FromCharacter(BuildCharacter(), StoredAt) with
        {
            Learned = [10, 20, 30],
        };

        Character restored = new(99, "placeholder");
        save.ApplyTo(restored);

        Assert.Equal(10, restored.GetLearned(0));
        Assert.Equal(30, restored.GetLearned(2));
        Assert.Equal(0, restored.GetLearned(3));
        Assert.Equal(SkillTable.Count, restored.Learned.Length);
    }

    [Fact]
    public void ApplyTo_ResetsTheStunCounter()
    {
        CharacterSaveData save = CharacterSaveData.FromCharacter(BuildCharacter(), StoredAt);
        Character restored = new(1, "Ameroth");

        save.ApplyTo(restored);

        // A restart is not a combat round, so the counter never survives.
        Assert.Equal(0, restored.Vitals.Stun);
    }

    [Fact]
    public void ApplyTo_ReplacesAnArmorClassArrayOfTheWrongLength()
    {
        CharacterSaveData save = CharacterSaveData.FromCharacter(BuildCharacter(), StoredAt) with
        {
            ArmorClass = [1, 2],
        };

        Character restored = new(1, "Ameroth");
        save.ApplyTo(restored);

        Assert.Equal(MobileData.ArmorClassCount, restored.ArmorClass.Length);
        Assert.All(restored.ArmorClass, slot => Assert.Equal(0, slot));
    }

    [Fact]
    public void Json_RoundTripsThroughTheSourceGeneratedContext()
    {
        CharacterSaveData save = CharacterSaveData.FromCharacter(BuildCharacter(), StoredAt);

        string json = JsonSerializer.Serialize(save, CharacterSaveJsonContext.Default.CharacterSaveData);
        CharacterSaveData? reloaded = JsonSerializer.Deserialize(json, CharacterSaveJsonContext.Default.CharacterSaveData);

        Assert.NotNull(reloaded);

        // Array properties break record equality, so compare the serialized form and
        // the arrays themselves.
        string reencoded = JsonSerializer.Serialize(reloaded, CharacterSaveJsonContext.Default.CharacterSaveData);

        Assert.Equal(json, reencoded);
        Assert.Equal(save.ArmorClass, reloaded.ArmorClass);
        Assert.Equal(save.PermStats, reloaded.PermStats);
        Assert.All(reloaded.ModStats, value => Assert.Equal(0, value));
        Assert.Contains("\"nameNormalized\":\"ameroth\"", json, StringComparison.Ordinal);
    }

    [Fact]
    public void Json_RoundTripsTheConditionCountersAndTheCombatSettings()
    {
        CharacterSaveData save = CharacterSaveData.FromCharacter(BuildCharacter(), StoredAt);

        string json = JsonSerializer.Serialize(save, CharacterSaveJsonContext.Default.CharacterSaveData);
        CharacterSaveData? reloaded = JsonSerializer.Deserialize(json, CharacterSaveJsonContext.Default.CharacterSaveData);

        Assert.NotNull(reloaded);
        Assert.Equal([12, 30, 48, 7], reloaded.Conditions);
        Assert.Equal(25, reloaded.Wimpy);
        Assert.Equal(-10, reloaded.SavingThrow);
        Assert.Contains("\"conditions\":[12,30,48,7]", json, StringComparison.Ordinal);
    }

    [Fact]
    public void ApplyTo_ReplacesAConditionArrayOfTheWrongLength()
    {
        CharacterSaveData save = CharacterSaveData.FromCharacter(BuildCharacter(), StoredAt) with
        {
            Conditions = [5],
        };

        Character restored = new(1, "Ameroth");
        save.ApplyTo(restored);

        // The slots the body did not carry keep a new character's counters, so a short array
        // cannot log somebody in starving.
        Assert.Equal([5, Conditions.StartingValue, Conditions.StartingValue, Conditions.StartingValue], restored.Conditions);
    }

    [Fact]
    public void ApplyTo_ClampsStoredCountersToTheDomainRange()
    {
        CharacterSaveData save = CharacterSaveData.FromCharacter(BuildCharacter(), StoredAt) with
        {
            Conditions = [70, -3, 48, 20],
        };

        Character restored = new(1, "Ameroth");
        save.ApplyTo(restored);

        Assert.Equal([Conditions.Maximum, Conditions.Minimum, 48, 20], restored.Conditions);
    }

    [Fact]
    public void Json_RoundTripsTheInstanceHalfOfACarriedObject()
    {
        CharacterSaveData save = CharacterSaveData.FromCharacter(BuildCharacter(), StoredAt) with
        {
            Items =
            [
                new ItemSaveData
                {
                    Vnum = 3101,
                    Level = 3,
                    Keywords = "jerkin leather",
                    ShortDescription = "a jerkin{x",
                    Description = "A jerkin lies here.",
                    ExtraFlags = (ulong)(ExtraFlags.Glow | ExtraFlags.Hum),
                    WearFlags = (ulong)(WearFlags.Take | WearFlags.WearBody),
                    Clan = 2,
                    Class = 4,
                    Cost = 90,
                    Weight = 5,
                    ExtraDescriptions =
                    [
                        new ItemExtraDescriptionSaveData { Keywords = "stitching", Description = "Fine work." },
                    ],
                    Affects =
                    [
                        new AffectSaveData
                        {
                            Where = AffectWhere.Object,
                            Type = 0,
                            Level = 12,
                            Duration = -1,
                            Location = ApplyLocations.HitRoll,
                            Modifier = 2,
                        },
                    ],
                },
            ],
        };

        string json = JsonSerializer.Serialize(save, CharacterSaveJsonContext.Default.CharacterSaveData);
        CharacterSaveData? reloaded = JsonSerializer.Deserialize(json, CharacterSaveJsonContext.Default.CharacterSaveData);

        Assert.NotNull(reloaded);
        ItemSaveData item = Assert.Single(reloaded.Items);

        Assert.Equal("a jerkin{x", item.ShortDescription);
        Assert.Equal((ulong)(ExtraFlags.Glow | ExtraFlags.Hum), item.ExtraFlags);
        Assert.Equal(2, item.Clan);
        Assert.Equal(90, item.Cost);
        Assert.Equal(5, item.Weight);
        Assert.Equal("stitching", Assert.Single(item.ExtraDescriptions!).Keywords);
        Assert.Equal(ApplyLocations.HitRoll, Assert.Single(item.Affects!).Location);
        Assert.Contains("\"affects\":[", json, StringComparison.Ordinal);
    }

    [Fact]
    public void AnUntouchedObjectCarriesNoTypeOfItsOwn()
    {
        // fwrite_obj writes Ityp only when the instance has diverged, and this document writes the
        // key as null instead of leaving it out, which restores the prototype's type either way.
        MudWorld world = CreateWorldWith(FoodHaunch());
        Character character = CommandFixtures.CreatePlayer(world, "Ameroth", world.GetRoom(3001)!);
        GameObject haunch = GameObject.FromPrototype(world.GetObjectPrototype(3101)!);
        character.AddCarried(haunch);

        string json = JsonSerializer.Serialize(
            CharacterSaveData.FromCharacter(character, StoredAt),
            CharacterSaveJsonContext.Default.CharacterSaveData);

        Assert.Contains("\"itemType\":null", json, StringComparison.Ordinal);

        CharacterSaveData? reloaded = JsonSerializer.Deserialize(
            json,
            CharacterSaveJsonContext.Default.CharacterSaveData);

        Assert.NotNull(reloaded);
        Assert.Null(Assert.Single(reloaded.Items).ItemType);
    }

    [Fact]
    public void Json_RoundTripsAnObjectsOwnType()
    {
        MudWorld world = CreateWorldWith(FoodHaunch());
        Character character = CommandFixtures.CreatePlayer(world, "Ameroth", world.GetRoom(3001)!);
        GameObject part = GameObject.FromPrototype(world.GetObjectPrototype(3101)!);
        part.ItemType = ItemTypes.Trash;
        character.AddCarried(part);

        string json = JsonSerializer.Serialize(
            CharacterSaveData.FromCharacter(character, StoredAt),
            CharacterSaveJsonContext.Default.CharacterSaveData);

        Assert.Contains("\"itemType\":13", json, StringComparison.Ordinal);

        CharacterSaveData? reloaded = JsonSerializer.Deserialize(
            json,
            CharacterSaveJsonContext.Default.CharacterSaveData);

        Assert.NotNull(reloaded);
        Assert.Equal(ItemTypes.Trash, Assert.Single(reloaded.Items).ItemType);
    }

    [Fact]
    public void ABodyPartTurnedToTrashIsStillTrashAfterARelog()
    {
        MudWorld world = CreateWorldWith(FoodHaunch());
        Character original = CommandFixtures.CreatePlayer(world, "Ameroth", world.GetRoom(3001)!);
        GameObject part = GameObject.FromPrototype(world.GetObjectPrototype(3101)!);

        // What a death cry does to a part cut from something inedible.
        part.ItemType = ItemTypes.Trash;
        original.AddCarried(part);

        string json = JsonSerializer.Serialize(
            CharacterSaveData.FromCharacter(original, StoredAt),
            CharacterSaveJsonContext.Default.CharacterSaveData);

        CharacterSaveData? document = JsonSerializer.Deserialize(
            json,
            CharacterSaveJsonContext.Default.CharacterSaveData);

        Assert.NotNull(document);

        Character restored = CommandFixtures.CreatePlayer(world, "Returned", world.GetRoom(3001)!);

        document.ApplyTo(restored, world);

        Assert.Equal(ItemTypes.Trash, restored.Carrying!.ItemType);
    }

    [Fact]
    public void ABodyWithoutAnItemTypeLoadsThePrototypeType()
    {
        // An item body with no itemType key described an object that had not diverged, which is
        // the type its prototype still carries.
        MudWorld world = CreateWorldWith(FoodHaunch());
        Character original = CommandFixtures.CreatePlayer(world, "Ameroth", world.GetRoom(3001)!);
        GameObject haunch = GameObject.FromPrototype(world.GetObjectPrototype(3101)!);
        original.AddCarried(haunch);

        string json = JsonSerializer.Serialize(
            CharacterSaveData.FromCharacter(original, StoredAt),
            CharacterSaveJsonContext.Default.CharacterSaveData);

        CharacterSaveData? document = JsonSerializer.Deserialize(
            json,
            CharacterSaveJsonContext.Default.CharacterSaveData);

        Assert.NotNull(document);
        Assert.Null(Assert.Single(document.Items).ItemType);

        Assert.True(SaveDataMigrator.TryPrepare(document, out CharacterSaveData prepared, out SaveDataRefusal refusal));

        Assert.Equal(SaveDataRefusal.None, refusal);
        Assert.Equal(CharacterSaveData.CurrentVersion, prepared.Version);

        Character restored = CommandFixtures.CreatePlayer(world, "Returned", world.GetRoom(3001)!);

        prepared.ApplyTo(restored, world);

        Assert.Equal(ItemTypes.Food, restored.Carrying!.ItemType);
    }

    [Fact]
    public void Json_RoundTripsTheNestedPetBody()
    {
        Character character = BuildCharacter();

        character.Pet = new Character(9, "puppy")
        {
            ShortDescription = "a puppy",
            Level = 5,
            Act = ActFlags.IsNpc | ActFlags.Pet,
            AffectedBy = AffectedBy.Charm,
        };

        CharacterSaveData save = CharacterSaveData.FromCharacter(character, StoredAt);

        Assert.Equal(0, save.PetVnum);
        Assert.Equal("puppy", save.Pet!.Name);

        string json = JsonSerializer.Serialize(save, CharacterSaveJsonContext.Default.CharacterSaveData);
        CharacterSaveData? reloaded = JsonSerializer.Deserialize(json, CharacterSaveJsonContext.Default.CharacterSaveData);

        Assert.NotNull(reloaded);
        Assert.NotNull(reloaded.Pet);
        Assert.Equal("puppy", reloaded.Pet!.Name);
        Assert.Equal(5, reloaded.Pet.Level);
        Assert.Null(reloaded.Pet.Pet);
        Assert.Contains("\"pet\":{", json, StringComparison.Ordinal);
    }

    [Fact]
    public void Json_RoundTripsTheCharacterAffectList()
    {
        CharacterSaveData save = CharacterSaveData.FromCharacter(BuildCharacter(), StoredAt) with
        {
            Affects =
            [
                // A modified affect, the shape armor takes.
                new AffectSaveData
                {
                    Where = AffectWhere.Affects,
                    Type = SkillTable.Lookup("armor"),
                    Level = 12,
                    Duration = 10,
                    Location = ApplyLocations.ArmorClass,
                    Modifier = -20,
                },

                // A flag-only one, which carries no modifier at all.
                new AffectSaveData
                {
                    Where = AffectWhere.Shields,
                    Type = SkillTable.Lookup("sanctuary"),
                    Level = 30,
                    Duration = 4,
                    Location = ApplyLocations.None,
                    Modifier = 0,
                    BitVector = (ulong)ShieldFlags.Sanctuary,
                },

                // A permanent one, which is what a duration of -1 means.
                new AffectSaveData
                {
                    Where = AffectWhere.Affects,
                    Type = SpellSlots.Poison,
                    Level = 20,
                    Duration = -1,
                    Location = ApplyLocations.Strength,
                    Modifier = -1,
                    BitVector = (ulong)AffectedBy.Poison,
                },
            ],
        };

        string json = JsonSerializer.Serialize(save, CharacterSaveJsonContext.Default.CharacterSaveData);
        CharacterSaveData? reloaded = JsonSerializer.Deserialize(json, CharacterSaveJsonContext.Default.CharacterSaveData);

        Assert.NotNull(reloaded);
        Assert.NotNull(reloaded.Affects);
        Assert.Equal(3, reloaded.Affects.Count);
        Assert.Contains("\"affects\":[", json, StringComparison.Ordinal);

        AffectSaveData armor = reloaded.Affects[0];
        Assert.Equal(ApplyLocations.ArmorClass, armor.Location);
        Assert.Equal(-20, armor.Modifier);
        Assert.Equal(10, armor.Duration);

        AffectSaveData sanctuary = reloaded.Affects[1];
        Assert.Equal(AffectWhere.Shields, sanctuary.Where);
        Assert.Equal((ulong)ShieldFlags.Sanctuary, sanctuary.BitVector);
        Assert.Equal(ApplyLocations.None, sanctuary.Location);

        Assert.Equal(-1, reloaded.Affects[2].Duration);
    }

    [Fact]
    public void ApplyTo_KeepsAnArmourAffectWithoutCountingItsModifierTwice()
    {
        Character original = BuildCharacter();

        AffectEngine.Add(original, new Affect
        {
            Where = AffectWhere.Affects,
            Type = SkillTable.Lookup("armor"),
            Level = 12,
            Duration = 10,
            Location = ApplyLocations.ArmorClass,
            Modifier = -20,
        });

        Assert.Equal([-10, 0, 10, 20], original.ArmorClass);

        CharacterSaveData save = CharacterSaveData.FromCharacter(original, StoredAt);
        Character restored = new(99, "placeholder");

        save.ApplyTo(restored);

        // The document stores the armor class the live character had, so the record goes back
        // without a second pass over the modifiers.
        Assert.Equal(original.ArmorClass, restored.ArmorClass);

        Affect affect = Assert.Single(restored.Affects);
        Assert.Equal(SkillTable.Lookup("armor"), affect.Type);
        Assert.Equal(10, affect.Duration);
        Assert.Equal(-20, affect.Modifier);
        Assert.Equal(ApplyLocations.ArmorClass, affect.Location);
    }

    [Fact]
    public void ARestoredPoisonStillCostsHitPointsOnTheNextTick()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Character original = CommandFixtures.CreatePlayer(world, "Ameroth", world.GetRoom(3001)!, level: 20);

        original.Vitals.Hit = 100;
        original.Vitals.MaxHit = 100;

        AffectEngine.Add(original, new Affect
        {
            Where = AffectWhere.Affects,
            Type = SpellSlots.Poison,
            Level = 20,
            Duration = 5,
            Location = ApplyLocations.Strength,
            Modifier = -1,
            BitVector = (ulong)AffectedBy.Poison,
        });

        CharacterSaveData save = CharacterSaveData.FromCharacter(original, StoredAt);

        Character restored = CommandFixtures.CreatePlayer(world, "Returned", world.GetRoom(3001)!, level: 20);

        save.ApplyTo(restored);

        RecordingSink sink = new();

        CharUpdate.Tick(world, sink, new ScriptedRandom(1));

        Assert.Equal(97, restored.Vitals.Hit);
        Assert.Contains("You shiver and suffer.", sink.TextFor(restored));
    }

    [Fact]
    public void ABodyWithoutTheAffectsKeyLoadsWithNoAffectsAndKeepsItsFlagVectors()
    {
        // A body with no affect list stored the bit an affect sets and no record to expire it,
        // which is the state the read path leaves in place: the absent key reads as null and the
        // vectors it stored are kept.
        string json = JsonSerializer.Serialize(
            CharacterSaveData.FromCharacter(BuildCharacter(), StoredAt),
            CharacterSaveJsonContext.Default.CharacterSaveData);

        Assert.Contains("\"affects\":[],", json, StringComparison.Ordinal);

        json = json.Replace("\"affects\":[],", string.Empty, StringComparison.Ordinal);

        CharacterSaveData? document = JsonSerializer.Deserialize(
            json,
            CharacterSaveJsonContext.Default.CharacterSaveData);

        Assert.NotNull(document);
        Assert.Null(document.Affects);

        Assert.True(SaveDataMigrator.TryPrepare(document, out CharacterSaveData prepared, out SaveDataRefusal refusal));

        Assert.Equal(SaveDataRefusal.None, refusal);
        Assert.Equal(CharacterSaveData.CurrentVersion, prepared.Version);
        Assert.Null(prepared.Affects);

        Character restored = new(99, "placeholder");

        prepared.ApplyTo(restored);

        Assert.Empty(restored.Affects);
        Assert.Equal(AffectedBy.DetectInvis, restored.AffectedBy);
        Assert.Equal(ShieldFlags.Sanctuary, restored.ShieldedBy);
    }

    [Fact]
    public void AnAffectOnThePetRidesTheNestedBody()
    {
        Character character = BuildCharacter();

        character.Pet = new Character(9, "puppy")
        {
            ShortDescription = "a puppy",
            Level = 5,
            Act = ActFlags.IsNpc | ActFlags.Pet,
            AffectedBy = AffectedBy.Charm,
        };

        AffectEngine.Add(character.Pet, new Affect
        {
            Where = AffectWhere.Affects,
            Type = SkillTable.Lookup("armor"),
            Level = 12,
            Duration = 7,
            Location = ApplyLocations.ArmorClass,
            Modifier = -5,
        });

        CharacterSaveData save = CharacterSaveData.FromCharacter(character, StoredAt);

        string json = JsonSerializer.Serialize(save, CharacterSaveJsonContext.Default.CharacterSaveData);
        CharacterSaveData? reloaded = JsonSerializer.Deserialize(json, CharacterSaveJsonContext.Default.CharacterSaveData);

        Assert.NotNull(reloaded);
        Assert.NotNull(reloaded.Pet);
        Assert.NotNull(reloaded.Pet!.Affects);

        AffectSaveData saved = Assert.Single(reloaded.Pet.Affects);
        Assert.Equal(7, saved.Duration);
        Assert.Equal(-5, saved.Modifier);

        Character restoredPet = new(10, "puppy");

        reloaded.Pet.ApplyTo(restoredPet);

        Affect affect = Assert.Single(restoredPet.Affects);
        Assert.Equal(SkillTable.Lookup("armor"), affect.Type);
        Assert.Equal(7, affect.Duration);
        Assert.Equal(-5, affect.Modifier);
    }

    [Fact]
    public void ApplyTo_RestoresTheCarriedTree()
    {
        (MudWorld world, Character actor, GameObject vest, GameObject pack) = Carrier();
        pack.AddContent(Spawn(world, 3103));
        pack.Level = 5;

        CharacterSaveData save = CharacterSaveData.FromCharacter(actor, StoredAt);

        Assert.Equal(2, save.Items.Count);

        Character restored = new(world.NewCharacterId(), "Tester");
        save.ApplyTo(restored, world);

        GameObject restoredPack = Assert.IsType<GameObject>(CarriedCopy(restored, 3102));
        GameObject restoredVest = Assert.IsType<GameObject>(CarriedCopy(restored, 3101));

        Assert.Equal(5, restoredPack.Level);
        Assert.Equal(1, restoredPack.ContentsCount);
        Assert.Equal(3103, restoredPack.Contains!.Vnum);
        Assert.Equal(WearSlots.Body, restoredVest.WearLoc);
        Assert.NotSame(vest, restoredVest);
    }

    [Fact]
    public void FromCharacter_OmitsKeysAndValuelessMaps()
    {
        MudWorld world = CreateWorldWith(
            new ObjectData
            {
                Vnum = 3110,
                Name = "key brass",
                ShortDescription = "a brass key",
                Description = "A brass key lies here.",
                ItemType = ItemTypes.Key,
            },
            new ObjectData
            {
                Vnum = 3111,
                Name = "map blank",
                ShortDescription = "a blank map",
                Description = "A blank map lies here.",
                ItemType = ItemTypes.Map,
            },
            new ObjectData
            {
                Vnum = 3112,
                Name = "map marked",
                ShortDescription = "a marked map",
                Description = "A marked map lies here.",
                ItemType = ItemTypes.Map,
                Value = [5, 0, 0, 0, 0],
            });

        Character actor = CommandFixtures.CreatePlayer(world, "Tester", world.GetRoom(3001)!);
        actor.AddCarried(Spawn(world, 3110));
        actor.AddCarried(Spawn(world, 3111));
        actor.AddCarried(Spawn(world, 3112));

        CharacterSaveData save = CharacterSaveData.FromCharacter(actor, StoredAt);

        Assert.DoesNotContain(save.Items, item => item.Vnum == 3110);
        Assert.DoesNotContain(save.Items, item => item.Vnum == 3111);
        Assert.Contains(save.Items, item => item.Vnum == 3112);

        Character restored = new(world.NewCharacterId(), "Tester");
        save.ApplyTo(restored, world);

        Assert.Null(CarriedCopy(restored, 3110));
        Assert.Null(CarriedCopy(restored, 3111));
        Assert.NotNull(CarriedCopy(restored, 3112));
    }

    [Fact]
    public void FromCharacter_DropsOverLevelItemsButKeepsContainersAndPits()
    {
        MudWorld world = CreateWorldWith(
            new ObjectData
            {
                Vnum = 3120,
                Name = "sword high",
                ShortDescription = "a high sword",
                Description = "A high sword lies here.",
                ItemType = ItemTypes.Weapon,
                Level = 22,
            },
            new ObjectData
            {
                Vnum = 3121,
                Name = "sword low",
                ShortDescription = "a low sword",
                Description = "A low sword lies here.",
                ItemType = ItemTypes.Weapon,
                Level = 3,
            },
            new ObjectData
            {
                Vnum = 3122,
                Name = "chest high",
                ShortDescription = "a high chest",
                Description = "A high chest lies here.",
                ItemType = ItemTypes.Container,
                Level = 22,
            },
            new ObjectData
            {
                Vnum = 3123,
                Name = "pit high",
                ShortDescription = "a high pit",
                Description = "A high pit lies here.",
                ItemType = ItemTypes.Pit,
                Level = 22,
            });

        Character actor = CommandFixtures.CreatePlayer(world, "Tester", world.GetRoom(3001)!);
        actor.AddCarried(Spawn(world, 3120));
        actor.AddCarried(Spawn(world, 3121));
        actor.AddCarried(Spawn(world, 3122));
        actor.AddCarried(Spawn(world, 3123));

        CharacterSaveData save = CharacterSaveData.FromCharacter(actor, StoredAt);

        Assert.DoesNotContain(save.Items, item => item.Vnum == 3120);
        Assert.Contains(save.Items, item => item.Vnum == 3121);
        Assert.Contains(save.Items, item => item.Vnum == 3122);
        Assert.Contains(save.Items, item => item.Vnum == 3123);
    }

    [Fact]
    public void ApplyTo_RestoresTheCarriedOrder()
    {
        (MudWorld world, Character actor, _, _) = Carrier();

        CharacterSaveData save = CharacterSaveData.FromCharacter(actor, StoredAt);
        Character restored = new(world.NewCharacterId(), "Tester");
        save.ApplyTo(restored, world);

        List<int> order = [];
        for (GameObject? item = restored.Carrying; item is not null; item = item.NextContent)
        {
            order.Add(item.Vnum);
        }

        Assert.Equal([3102, 3101], order);
    }

    [Fact]
    public void ApplyTo_RestoresTheInstanceHalfOfACarriedObject()
    {
        (MudWorld world, Character actor, GameObject vest, _) = Carrier();

        vest.Keywords = "jerkin leather stitched";
        vest.ShortDescription = "a stitched leather jerkin";
        vest.Description = "A stitched leather jerkin lies here.";
        vest.Weight = 4;
        vest.Cost = 275;
        vest.ExtraFlags = ExtraFlags.Glow | ExtraFlags.Hum;
        vest.WearFlags = WearFlags.Take | WearFlags.WearBody;
        vest.Clan = 3;
        vest.Class = 2;
        vest.ExtraDescriptions.Add(new ExtraDescription
        {
            Keywords = "stitching leather",
            Description = "The stitching is fine work.",
        });
        vest.Affects.Add(new Affect
        {
            Where = AffectWhere.Object,
            Type = 0,
            Level = 12,
            Duration = -1,
            Location = ApplyLocations.HitRoll,
            Modifier = 2,
        });

        CharacterSaveData save = CharacterSaveData.FromCharacter(actor, StoredAt);

        Character restored = new(world.NewCharacterId(), "Tester");
        save.ApplyTo(restored, world);

        GameObject reloaded = Assert.IsType<GameObject>(CarriedCopy(restored, 3101));

        Assert.Equal("jerkin leather stitched", reloaded.Keywords);
        Assert.Equal("a stitched leather jerkin", reloaded.ShortDescription);
        Assert.Equal("A stitched leather jerkin lies here.", reloaded.Description);
        Assert.Equal(4, reloaded.Weight);
        Assert.Equal(275, reloaded.Cost);
        Assert.Equal(ExtraFlags.Glow | ExtraFlags.Hum, reloaded.ExtraFlags);
        Assert.Equal(WearFlags.Take | WearFlags.WearBody, reloaded.WearFlags);
        Assert.Equal(3, reloaded.Clan);
        Assert.Equal(2, reloaded.Class);
        Assert.Equal("stitching leather", Assert.Single(reloaded.ExtraDescriptions).Keywords);

        Affect affect = Assert.Single(reloaded.Affects);
        Assert.Equal(AffectWhere.Object, affect.Where);
        Assert.Equal(ApplyLocations.HitRoll, affect.Location);
        Assert.Equal(2, affect.Modifier);
        Assert.Equal(-1, affect.Duration);
    }

    [Fact]
    public void ApplyTo_KeepsARestringedNameAndAnEnchant()
    {
        (MudWorld world, Character actor, GameObject vest, _) = Carrier();

        // What `restring` and the two enchantments leave behind: one rewritten string, the enchant
        // flag, and the instance affect the spell lifted off the prototype.
        vest.ShortDescription = "an enchanted jerkin{x";
        vest.Enchanted = true;
        vest.Affects.Add(new Affect
        {
            Where = AffectWhere.Object,
            Type = 0,
            Level = 20,
            Duration = -1,
            Location = ApplyLocations.ArmorClass,
            Modifier = -4,
        });

        CharacterSaveData save = CharacterSaveData.FromCharacter(actor, StoredAt);

        Character restored = new(world.NewCharacterId(), "Tester");
        save.ApplyTo(restored, world);

        GameObject reloaded = Assert.IsType<GameObject>(CarriedCopy(restored, 3101));

        Assert.Equal("an enchanted jerkin{x", reloaded.ShortDescription);
        Assert.True(reloaded.Enchanted);
        Assert.Equal(ApplyLocations.ArmorClass, Assert.Single(reloaded.Affects).Location);
    }

    [Fact]
    public void ApplyTo_TakesThePrototypeValuesForABodyWithoutTheInstanceKeys()
    {
        (MudWorld world, Character actor, _, _) = Carrier();
        ObjectData prototype = world.GetObjectPrototype(3101)!;

        // A version 3 body: the six keys the document used to carry, and nothing else.
        CharacterSaveData save = CharacterSaveData.FromCharacter(actor, StoredAt) with
        {
            Items = [new ItemSaveData { Vnum = 3101, Level = 1 }],
        };

        Character restored = new(world.NewCharacterId(), "Tester");
        save.ApplyTo(restored, world);

        GameObject reloaded = Assert.IsType<GameObject>(restored.Carrying);

        Assert.Equal(prototype.Name, reloaded.Keywords);
        Assert.Equal(prototype.ShortDescription, reloaded.ShortDescription);
        Assert.Equal(prototype.Description, reloaded.Description);
        Assert.Equal(prototype.Weight, reloaded.Weight);
        Assert.Equal(prototype.Cost, reloaded.Cost);
        Assert.Equal(prototype.ExtraFlags, reloaded.ExtraFlags);
        Assert.Equal(prototype.WearFlags, reloaded.WearFlags);
        Assert.Equal(prototype.Clan, reloaded.Clan);
        Assert.Equal(prototype.Class, reloaded.Class);
        Assert.Empty(reloaded.ExtraDescriptions);
        Assert.Empty(reloaded.Affects);
    }

    [Fact]
    public void ApplyTo_DropsACarriedObjectWhosePrototypeIsGone()
    {
        (MudWorld world, Character actor, _, _) = Carrier();

        CharacterSaveData save = CharacterSaveData.FromCharacter(actor, StoredAt);

        MudWorld empty = CreateWorldWith();
        Character restored = new(empty.NewCharacterId(), "Tester");
        save.ApplyTo(restored, empty);

        Assert.Null(restored.Carrying);
    }
}
