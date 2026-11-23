using BenchmarkDotNet.Attributes;
using RotMud.Commands.Interp;
using RotMud.Core.Domain;
using RotMud.Core.Domain.Notes;

namespace RotMud.Benchmarks.Commands;

[MemoryDiagnoser]
public class CommandDispatchBenchmarks
{
    private readonly NullSink _sink = new();
    private readonly Interpreter _interpreter = new();
    private readonly Random _random = new(1);
    private MudWorld _world = null!;
    private Character _character = null!;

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
    }

    [Benchmark]
    public void Look() =>
        _interpreter.Execute(new CommandContext(_character, _world, _sink, _random), "look");

    private sealed class NullSink : ICommandSink
    {
        public void Send(Character target, ReadOnlySpan<char> text)
        {
        }

        public void SendLine(Character target, ReadOnlySpan<char> text)
        {
        }

        public void CloseSession(Character target)
        {
        }

        public void SaveCharacter(Character target)
        {
        }

        public void DeleteCharacter(Character target)
        {
        }

        public void SaveBoards(NoteBook book)
        {
        }

        public void LogReport(ReadOnlySpan<char> channel, Character author, ReadOnlySpan<char> text)
        {
        }

        public void SnoopLine(Character target, ReadOnlySpan<char> line)
        {
        }

        public void SaveWizards(WizList roster)
        {
        }

        public void LogCommand(Character author, ReadOnlySpan<char> line)
        {
        }

        public void Page(Character target, ReadOnlySpan<char> text)
        {
        }

        public bool BeginPasswordChange(Character target) => false;
    }
}
