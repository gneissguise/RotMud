using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Progression;
using RotMud.Core.Serialization;

namespace RotMud.Tests.Unit;

[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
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

    [Fact]
    public void Races_CarryTheirBonusSkillGroups()
    {
        // pc_race_table[].skills, const.c:721. A race with an empty group list omits the
        // initialiser, which is the source's single empty slot.
        Assert.Empty(RaceTable.Lookup("human")!.Skills);
        Assert.Equal(["sneak", "hide"], RaceTable.Lookup("elf")!.Skills);
        Assert.Equal(["berserk"], RaceTable.Lookup("dwarf")!.Skills);
        Assert.Equal(["bash", "fast healing"], RaceTable.Lookup("giant")!.Skills);
        Assert.Empty(RaceTable.Lookup("pixie")!.Skills);
        Assert.Equal(["sneak", "hide"], RaceTable.Lookup("halfling")!.Skills);
        Assert.Equal(["fast healing"], RaceTable.Lookup("halforc")!.Skills);
        Assert.Equal(["sneak", "hide"], RaceTable.Lookup("goblin")!.Skills);
        Assert.Empty(RaceTable.Lookup("halfelf")!.Skills);
        Assert.Empty(RaceTable.Lookup("avian")!.Skills);
        Assert.Empty(RaceTable.Lookup("gnome")!.Skills);
        Assert.Equal(["fast healing"], RaceTable.Lookup("draconian")!.Skills);
        Assert.Equal(["enhanced damage"], RaceTable.Lookup("centaur")!.Skills);
        Assert.Empty(RaceTable.Lookup("gnoll")!.Skills);
        Assert.Equal(["second attack"], RaceTable.Lookup("heucuva")!.Skills);
        Assert.Equal(["meditation"], RaceTable.Lookup("kenku")!.Skills);
        Assert.Equal(["enhanced damage"], RaceTable.Lookup("minotaur")!.Skills);
        Assert.Empty(RaceTable.Lookup("satyr")!.Skills);
        Assert.Equal(["fast healing"], RaceTable.Lookup("titan")!.Skills);
    }

    [Fact]
    public void EveryBonusSkillGroupIsASkillTableRow()
    {
        foreach (PlayerRace race in RaceTable.Playable)
        {
            // The source sized the group list at five, and every name it holds is also a
            // skill, which is why group_add resolves it through the skill half of its lookup.
            Assert.True(race.Skills.Length <= 5);

            foreach (string name in race.Skills)
            {
                Assert.True(SkillTable.Lookup(name) > 0, name);
            }
        }
    }
}

[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class RaceSkillTests
{
    [Fact]
    public void Creation_GrantsTheRaceBonusGroups()
    {
        Character elf = NewCharacter("elf");
        SkillGrants.GrantStartingSkills(elf);

        Assert.True(elf.KnowsSkill(SkillTable.Lookup("sneak")));
        Assert.True(elf.KnowsSkill(SkillTable.Lookup("hide")));

        Character giant = NewCharacter("giant");
        SkillGrants.GrantStartingSkills(giant);

        Assert.True(giant.KnowsSkill(SkillTable.Lookup("bash")));
        Assert.True(giant.KnowsSkill(SkillTable.Lookup("fast healing")));
    }

    [Fact]
    public void Creation_LeavesARaceWithoutBonusGroupsAlone()
    {
        Character human = NewCharacter("human");
        SkillGrants.GrantStartingSkills(human);

        Assert.False(human.KnowsSkill(SkillTable.Lookup("sneak")));
        Assert.False(human.KnowsSkill(SkillTable.Lookup("hide")));
    }

    [Fact]
    public void AStoredDocumentWithoutTheRaceGroupsGainsThemOnLoad()
    {
        CharacterSaveData stored = Stored("elf", learned: []);

        Assert.True(SaveDataMigrator.TryPrepare(stored, out CharacterSaveData prepared, out _));

        Assert.Equal(CharacterSaveData.CurrentVersion, prepared.Version);
        Assert.Equal(1, prepared.Learned[SkillTable.Lookup("sneak")]);
        Assert.Equal(1, prepared.Learned[SkillTable.Lookup("hide")]);
    }

    [Fact]
    public void AStoredDocumentKeepsSkillTrainingItAlreadyHas()
    {
        int sneak = SkillTable.Lookup("sneak");
        int[] learned = new int[SkillTable.Count];
        learned[sneak] = 40;

        Assert.True(SaveDataMigrator.TryPrepare(Stored("elf", learned), out CharacterSaveData prepared, out _));

        Assert.Equal(40, prepared.Learned[sneak]);
        Assert.Equal(1, prepared.Learned[SkillTable.Lookup("hide")]);
    }

    [Fact]
    public void AStoredDocumentForARaceWithoutGroupsIsLeftAlone()
    {
        int[] learned = new int[SkillTable.Count];
        CharacterSaveData stored = Stored("human", learned);

        Assert.True(SaveDataMigrator.TryPrepare(stored, out CharacterSaveData prepared, out _));

        Assert.Equal(CharacterSaveData.CurrentVersion, prepared.Version);
        Assert.Same(stored.Learned, prepared.Learned);
    }

    private static Character NewCharacter(string raceName)
    {
        Character character = new(0, "Tester")
        {
            Race = RaceTable.Lookup(raceName)!.Index,
            Class = 3,
            Sex = 1,
            PermStats = [13, 13, 13, 13, 13],
        };

        return character;
    }

    private static CharacterSaveData Stored(string raceName, int[] learned) =>
        new()
        {
            Version = 1,
            Name = "Tester",
            Race = RaceTable.Lookup(raceName)!.Index,
            Class = 3,
            Sex = 1,
            Learned = learned,
        };
}
