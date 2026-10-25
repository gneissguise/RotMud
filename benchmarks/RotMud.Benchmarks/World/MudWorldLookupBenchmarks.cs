using BenchmarkDotNet.Attributes;
using RotMud.Core.Domain;

namespace RotMud.Benchmarks.World;

/// <summary>
/// Vnum lookup costs before the Phase 4 hot paths land. A flat thousand-vnum
/// area exercises the dictionary-based indexes that replace the C engine's
/// 1024-bucket hash chains.
/// </summary>
[MemoryDiagnoser]
[ShortRunJob]
public class MudWorldLookupBenchmarks
{
    private const int MissVnum = 999_999;
    private const int AreaSize = 1000;

    private MudWorld _world = null!;
    private int _hitVnum;

    [GlobalSetup]
    public void Setup()
    {
        _world = new MudWorld();

        Area area = new(new AreaHeader
        {
            FileName = "bench.are",
            Name = "Bench",
            MinVnum = 1,
            MaxVnum = AreaSize,
        });

        for (int vnum = 1; vnum <= AreaSize; vnum++)
        {
            area.Rooms.Add(new RoomData { Vnum = vnum, Name = "A room", Description = "" });
            area.Mobiles.Add(new MobileData
            {
                Vnum = vnum,
                PlayerName = "mob",
                ShortDescription = "a mob",
                LongDescription = "A mob stands here.",
                Description = "",
            });
            area.Objects.Add(new ObjectData
            {
                Vnum = vnum,
                Name = "obj",
                ShortDescription = "an object",
                Description = "",
            });
        }

        _world.AddArea(area);
        _hitVnum = AreaSize / 2;
    }

    [Benchmark(Baseline = true)]
    public bool TryGetRoom_Hit() => _world.TryGetRoom(_hitVnum, out _);

    [Benchmark]
    public bool TryGetRoom_Miss() => _world.TryGetRoom(MissVnum, out _);

    [Benchmark]
    public bool TryGetMobilePrototype_Hit() => _world.TryGetMobilePrototype(_hitVnum, out _);

    [Benchmark]
    public bool TryGetObjectPrototype_Hit() => _world.TryGetObjectPrototype(_hitVnum, out _);

    [Benchmark]
    public Area? GetAreaForVnum_Hit() => _world.GetAreaForVnum(_hitVnum);
}
