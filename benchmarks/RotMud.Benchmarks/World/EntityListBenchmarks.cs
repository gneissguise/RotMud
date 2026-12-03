using BenchmarkDotNet.Attributes;
using RotMud.Core.Domain;

namespace RotMud.Benchmarks.World;

/// <summary>
/// The two pointer-shaped walks Phase 16 removes: unlinking the tail of a thousand-item carry
/// list, and walking a thousand occupants of one room.
/// </summary>
[MemoryDiagnoser]
[ShortRunJob]
public class EntityListBenchmarks
{
    private const int Count = 1_000;

    private MudWorld _world = null!;
    private Character _carrier = null!;
    private GameObject _tail = null!;
    private Room _occupiedRoom = null!;

    [GlobalSetup]
    public void Setup()
    {
        _world = new MudWorld();
        Area area = new(new AreaHeader
        {
            FileName = "bench.are",
            Name = "Bench",
            MinVnum = 3000,
            MaxVnum = 3999,
        });
        area.Rooms.Add(new RoomData { Vnum = 3001, Name = "Carrier Room", Description = "" });
        area.Rooms.Add(new RoomData { Vnum = 3002, Name = "Crowd Room", Description = "" });
        _world.AddArea(area);

        Room carrierRoom = _world.GetRoom(3001)!;
        _carrier = new Character(_world.NewCharacterId(), "Carrier")
        {
            Level = 1,
            Position = Positions.Standing,
            DefaultPosition = Positions.Standing,
        };
        _world.AddCharacter(_carrier);
        carrierRoom.AddCharacter(_carrier);

        _occupiedRoom = _world.GetRoom(3002)!;

        for (int index = 0; index < Count; index++)
        {
            Character occupant = new(_world.NewCharacterId(), "Occupant" + index)
            {
                Level = 1,
                Position = Positions.Standing,
                DefaultPosition = Positions.Standing,
            };

            _world.AddCharacter(occupant);
            _occupiedRoom.AddCharacter(occupant);
        }

        RebuildCarryList();
    }

    [IterationSetup]
    public void RebuildCarryList()
    {
        while (_carrier.Carrying is { } item)
        {
            _carrier.RemoveCarried(item);
        }

        ObjectData prototype = new()
        {
            Vnum = 4000,
            Name = "object",
            ShortDescription = "an object",
            Description = "",
        };

        for (int index = 0; index < Count; index++)
        {
            GameObject item = new(prototype);
            _carrier.AddCarried(item);

            if (index == 0)
            {
                _tail = item;
            }
        }
    }

    [Benchmark(Baseline = true)]
    public void RemoveCarriedTail() => _carrier.RemoveCarried(_tail);

    [Benchmark]
    public int WalkRoomOccupants()
    {
        int count = 0;

        for (Character? occupant = _occupiedRoom.People; occupant is not null; occupant = occupant.NextInRoom)
        {
            count++;
        }

        return count;
    }
}
