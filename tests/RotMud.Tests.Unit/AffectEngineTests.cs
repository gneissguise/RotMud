using RotMud.Core.Affects;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests.Unit;

/// <summary>
/// The affect list: what adding, joining, stripping, and removing an affect does to the flags
/// and the live numbers.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class AffectEngineTests
{
    [Fact]
    public void Add_AppliesTheArmourModifierToEverySlot()
    {
        Character ch = Player();
        ch.ArmorClass = [100, 100, 100, 100];

        AffectEngine.Add(ch, Armor(level: 10));

        Assert.All(ch.ArmorClass, value => Assert.Equal(80, value));
        Assert.Single(ch.Affects);
    }

    [Fact]
    public void Remove_UndoesTheModifierAndTheFlag()
    {
        Character ch = Player();
        Affect sanctuary = Sanctuary(level: 12);

        Affect stored = AffectEngine.Add(ch, sanctuary);
        Assert.True((ch.ShieldedBy & ShieldFlags.Sanctuary) != 0);

        Assert.True(AffectEngine.Remove(ch, stored));

        Assert.Empty(ch.Affects);
        Assert.False((ch.ShieldedBy & ShieldFlags.Sanctuary) != 0);
    }

    [Fact]
    public void Remove_KeepsTheFlagWhenAnotherAffectStillCarriesIt()
    {
        Character ch = Player();
        Affect first = AffectEngine.Add(ch, Sanctuary(level: 6));
        AffectEngine.Add(ch, Sanctuary(level: 6));

        AffectEngine.Remove(ch, first);

        Assert.True((ch.ShieldedBy & ShieldFlags.Sanctuary) != 0);
    }

    [Fact]
    public void Add_AdjustsAnAttributeThroughModStats()
    {
        Character ch = Player();
        ch.PermStats = [13, 13, 13, 13, 13];

        AffectEngine.Add(ch, new Affect
        {
            Where = AffectWhere.Affects,
            Type = 1,
            Level = 5,
            Duration = 6,
            Location = ApplyLocations.Strength,
            Modifier = 2,
        });

        Assert.Equal(15, ch.GetCurrentStat(Stats.Strength));
    }

    [Fact]
    public void Add_AdjustsTheHitPointMaximum()
    {
        Character ch = Player();
        ch.Vitals.MaxHit = 100;
        ch.Vitals.Hit = 100;

        AffectEngine.Add(ch, new Affect
        {
            Where = AffectWhere.Affects,
            Type = 1,
            Level = 5,
            Duration = 6,
            Location = ApplyLocations.Hit,
            Modifier = 25,
        });

        Assert.Equal(125, ch.Vitals.MaxHit);
    }

    [Fact]
    public void Join_AveragesTheLevelAndAddsDurationAndModifier()
    {
        Character ch = Player();

        AffectEngine.Add(ch, new Affect
        {
            Where = AffectWhere.Affects,
            Type = 7,
            Level = 10,
            Duration = 4,
            Location = ApplyLocations.Strength,
            Modifier = -1,
        });

        AffectEngine.Join(ch, new Affect
        {
            Where = AffectWhere.Affects,
            Type = 7,
            Level = 20,
            Duration = 6,
            Location = ApplyLocations.Strength,
            Modifier = -1,
        });

        Affect merged = Assert.Single(ch.Affects);
        Assert.Equal(15, merged.Level);
        Assert.Equal(10, merged.Duration);
        Assert.Equal(-2, merged.Modifier);
        Assert.Equal(11, ch.GetCurrentStat(Stats.Strength));
    }

    [Fact]
    public void Strip_RemovesEveryAffectOfOneSpell()
    {
        Character ch = Player();
        AffectEngine.Add(ch, Armor(level: 10));
        AffectEngine.Add(ch, Armor(level: 10));
        AffectEngine.Add(ch, Sanctuary(level: 6));

        int removed = AffectEngine.Strip(ch, SpellSlot("armor"));

        Assert.Equal(2, removed);
        Assert.Single(ch.Affects);
    }

    [Fact]
    public void Find_ReturnsTheFirstAffectOfASpell()
    {
        Character ch = Player();
        Affect armor = AffectEngine.Add(ch, Armor(level: 10));

        Assert.Same(armor, AffectEngine.Find(ch, SpellSlot("armor")));
        Assert.Null(AffectEngine.Find(ch, SpellSlot("shield")));
        Assert.True(AffectEngine.IsAffected(ch, SpellSlot("armor")));
    }

    private static int SpellSlot(string name) => SkillTable.Lookup(name);

    [Fact]
    public void RemoveAt_UndoesTheAffectAtTheKnownIndex()
    {
        Character ch = Player();

        AffectEngine.Add(ch, Armor(level: 10));
        AffectEngine.Add(ch, Sanctuary(level: 12));
        Assert.Equal(2, ch.Affects.Count);
        Assert.True((ch.ShieldedBy & ShieldFlags.Sanctuary) != 0);

        // Add prepends, so the sanctuary added last is at index 0.
        Assert.True(AffectEngine.RemoveAt(ch, 0));

        Assert.Single(ch.Affects);
        Assert.False((ch.ShieldedBy & ShieldFlags.Sanctuary) != 0);
    }

    [Fact]
    public void RemoveAt_RefusesAnIndexOutsideTheList()
    {
        Character ch = Player();
        AffectEngine.Add(ch, Armor(level: 10));

        Assert.False(AffectEngine.RemoveAt(ch, 1));
        Assert.False(AffectEngine.RemoveAt(ch, -1));
        Assert.Single(ch.Affects);
    }

    private static Character Player() =>
        new(1, "tester")
        {
            Level = 20,
            Class = 0,
            Alignment = 0,
            Position = Positions.Standing,
            DefaultPosition = Positions.Standing,
        };

    [Fact]
    public void Remove_ASexChangeThatLandsOutsideTheThreeSexes_RestoresTheTrueSex()
    {
        Character ch = Player();
        ch.Sex = 1;
        ch.TrueSex = 1;

        Affect first = AffectEngine.Add(ch, SexChange());
        AffectEngine.Add(ch, SexChange());

        Assert.Equal(5, ch.Sex);

        Assert.True(AffectEngine.Remove(ch, first));

        // Five less two is three, which is not a sex, so the character returns to their own.
        Assert.Equal(1, ch.Sex);
    }

    private static Affect Armor(int level) => new()
    {
        Where = AffectWhere.Affects,
        Type = SpellSlot("armor"),
        Level = level,
        Duration = 24,
        Location = ApplyLocations.ArmorClass,
        Modifier = -20,
    };

    private static Affect Sanctuary(int level) => new()
    {
        Where = AffectWhere.Shields,
        Type = SpellSlot("sanctuary"),
        Level = level,
        Duration = level / 6,
        BitVector = (ulong)ShieldFlags.Sanctuary,
    };

    private static Affect SexChange() => new()
    {
        Where = AffectWhere.Affects,
        Type = SpellSlot("change sex"),
        Level = 10,
        Duration = 10,
        Location = ApplyLocations.Sex,
        Modifier = 2,
    };
}
