using RotMud.Commands.Combat;
using RotMud.Commands.Specials;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests.Unit;

/// <summary>
/// The special-procedure sweep: every member of <see cref="SpecFun"/> has a routine, and every
/// routine answers on a world that holds nothing but the mobile it belongs to.
/// </summary>
/// <remarks>
/// <para>
/// The twenty-five procedures are bound by name out of the area files, so a member added to the enum
/// with no case in <see cref="SpecProcs.Find"/> fails nothing until an area names it and the mobile
/// then stands there doing nothing. The two theories here are the guard that cannot be satisfied by
/// forgetting: one enumerates the enum rather than a list somebody maintains, and the other runs each
/// routine against a bare room, which is the world a builder's first `medit` produces.
/// </para>
/// <para>
/// A bare context is the cheapest interesting run and it catches the two faults a table of names
/// cannot: a routine that throws on an empty room, and one that assumes a victim exists. What it
/// cannot prove is that a routine does anything, which is why every procedure with an effect worth
/// pinning has its own case in <c>SpecProcTests</c>.
/// </para>
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class SpecProcSweepTests
{
    private const int RoomVnum = 3001;
    private const int MobileVnum = 3501;

    /// <summary>Every procedure the enum names, excluding the null slot.</summary>
    public static TheoryData<SpecFun> Functions
    {
        get
        {
            TheoryData<SpecFun> data = [];

            foreach (SpecFun function in Enum.GetValues<SpecFun>())
            {
                if (function != SpecFun.None)
                {
                    data.Add(function);
                }
            }

            return data;
        }
    }

    /// <summary>
    /// Every member of the enum has a routine and a name, so a twenty-sixth procedure cannot arrive
    /// without one.
    /// </summary>
    /// <param name="function">Procedure from the enum.</param>
    [Theory]
    [MemberData(nameof(Functions))]
    public void EveryProcedureInTheEnumHasARoutine(SpecFun function)
    {
        Assert.NotNull(SpecProcs.Find(function));
        Assert.False(SpecFuns.NameOf(function).IsEmpty, $"{function} has no name in the spec table.");
    }

    /// <summary>
    /// The enum and the name table hold the same procedures, so a value added to one and not the
    /// other fails here rather than in an area file.
    /// </summary>
    [Fact]
    public void TheEnumAndTheNameTableAgree()
    {
        Assert.Equal(Enum.GetValues<SpecFun>().Length, SpecFuns.All.Length + 1);

        foreach (SpecFun function in Enum.GetValues<SpecFun>())
        {
            if (function == SpecFun.None)
            {
                continue;
            }

            Assert.True(SpecFuns.TryLookup(SpecFuns.NameOf(function), out SpecFun found));
            Assert.Equal(function, found);
        }
    }

    /// <summary>
    /// Every routine answers on a bare room without throwing, which is the world a builder's first
    /// `medit` produces: no players, no fight, and no objects.
    /// </summary>
    /// <param name="function">Procedure from the enum.</param>
    [Theory]
    [MemberData(nameof(Functions))]
    public void EveryProcedureRunsOnABareContext(SpecFun function)
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(RoomVnum));

        world.AddMobile(world.Areas[0], new MobileData
        {
            Vnum = MobileVnum,
            PlayerName = "mob",
            ShortDescription = "the mob",
            LongDescription = "A mob stands here.",
            Description = "It is a mob.",
            Level = 20,
            Act = ActFlags.IsNpc,
            SpecFun = function,
            Damage = new DiceRoll(2, 6, 0),
            Hit = new DiceRoll(10, 10, 100),
            Mana = new DiceRoll(1, 10, 10),
            StartPosition = Positions.Standing,
            DefaultPosition = Positions.Standing,
        });

        Character mobile = Character.FromPrototype(
            world.GetMobilePrototype(MobileVnum)!,
            world.NewCharacterId(),
            new Random(2026));

        world.AddCharacter(mobile);
        world.GetRoom(RoomVnum)!.AddCharacter(mobile);

        RecordingSink sink = new();
        ScriptedRandom random = new(0);

        bool done = SpecProcs.Run(new SpecContext(world, mobile, sink, random, new Fight(world, sink, random)));

        Assert.False(done);
        Assert.True(sink.Text.Length == 0, $"{function} spoke in an empty room: {sink.Text}");
    }
}
