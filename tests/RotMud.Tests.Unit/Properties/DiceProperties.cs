using FsCheck;
using FsCheck.Fluent;
using RotMud.Core.Dice;

namespace RotMud.Tests.Unit.Properties;

[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class DicePropertiesTests
{
    [FsCheck.Xunit.Property(MaxTest = 200)]
    public Property ParseRoundTripsThroughText() =>
        Prop.ForAll(
            Gen.Choose(0, 20).ToArbitrary(),
            Gen.Choose(0, 12).ToArbitrary(),
            Gen.Choose(-50, 50).ToArbitrary(),
            (count, sides, bonus) =>
            {
                DiceRoll roll = new(count, sides, bonus);

                return DiceRollParser.Parse(roll.ToString()) == roll;
            });

    [FsCheck.Xunit.Property(MaxTest = 100)]
    public Property RollsStayWithinTheBounds() =>
        Prop.ForAll(
            Gen.Choose(0, 10).ToArbitrary(),
            Gen.Choose(0, 10).ToArbitrary(),
            Gen.Choose(0, 20).ToArbitrary(),
            (count, sides, bonus) =>
            {
                DiceRoll roll = new(count, sides, bonus);
                Random random = new(12345);

                for (int draw = 0; draw < 50; draw++)
                {
                    int result = roll.Roll(random);

                    if (result < roll.Minimum || result > roll.Maximum)
                    {
                        return false;
                    }
                }

                return true;
            });

    [FsCheck.Xunit.Property(MaxTest = 200)]
    public Property MinimumNeverExceedsMaximum() =>
        Prop.ForAll(
            Gen.Choose(0, 20).ToArbitrary(),
            Gen.Choose(0, 12).ToArbitrary(),
            Gen.Choose(-50, 50).ToArbitrary(),
            (count, sides, bonus) =>
            {
                DiceRoll roll = new(count, sides, bonus);

                return roll.Minimum <= roll.Maximum;
            });
}
