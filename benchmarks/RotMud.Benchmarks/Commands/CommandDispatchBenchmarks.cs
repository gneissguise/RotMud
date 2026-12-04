using BenchmarkDotNet.Attributes;
using RotMud.Commands.Interp;
using RotMud.Core.Domain;

namespace RotMud.Benchmarks.Commands;

[MemoryDiagnoser]
public class CommandDispatchBenchmarks
{
    private readonly BenchmarkSink _sink = BenchmarkSink.Instance;
    private readonly Interpreter _interpreter = new();
    private readonly Random _random = new(1);
    private MudWorld _world = null!;
    private Character _character = null!;
    private CommandContext _context;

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
        })
        {
            Rooms =
            [
                new RoomData
                {
                    Vnum = 3001,
                    Name = "Bench Room",
                    Description = "A plain room.\n\r",
                },
            ],
        };

        _world.AddArea(area);

        Room room = _world.GetRoom(3001)!;
        _character = new Character(_world.NewCharacterId(), "Benchmarker")
        {
            Level = 1,
            Position = Positions.Standing,
            DefaultPosition = Positions.Standing,
        };

        _world.AddCharacter(_character);
        room.AddCharacter(_character);
        _context = new CommandContext(_character, _world, _sink, _random);
    }

    [Benchmark]
    public void Look() =>
        _interpreter.Execute(new CommandContext(_character, _world, _sink, _random), "look");

    [Benchmark]
    public CommandContext CopyContext() => _context;
}
