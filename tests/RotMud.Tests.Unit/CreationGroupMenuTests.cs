using System.Text;
using RotMud.Core.Domain;
using RotMud.Core.Progression;

namespace RotMud.Tests.Unit;

/// <summary>
/// The customization menu behind <c>CON_GEN_GROUPS</c>: the <c>parse_gen_groups</c> words,
/// the two cost listings, and the <c>done</c> branch of <c>nanny</c>.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class CreationGroupMenuTests
{
    private const int Warrior = 3;

    [Fact]
    public void AddingAGroupChargesItsRatingAndLiftsTheCost()
    {
        Character character = NewCharacter(points: 40);
        int weaponsmaster = GroupTable.Lookup("weaponsmaster");
        int rating = GroupTable.RatingOf(weaponsmaster, character.Class);
        long before = Experience.Cost(character);

        GroupMenu menu = new(character);
        string text = Run(menu, "add weaponsmaster");

        Assert.Contains("weaponsmaster group added", text, StringComparison.Ordinal);
        Assert.Equal(40 + rating, character.CreationPoints);
        Assert.True(menu.IsGroupChosen(weaponsmaster));
        Assert.True(character.KnowsGroup(weaponsmaster));

        // The figure the listing prints is the one the new total prices.
        Assert.Equal(Experience.CostAt(character, character.CreationPoints), Experience.Cost(character));
        Assert.True(Experience.Cost(character) > before);
    }

    [Fact]
    public void AddingASkillOnItsOwnChargesItsRating()
    {
        // A warrior cannot buy combat, but dodge is on the thief list, so find a skill the
        // class is offered rather than hard-coding one.
        Character character = NewCharacter(points: 40);
        int skill = FirstOfferedSkill(character);

        Assert.True(skill > 0, "the warrior should be offered at least one skill");

        GroupMenu menu = new(character);
        string text = Run(menu, "add " + SkillTable.NameOf(skill).ToString());

        Assert.Contains("skill added", text, StringComparison.Ordinal);
        Assert.Equal(40 + SkillTable.RatingOf(skill, character.Class), character.CreationPoints);
        Assert.Equal(1, character.GetLearned(skill));
        Assert.True(menu.IsSkillChosen(skill));
    }

    [Fact]
    public void AddingRefusesWhatIsAlreadyKnownUnavailableOrTooExpensive()
    {
        GroupMenu menu = new(NewCharacter(points: 0));

        // The class base group and the basic group are granted before the menu opens.
        Assert.Contains(
            "You already know that group!",
            Run(menu, "add warrior basics"),
            StringComparison.Ordinal);
        Assert.Contains(
            "You already know that group!",
            Run(menu, "add rom basics"),
            StringComparison.Ordinal);

        // A mage package costs a warrior nothing to buy because it is not on offer.
        Assert.Contains(
            "That group is not available.",
            Run(menu, "add mage default"),
            StringComparison.Ordinal);

        // A spell is never purchasable here, whatever the class.
        Assert.Contains(
            "That skill is not available.",
            Run(menu, "add fireball"),
            StringComparison.Ordinal);

        Assert.Contains(
            "No skills or groups by that name...",
            Run(menu, "add wombat"),
            StringComparison.Ordinal);
        Assert.Contains(
            "You must provide a skill name.",
            Run(menu, "add"),
            StringComparison.Ordinal);

        // 200 creation points already price a level at 256000, and the warrior's
        // weaponsmaster package costs twenty more, which crosses the half million ceiling.
        GroupMenu rich = new(NewCharacter(points: 200));

        Assert.Contains(
            "That will take you over the Exp/Level limit.",
            Run(rich, "add weaponsmaster"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void DroppingAGroupRefundsItAndKeepsWhatAnotherGroupStillPaysFor()
    {
        Character character = NewCharacter(points: 0);
        GroupMenu menu = new(character);
        int weaponsmaster = GroupTable.Lookup("weaponsmaster");
        int warriorDefault = GroupTable.Lookup("warrior default");
        int axe = SkillTable.Lookup("axe");

        Run(menu, "add weaponsmaster");
        Run(menu, "add warrior default");

        int charged = character.CreationPoints;

        Assert.Equal(
            GroupTable.RatingOf(weaponsmaster, character.Class)
                + GroupTable.RatingOf(warriorDefault, character.Class),
            charged);
        Assert.True(character.KnowsSkill(axe));

        string text = Run(menu, "drop weaponsmaster");

        Assert.Contains("Group dropped.", text, StringComparison.Ordinal);
        Assert.False(menu.IsGroupChosen(weaponsmaster));
        Assert.Equal(
            GroupTable.RatingOf(warriorDefault, character.Class),
            character.CreationPoints);

        // The warrior default package still contains the weaponsmaster group, so the skills it
        // pays for come back; the C loop that should do this never runs.
        Assert.True(character.KnowsSkill(axe));
    }

    [Fact]
    public void DroppingASkillRefundsIt()
    {
        Character character = NewCharacter(points: 40);
        int skill = FirstOfferedSkill(character);
        GroupMenu menu = new(character);

        Run(menu, "add " + SkillTable.NameOf(skill).ToString());

        int charged = character.CreationPoints;
        string text = Run(menu, "drop " + SkillTable.NameOf(skill).ToString());

        Assert.Contains("Skill dropped.", text, StringComparison.Ordinal);
        Assert.Equal(40, character.CreationPoints);
        Assert.True(character.CreationPoints < charged);
        Assert.Equal(0, character.GetLearned(skill));
    }

    [Fact]
    public void DroppingSomethingNotBoughtIsRefused()
    {
        GroupMenu menu = new(NewCharacter(points: 40));

        Assert.Contains(
            "You haven't bought any such skill or group.",
            Run(menu, "drop combat"),
            StringComparison.Ordinal);
        Assert.Contains(
            "You must provide a skill to drop.",
            Run(menu, "drop"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void DonePrintsBothFiguresAndTopsTrainingUp()
    {
        Character character = NewCharacter(points: 0);
        GroupMenu menu = new(character);
        StringBuilder output = new();

        menu.Done(output);

        string text = output.ToString();

        Assert.Contains("Creation points: 0", text, StringComparison.Ordinal);
        Assert.Contains("Experience per level: 1000", text, StringComparison.Ordinal);

        // (40 - 0 + 1) / 2, from the ch->pcdata->points < 40 branch.
        Assert.Equal(20, character.Train);

        // ... which the level zero block of CON_READ_MOTD then overwrites with 23.
        CharacterCreation.Finish(character);

        Assert.Equal(CharacterCreation.StartingTrain, character.Train);
    }

    [Fact]
    public void DoneLeavesTrainingAloneAtFortyPointsOrMore()
    {
        Character character = NewCharacter(points: 44);
        GroupMenu menu = new(character);
        StringBuilder output = new();

        menu.Done(output);

        Assert.Contains("Creation points: 44", output.ToString(), StringComparison.Ordinal);
        Assert.NotEqual(20, character.Train);
    }

    [Fact]
    public void TheListsShowWhatIsLeftAndWhatWasBought()
    {
        Character character = NewCharacter(points: 40);
        GroupMenu menu = new(character);
        StringBuilder output = new();

        GroupCosts.ListAvailable(character, menu, output);

        string available = output.ToString();

        Assert.Contains("group", available, StringComparison.Ordinal);
        Assert.Contains("cp", available, StringComparison.Ordinal);
        Assert.Contains("weaponsmaster", available, StringComparison.Ordinal);
        Assert.Contains("Creation points: 40", available, StringComparison.Ordinal);
        Assert.Contains("Experience per level: 1000", available, StringComparison.Ordinal);

        // A granted group is not offered again, and neither is a spell.
        Assert.DoesNotContain("warrior basics", available, StringComparison.Ordinal);
        Assert.DoesNotContain("fireball", available, StringComparison.Ordinal);

        Run(menu, "add weaponsmaster");

        output.Clear();
        GroupCosts.ListChosen(character, menu, output);

        string chosen = output.ToString();

        Assert.Contains("weaponsmaster", chosen, StringComparison.Ordinal);
        Assert.Contains("Creation points: 60", chosen, StringComparison.Ordinal);
    }

    [Fact]
    public void InfoListsTheMembersOfAGroupAndRefusesAnUnknownOne()
    {
        Character character = NewCharacter(points: 40);
        StringBuilder output = new();

        GroupCosts.ListGroups(character, "weaponsmaster", output);

        string members = output.ToString();

        Assert.Contains("axe", members, StringComparison.Ordinal);
        Assert.Contains("polearm", members, StringComparison.Ordinal);

        output.Clear();
        GroupCosts.ListGroups(character, "wombat", output);

        Assert.Contains("No group of that name exist.", output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void TheMenuReachesTheHelpEntriesThroughItsCallback()
    {
        GroupMenu menu = new(NewCharacter(points: 0));
        StringBuilder output = new();

        bool handled = menu.Parse("premise", output, topic => "the " + topic + " text");

        Assert.True(handled);
        Assert.Contains("the premise text", output.ToString(), StringComparison.Ordinal);

        output.Clear();
        handled = menu.Parse("help", output, _ => "the group help text");

        Assert.True(handled);
        Assert.Contains("the group help text", output.ToString(), StringComparison.Ordinal);

        output.Clear();
        Assert.Contains("No help on that word.", Run(menu, "help wombat"), StringComparison.Ordinal);
    }

    [Fact]
    public void AnUnknownWordIsNotHandled()
    {
        GroupMenu menu = new(NewCharacter(points: 0));
        StringBuilder output = new();

        Assert.False(menu.Parse("wombat", output, _ => null));
        Assert.False(menu.Parse("", output, _ => null));

        // "done" belongs to nanny, which tests the whole word before the parser sees it.
        Assert.False(menu.Parse("done", output, _ => null));
    }

    [Fact]
    public void TheMenuWordsMatchTheSourcePrefixes()
    {
        GroupMenu menu = new(NewCharacter(points: 40));
        StringBuilder output = new();

        // list is tested before learned, so the single letter reaches list.
        Assert.True(menu.Parse("l", output, _ => null));
        Assert.Contains("Creation points: 40", output.ToString(), StringComparison.Ordinal);

        // drop is the one word compared in full.
        output.Clear();
        Assert.False(menu.Parse("dro", output, _ => null));
    }

    private static Character NewCharacter(int points)
    {
        Character character = new(0, "Tester")
        {
            Race = RaceTable.Lookup("human")!.Index,
            Class = Warrior,
            Sex = 1,
            PermStats = [13, 13, 13, 13, 13],
            CreationPoints = points,
        };

        SkillGrants.GrantStartingSkills(character);
        return character;
    }

    private static string Run(GroupMenu menu, string line)
    {
        StringBuilder output = new();
        menu.Parse(line, output, _ => null);
        return output.ToString();
    }

    /// <summary>The first plain skill the class is offered, in skill table order.</summary>
    /// <remarks>
    /// Names the group table also answers to are skipped, because <c>add</c> looks a group up
    /// first: <c>shield</c> is a prefix of the <c>shielding</c> group.
    /// </remarks>
    private static int FirstOfferedSkill(Character character)
    {
        for (int skill = 0; skill < SkillTable.Count; skill++)
        {
            if (SkillTable.IsSpell(skill)
                || SkillTable.RatingOf(skill, character.Class) <= 0
                || character.KnowsSkill(skill)
                || GroupTable.Lookup(SkillTable.NameOf(skill)) >= 0)
            {
                continue;
            }

            return skill;
        }

        return -1;
    }
}
