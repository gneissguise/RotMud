using RotMud.Commands.Verbs;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests.Unit;

[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class SendToCharacterTests
{
    [Fact]
    public void PersNamesMobilesByShortDescriptionAndPlayersByName()
    {
        Character mobile = new(1, "guard city") { Act = ActFlags.IsNpc, ShortDescription = "the city guard" };
        Character player = new(2, "Tester") { ShortDescription = "the tester" };

        Assert.Equal("the city guard", SendToCharacter.Pers(mobile));
        Assert.Equal("Tester", SendToCharacter.Pers(player));
    }
}
