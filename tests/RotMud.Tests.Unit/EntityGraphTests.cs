using System.Runtime.CompilerServices;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Money;
using RotMud.Core.Serialization;
using RotMud.TestKit;

namespace RotMud.Tests.Unit;

/// <summary>
/// Behavioral tests for the cyclic entity graph: <see cref="Character"/>,
/// <see cref="Room"/>, <see cref="Exit"/>, and <see cref="GameObject"/>. The
/// graph relationships come from the pointer fields listed in
/// <c>rot14-src/src/merc.h</c>, and the linking rules from <c>char_to_room</c>,
/// <c>char_from_room</c>, <c>obj_to_room</c>, and <c>obj_to_char</c>.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class EntityGraphTests
{
    private static readonly int[] ExpectedDamageTypes = [3, 7, 11];

    [Fact]
    public void MovingIntoARoom_LinksBothDirections()
    {
        Room room = MakeRoom(100, "Temple");
        Area area = new(new AreaHeader { FileName = "test.are", Name = "Test" });
        room.Area = area;
        Character character = new(1, "fred");

        character.MoveToRoom(room);

        Assert.Same(character, room.People);
        Assert.Same(room, character.InRoom);
        Assert.Same(area, character.Zone);
        Assert.Null(character.NextInRoom);
    }

    [Fact]
    public void MovingBetweenRooms_ClearsTheOldListAndRecordsTheOrigin()
    {
        Room origin = MakeRoom(100, "Temple");
        Room destination = MakeRoom(101, "Alley");
        Character character = new(1, "fred");

        character.MoveToRoom(origin);
        character.MoveToRoom(destination);

        Assert.Null(origin.People);
        Assert.Same(character, destination.People);
        Assert.Same(origin, character.WasInRoom);
        Assert.Same(destination, character.InRoom);
    }

    [Fact]
    public void RoomList_ChainsThroughNextInRoomAndUnlinksInOrder()
    {
        Room room = MakeRoom(100, "Temple");
        Character first = new(1, "first");
        Character second = new(2, "second");
        Character third = new(3, "third");

        room.AddCharacter(first);
        room.AddCharacter(second);
        room.AddCharacter(third);

        Assert.Equal(["third", "second", "first"], WalkRoom(room));

        room.RemoveCharacter(second);

        Assert.Equal(["third", "first"], WalkRoom(room));
        Assert.Null(second.InRoom);
        Assert.Same(room, second.WasInRoom);
    }

    [Fact]
    public void RoomCharacterSnapshot_MatchesTheWalkAndRespectsTheBuffer()
    {
        Room room = MakeRoom(100, "Temple");
        Character first = new(1, "first");
        Character second = new(2, "second");
        Character third = new(3, "third");

        room.AddCharacter(first);
        room.AddCharacter(second);
        room.AddCharacter(third);

        Character[] occupants = new Character[3];
        int copied = room.CopyCharacters(occupants);
        string[] names = new string[copied];

        for (int index = 0; index < copied; index++)
        {
            names[index] = occupants[index].Name;
        }

        Assert.Equal(3, room.CharacterCount);
        Assert.Equal(WalkRoom(room), names);

        Character[] shortBuffer = new Character[2];
        Assert.Equal(2, room.CopyCharacters(shortBuffer));
        Assert.Equal(["third", "second"], [shortBuffer[0].Name, shortBuffer[1].Name]);
    }

    [Fact]
    public void EquipmentCache_StaysConsistentThroughWearUnwearExtractAndReload()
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
            Objects =
            [
                new ObjectData
                {
                    Vnum = 3200,
                    Name = "piece equipment",
                    ShortDescription = "a piece of equipment",
                    Description = "A piece of equipment lies here.",
                    ItemType = ItemTypes.Clothing,
                    WearFlags = WearFlags.Take,
                },
            ],
        };
        world.AddArea(area);

        Room room = world.GetRoom(3001)!;
        Character character = CommandFixtures.CreatePlayer(world, "Wearer", room);
        List<GameObject> items = [];

        for (int index = 0; index < 12; index++)
        {
            GameObject item = GameObject.FromPrototype(world.GetObjectPrototype(3200)!);
            world.AddGameObject(item);
            character.AddCarried(item);
            items.Add(item);
        }

        Random random = new(20261203);

        for (int step = 0; step < 300; step++)
        {
            GameObject item = items[random.Next(items.Count)];

            switch (random.Next(4))
            {
                case 0:
                    character.Wear(item, random.Next(WearSlots.Count));
                    break;
                case 1:
                    character.Unwear(item);
                    break;
                case 2:
                    character.RemoveCarried(item);
                    Assert.Equal(WearSlots.None, item.WearLoc);
                    Assert.Null(item.CarriedBy);
                    character.AddCarried(item);
                    break;
                default:
                    Character reloaded = CommandFixtures.CreatePlayer(world, "Reloaded" + step, room);
                    CharacterSaveData.FromCharacter(character, DateTimeOffset.UnixEpoch).ApplyTo(reloaded, world);
                    character = reloaded;
                    items = CarriedItems(character);
                    break;
            }

            AssertEquipmentCache(character);
        }
    }

    [Fact]
    public void FightingPair_FormsACycleThatTraversesSafely()
    {
        Character attacker = new(1, "attacker");
        Character victim = new(2, "victim");

        attacker.StartFighting(victim);
        victim.StartFighting(attacker);

        Assert.Same(victim, attacker.Fighting);
        Assert.Same(attacker, victim.Fighting);
        Assert.Same(attacker, attacker.Fighting?.Fighting);
    }

    [Fact]
    public void StartFighting_ClearsTheStunCounterAndTakesTheFightingPosition()
    {
        Character attacker = new(1, "attacker");
        Character victim = new(2, "victim");
        attacker.Vitals.Stun = 2;
        victim.Vitals.Stun = 1;

        Assert.True(attacker.StartFighting(victim));

        Assert.Equal(0, attacker.Vitals.Stun);
        Assert.Equal(Positions.Fighting, attacker.Position);
        Assert.Equal(1, victim.Vitals.Stun);
        Assert.Null(victim.Fighting);
    }

    [Fact]
    public void StartFighting_RefusesASecondOpponent()
    {
        Character attacker = new(1, "attacker");
        Character first = new(2, "first");
        Character second = new(3, "second");
        attacker.StartFighting(first);

        Assert.False(attacker.StartFighting(second));
        Assert.Same(first, attacker.Fighting);
    }

    [Theory]
    [InlineData(true, Positions.Resting)]
    [InlineData(false, Positions.Standing)]
    public void StopFighting_RestoresTheDefaultPosition(bool isNpc, int expected)
    {
        Character character = new(1, "combatant")
        {
            Act = isNpc ? ActFlags.IsNpc : ActFlags.None,
            DefaultPosition = Positions.Resting,
        };
        character.StartFighting(new Character(2, "victim"));

        character.StopFighting();

        Assert.Equal(expected, character.Position);
        Assert.Null(character.Fighting);
        Assert.Equal(0, character.Vitals.Stun);
    }

    [Fact]
    public void CarriedObject_LinksBothDirectionsAndDetaches()
    {
        Character owner = new(1, "fred");
        GameObject sword = MakeObject(10, "sword");

        sword.MoveToCharacter(owner);

        Assert.Same(owner, sword.CarriedBy);
        Assert.Same(sword, owner.Carrying);

        sword.Detach();

        Assert.Null(owner.Carrying);
        Assert.Null(sword.CarriedBy);
    }

    [Fact]
    public void MovingAWornObjectToARoom_ClearsItsSlot()
    {
        Room room = MakeRoom(100, "Temple");
        Character owner = new(1, "fred");
        room.AddCharacter(owner);

        GameObject vest = new(new ObjectData
        {
            Vnum = 10,
            Name = "vest leather",
            ShortDescription = "a leather vest",
            Description = "",
            ItemType = ItemTypes.Armor,
            WearFlags = WearFlags.Take | WearFlags.WearBody,
        });

        owner.AddCarried(vest);
        Assert.True(owner.Wear(vest, WearSlots.Body));

        // obj_from_char reaches unequip_char before it unlinks, so a piece that leaves the
        // inventory leaves its slot as well.
        vest.MoveToRoom(room);

        Assert.Equal(WearSlots.None, vest.WearLoc);
        Assert.Same(room, vest.InRoom);
        Assert.Null(vest.CarriedBy);
        Assert.Null(owner.GetEquipment(WearSlots.Body));
    }

    [Fact]
    public void AddContent_RefusesAContainerInsideItsOwnContents()
    {
        GameObject chest = MakeObject(10, "chest");
        GameObject bag = MakeObject(11, "bag");
        GameObject gem = MakeObject(12, "gem");

        Assert.True(chest.AddContent(bag));
        Assert.True(bag.AddContent(gem));

        // The weight and count readers recurse through Contains, so a cycle here would end the
        // process with a stack overflow rather than fail a command.
        Assert.False(gem.AddContent(chest));
        Assert.False(chest.AddContent(chest));
        Assert.Null(chest.InObject);
        Assert.Same(bag, chest.Contains);
        Assert.Same(gem, bag.Contains);
    }

    [Fact]
    public void ContainerCycle_TraversesSafely()
    {
        GameObject chest = MakeObject(10, "chest");
        GameObject gem = MakeObject(11, "gem");

        gem.MoveInto(chest);

        Assert.Same(chest, gem.InObject);
        Assert.Same(gem, chest.Contains);
        Assert.Null(chest.InObject);

        gem.Detach();

        Assert.Null(chest.Contains);
        Assert.Null(gem.InObject);
    }

    [Fact]
    public void RoomContents_ChainThroughNextContent()
    {
        Room room = MakeRoom(100, "Temple");
        GameObject first = MakeObject(10, "first");
        GameObject second = MakeObject(11, "second");

        room.AddObject(first);
        room.AddObject(second);

        Assert.Same(second, room.Contents);
        Assert.Same(first, second.NextContent);
        Assert.Same(room, second.InRoom);

        room.RemoveObject(second);

        Assert.Same(first, room.Contents);
        Assert.Null(second.NextContent);
        Assert.Null(second.InRoom);
    }

    [Fact]
    public void EntityLinks_StayInSyncThroughRandomAddAndRemove()
    {
        Room room = MakeRoom(100, "Temple");
        Character carrier = new(100, "carrier");
        room.AddCharacter(carrier);

        GameObject container = MakeObject(500, "container");
        List<Character> roomPool = [];
        List<GameObject> roomObjectPool = [];
        List<GameObject> carriedPool = [];
        List<GameObject> contentPool = [];

        for (int index = 0; index < 8; index++)
        {
            roomPool.Add(new Character(200 + index, "occupant" + index));
            roomObjectPool.Add(MakeObject(600 + index, "room" + index));
            carriedPool.Add(MakeObject(700 + index, "carried" + index));
            contentPool.Add(MakeObject(800 + index, "content" + index));
        }

        List<Character> roomExpected = [carrier];
        List<GameObject> roomObjectsExpected = [];
        List<GameObject> carriedExpected = [];
        List<GameObject> contentsExpected = [];
        Random random = new(20261203);

        for (int step = 0; step < 500; step++)
        {
            switch (random.Next(8))
            {
                case 0:
                    Character occupant = roomPool[random.Next(roomPool.Count)];

                    if (occupant.InRoom is null)
                    {
                        room.AddCharacter(occupant);
                        roomExpected.Insert(0, occupant);
                    }

                    break;
                case 1:
                    if (roomExpected.Count > 0)
                    {
                        int index = random.Next(roomExpected.Count);
                        Character leaving = roomExpected[index];
                        room.RemoveCharacter(leaving);
                        roomExpected.RemoveAt(index);
                    }

                    break;
                case 2:
                    GameObject roomObject = roomObjectPool[random.Next(roomObjectPool.Count)];

                    if (roomObject.InRoom is null)
                    {
                        room.AddObject(roomObject);
                        roomObjectsExpected.Insert(0, roomObject);
                    }

                    break;
                case 3:
                    if (roomObjectsExpected.Count > 0)
                    {
                        int index = random.Next(roomObjectsExpected.Count);
                        GameObject leaving = roomObjectsExpected[index];
                        room.RemoveObject(leaving);
                        roomObjectsExpected.RemoveAt(index);
                    }

                    break;
                case 4:
                    GameObject carried = carriedPool[random.Next(carriedPool.Count)];

                    if (carried.CarriedBy is null)
                    {
                        carrier.AddCarried(carried);
                        carriedExpected.Insert(0, carried);
                    }

                    break;
                case 5:
                    if (carriedExpected.Count > 0)
                    {
                        int index = random.Next(carriedExpected.Count);
                        GameObject leaving = carriedExpected[index];
                        carrier.RemoveCarried(leaving);
                        carriedExpected.RemoveAt(index);
                    }

                    break;
                case 6:
                    GameObject content = contentPool[random.Next(contentPool.Count)];

                    if (content.InObject is null)
                    {
                        container.AddContent(content);
                        contentsExpected.Insert(0, content);
                    }

                    break;
                default:
                    if (contentsExpected.Count > 0)
                    {
                        int index = random.Next(contentsExpected.Count);
                        GameObject leaving = contentsExpected[index];
                        container.RemoveContent(leaving);
                        contentsExpected.RemoveAt(index);
                    }

                    break;
            }

            AssertRoomCharacterLinks(room, roomExpected);
            AssertRoomObjectLinks(room, roomObjectsExpected);
            AssertCarriedLinks(carrier, carriedExpected);
            AssertContentLinks(container, contentsExpected);
        }
    }

    [Fact]
    public void Exit_StartsFromThePrototypeAndKeepsTheResetBaseline()
    {
        DoorData prototype = new()
        {
            Direction = 0,
            Keywords = "door",
            Description = "",
            ExitInfo = ExitFlags.IsDoor | ExitFlags.Closed,
            Key = 123,
            ToVnum = 101,
        };

        Exit exit = new(prototype);
        exit.Flags = ExitFlags.IsDoor;

        Assert.True(exit.IsDoor);
        Assert.Equal(ExitFlags.IsDoor, exit.Flags);
        Assert.Equal(ExitFlags.IsDoor | ExitFlags.Closed, exit.ResetFlags);
        Assert.Equal(123, exit.Key);
    }

    [Fact]
    public void FromPrototype_RollsVitalsWithinThePrototypeDice()
    {
        MobileData prototype = MakeMobile(3000, 12);
        prototype = prototype with { Hit = new DiceRoll(3, 8, 12), Mana = new DiceRoll(2, 6, 4) };

        Character character = Character.FromPrototype(prototype, 7, new Random(2026));

        Assert.Same(prototype, character.Prototype);
        Assert.Equal(7, character.Id);
        Assert.InRange(character.Vitals.MaxHit, prototype.Hit.Minimum, prototype.Hit.Maximum);
        Assert.Equal(character.Vitals.MaxHit, character.Vitals.Hit);
        Assert.InRange(character.Vitals.MaxMana, prototype.Mana.Minimum, prototype.Mana.Maximum);
        Assert.Equal(character.Vitals.MaxMana, character.Vitals.Mana);
        Assert.Equal(Vitals.NewCharacterValue, character.Vitals.MaxMove);
        Assert.Equal(Vitals.NewCharacterValue, character.Vitals.Move);
        Assert.Equal(prototype.Level, character.Level);
        Assert.Equal(0, character.Trust);
        Assert.Equal(prototype.StartPosition, character.Position);
        Assert.Equal(prototype.DefaultPosition, character.DefaultPosition);
        Assert.Equal(prototype.Act, character.Act);
        Assert.True(character.IsNpc);
        Assert.Equal(Currency.Zero, character.Currency);
    }

    [Fact]
    public void FromPrototype_CopiesTheCombatFieldsFromThePrototype()
    {
        MobileData prototype = MakeMobile(3001, 20) with
        {
            Damage = new DiceRoll(2, 6, 3),
            DamageType = 5,
            ArmorClass = [10, 20, 30, 40],
            Offense = OffenseFlags.Kick,
            Immunity = ImmunityFlags.Fire,
            Resistance = ResistanceFlags.Cold,
            Vulnerability = VulnerabilityFlags.Acid,
            Form = FormFlags.Biped | FormFlags.Sentient,
            Parts = PartFlags.Head | PartFlags.Arms,
            Size = 2,
            Material = "iron",
            Group = 4,
        };

        Character character = Character.FromPrototype(prototype, 8, new Random(2026));

        Assert.Equal(new DiceRoll(2, 6, 3), character.Damage);
        Assert.Equal(3, character.DamRoll);
        Assert.Equal(5, character.DamageType);
        Assert.Equal([10, 20, 30, 40], character.ArmorClass);
        Assert.Equal(OffenseFlags.Kick, character.Offense);
        Assert.Equal(ImmunityFlags.Fire, character.Immunity);
        Assert.Equal(ResistanceFlags.Cold, character.Resistance);
        Assert.Equal(VulnerabilityFlags.Acid, character.Vulnerability);
        Assert.Equal(prototype.Form, character.Form);
        Assert.Equal(prototype.Parts, character.Parts);
        Assert.Equal(2, character.Size);
        Assert.Equal("iron", character.Material);
        Assert.Equal(4, character.Group);
    }

    [Fact]
    public void FromPrototype_PicksSlashPoundOrPierceWhenThePrototypeHasNoAttackType()
    {
        MobileData prototype = MakeMobile(3002, 5);

        for (int seed = 0; seed < 20; seed++)
        {
            Character character = Character.FromPrototype(prototype, seed, new Random(seed));
            Assert.Contains(character.DamageType, ExpectedDamageTypes);
        }
    }

    [Fact]
    public void FromPrototype_RollsAFixedSexWhenThePrototypeAsksForARandomOne()
    {
        MobileData prototype = MakeMobile(3003, 5) with { Sex = 3 };

        for (int seed = 0; seed < 20; seed++)
        {
            Character character = Character.FromPrototype(prototype, seed, new Random(seed));
            Assert.InRange(character.Sex, 1, 2);
        }
    }

    [Fact]
    public void FromPrototype_RejectsNullPrototypes()
    {
        Assert.Throws<ArgumentNullException>(() => Character.FromPrototype(null!, 1, new Random(1)));
    }

    [Fact]
    public void FromPrototype_RejectsANullGenerator()
    {
        MobileData prototype = MakeMobile(3004, 5);

        Assert.Throws<ArgumentNullException>(() => Character.FromPrototype(prototype, 1, null!));
    }

    [Fact]
    public void AbandonedCycles_AreCollectedByTheGarbageCollector()
    {
        WeakReference reference = CreateAbandonedCycle();

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        Assert.False(reference.IsAlive);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference CreateAbandonedCycle()
    {
        Room room = MakeRoom(100, "Temple");
        Character attacker = new(1, "attacker");
        Character victim = new(2, "victim");
        room.AddCharacter(attacker);
        room.AddCharacter(victim);
        attacker.StartFighting(victim);
        victim.StartFighting(attacker);
        attacker.Master = victim;
        victim.Pet = attacker;

        GameObject chest = MakeObject(10, "chest");
        GameObject gem = MakeObject(11, "gem");
        room.AddObject(chest);
        gem.MoveInto(chest);
        chest.MoveToCharacter(attacker);

        return new WeakReference(attacker);
    }

    private static List<GameObject> CarriedItems(Character character)
    {
        List<GameObject> items = [];

        for (GameObject? item = character.Carrying; item is not null; item = item.NextContent)
        {
            items.Add(item);
        }

        return items;
    }

    private static void AssertEquipmentCache(Character character)
    {
        bool[] occupied = new bool[WearSlots.Count];

        for (GameObject? item = character.Carrying; item is not null; item = item.NextContent)
        {
            int slot = item.WearLoc;

            if (slot == WearSlots.None)
            {
                continue;
            }

            Assert.True(WearSlots.IsValid(slot));
            Assert.False(occupied[slot], $"slot {slot} holds more than one item");
            occupied[slot] = true;
            Assert.Same(item, character.GetEquipment(slot));
        }

        for (int slot = 0; slot < WearSlots.Count; slot++)
        {
            GameObject? item = character.GetEquipment(slot);

            if (item is not null)
            {
                Assert.Same(character, item.CarriedBy);
                Assert.Equal(slot, item.WearLoc);
            }
        }
    }

    private static void AssertRoomCharacterLinks(Room room, List<Character> expected)
    {
        List<Character> forward = [];
        Character? previous = null;

        for (Character? current = room.People; current is not null; current = current.NextInRoom)
        {
            Assert.Same(previous, current.PrevInRoom);
            forward.Add(current);
            previous = current;
        }

        Assert.Equal(expected, forward);
        Assert.Null(previous?.NextInRoom);

        if (previous is null)
        {
            return;
        }

        List<Character> backward = [];

        for (Character? current = previous; current is not null; current = current.PrevInRoom)
        {
            backward.Add(current);
        }

        backward.Reverse();
        Assert.Equal(expected, backward);
    }

    private static void AssertRoomObjectLinks(Room room, List<GameObject> expected)
    {
        List<GameObject> forward = [];
        GameObject? previous = null;

        for (GameObject? current = room.Contents; current is not null; current = current.NextContent)
        {
            Assert.Same(previous, current.PrevContent);
            Assert.Same(room, current.InRoom);
            forward.Add(current);
            previous = current;
        }

        Assert.Equal(expected, forward);
        Assert.Null(previous?.NextContent);

        if (previous is null)
        {
            return;
        }

        List<GameObject> backward = [];

        for (GameObject? current = previous; current is not null; current = current.PrevContent)
        {
            backward.Add(current);
        }

        backward.Reverse();
        Assert.Equal(expected, backward);
    }

    private static void AssertCarriedLinks(Character carrier, List<GameObject> expected)
    {
        List<GameObject> forward = [];
        GameObject? previous = null;

        for (GameObject? current = carrier.Carrying; current is not null; current = current.NextContent)
        {
            Assert.Same(previous, current.PrevContent);
            Assert.Same(carrier, current.CarriedBy);
            forward.Add(current);
            previous = current;
        }

        Assert.Equal(expected, forward);
        Assert.Null(previous?.NextContent);

        if (previous is null)
        {
            return;
        }

        List<GameObject> backward = [];

        for (GameObject? current = previous; current is not null; current = current.PrevContent)
        {
            backward.Add(current);
        }

        backward.Reverse();
        Assert.Equal(expected, backward);
    }

    private static void AssertContentLinks(GameObject container, List<GameObject> expected)
    {
        List<GameObject> forward = [];
        GameObject? previous = null;

        for (GameObject? current = container.Contains; current is not null; current = current.NextContent)
        {
            Assert.Same(previous, current.PrevContent);
            Assert.Same(container, current.InObject);
            forward.Add(current);
            previous = current;
        }

        Assert.Equal(expected, forward);
        Assert.Null(previous?.NextContent);

        if (previous is null)
        {
            return;
        }

        List<GameObject> backward = [];

        for (GameObject? current = previous; current is not null; current = current.PrevContent)
        {
            backward.Add(current);
        }

        backward.Reverse();
        Assert.Equal(expected, backward);
    }

    private static string[] WalkRoom(Room room)
    {
        List<string> names = [];
        Character? current = room.People;
        int guard = 0;

        while (current is not null && guard++ < 100)
        {
            names.Add(current.Name);
            current = current.NextInRoom;
        }

        return [.. names];
    }

    private static Room MakeRoom(int vnum, string name) => new(new RoomData
    {
        Vnum = vnum,
        Name = name,
        Description = "",
    });

    private static GameObject MakeObject(int vnum, string name) => new(new ObjectData
    {
        Vnum = vnum,
        Name = name,
        ShortDescription = name,
        Description = "",
    });

    private static MobileData MakeMobile(int vnum, int level) => new()
    {
        Vnum = vnum,
        PlayerName = "guard",
        ShortDescription = "the guard",
        LongDescription = "A guard stands here.",
        Description = "",
        Level = level,
        Act = ActFlags.IsNpc,
        StartPosition = 8,
        Sex = 1,
    };
}
