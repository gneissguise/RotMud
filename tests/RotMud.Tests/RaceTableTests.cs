using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests;

public class RaceTableTests
{
    [Fact]
    public void Playable_MatchesTheSourceOrderAndIndices()
    {
        Assert.Equal(19, RaceTable.Playable.Count);
        Assert.Equal("human", RaceTable.Playable[0].Name);
        Assert.Equal(1, RaceTable.Playable[0].Index);
        Assert.Equal("titan", RaceTable.Playable[^1].Name);
        Assert.Equal(19, RaceTable.Playable[^1].Index);
    }

    [Fact]
    public void Lookup_FindsAnExactName()
    {
        Assert.Equal("dwarf", RaceTable.Lookup("dwarf")?.Name);
        Assert.Equal(3, RaceTable.Lookup("dwarf")?.Index);
    }

    [Fact]
    public void Lookup_IsCaseInsensitive()
    {
        Assert.Equal("elf", RaceTable.Lookup("ELF")?.Name);
    }

    [Fact]
    public void Lookup_AcceptsAUniquePrefix()
    {
        Assert.Equal("draconian", RaceTable.Lookup("drac")?.Name);
    }

    [Fact]
    public void Lookup_RejectsAnAmbiguousPrefix()
    {
        // "h" matches halfling, halforc, halfelf, and human.
        Assert.Null(RaceTable.Lookup("h"));
    }

    [Fact]
    public void Lookup_RejectsAnUnknownOrEmptyWord()
    {
        Assert.Null(RaceTable.Lookup("wombat"));
        Assert.Null(RaceTable.Lookup(""));
    }

    [Fact]
    public void At_ReturnsARaceByStoredIndexAndNullForThePlaceholder()
    {
        Assert.Equal("gnome", RaceTable.At(11)?.Name);
        Assert.Null(RaceTable.At(0));
        Assert.Null(RaceTable.At(99));
    }

    [Fact]
    public void Races_CarryTheirFlagContributions()
    {
        PlayerRace elf = RaceTable.Lookup("elf")!;
        Assert.Equal(AffectedBy.Infrared, elf.AffectedBy);
        Assert.Equal(ResistanceFlags.Charm, elf.Resistance);
        Assert.Equal(VulnerabilityFlags.Iron, elf.Vulnerability);
        Assert.Equal(5, elf.Points);

        PlayerRace human = RaceTable.Lookup("human")!;
        Assert.Equal(AffectedBy.None, human.AffectedBy);
        Assert.Equal(ResistanceFlags.None, human.Resistance);
        Assert.Equal(0, human.Points);
    }

    [Fact]
    public void Races_CarryTheirSizes()
    {
        // SIZE_TINY 0, SIZE_SMALL 1, SIZE_MEDIUM 2, SIZE_LARGE 3, SIZE_HUGE 4, SIZE_GIANT 5.
        Assert.Equal(0, RaceTable.Lookup("pixie")!.Size);
        Assert.Equal(1, RaceTable.Lookup("gnome")!.Size);
        Assert.Equal(2, RaceTable.Lookup("human")!.Size);
        Assert.Equal(3, RaceTable.Lookup("giant")!.Size);
        Assert.Equal(4, RaceTable.Lookup("draconian")!.Size);
        Assert.Equal(5, RaceTable.Lookup("titan")!.Size);
    }

    [Fact]
    public void Parts_DecodeTheSourceLetters()
    {
        PlayerRace human = RaceTable.Lookup("human")!;

        Assert.Equal(
            PartFlags.Head | PartFlags.Arms | PartFlags.Legs | PartFlags.Heart | PartFlags.Brains
                | PartFlags.Guts | PartFlags.Hands | PartFlags.Feet | PartFlags.Fingers
                | PartFlags.Ear | PartFlags.Eye,
            human.Parts);

        // Pixies add wings, which is the letter 'P'.
        Assert.True(RaceTable.Lookup("pixie")!.Parts.HasFlag(PartFlags.Wings));

        // Draconians add a tail, which is 'Q'.
        Assert.True(RaceTable.Lookup("draconian")!.Parts.HasFlag(PartFlags.Tail));
    }

    [Fact]
    public void EveryRaceHasTheHumanoidForm()
    {
        foreach (PlayerRace race in RaceTable.Playable)
        {
            Assert.Equal(
                FormFlags.Edible | FormFlags.Sentient | FormFlags.Biped | FormFlags.Mammal,
                race.Form);
        }
    }
}
