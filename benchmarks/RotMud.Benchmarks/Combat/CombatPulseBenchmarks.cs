using BenchmarkDotNet.Attributes;
using RotMud.Commands.Combat;
using RotMud.Core.Domain;

namespace RotMud.Benchmarks.Combat;

/// <summary>
/// The two combat passes that snapshot the character list every pulse. A thousand characters in
/// one room is the shape that makes the snapshot and the per-player occupant copy visible.
/// </summary>
[MemoryDiagnoser]
[ShortRunJob]
public class CombatPulseBenchmarks
{
    private const int CrowdSize = 1_000;

    private MudWorld _world = null!;
    private Fight _fight = null!;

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
        area.Rooms.Add(new RoomData { Vnum = 3001, Name = "Bench Room", Description = "" });
        _world.AddArea(area);

        Room room = _world.GetRoom(3001)!;

        for (int index = 0; index < CrowdSize; index++)
        {
            Character character = new(_world.NewCharacterId(), "Player" + index)
            {
                Level = 1,
                Position = Positions.Standing,
                DefaultPosition = Positions.Standing,
            };

            _world.AddCharacter(character);
            room.AddCharacter(character);
        }

        _fight = new Fight(_world, BenchmarkSink.Instance, new Random(1));
    }

    [Benchmark(Baseline = true)]
    public void ViolenceUpdate() => _fight.ViolenceUpdate();

    [Benchmark]
    public void AggressionUpdate() => _fight.AggressionUpdate();
}
