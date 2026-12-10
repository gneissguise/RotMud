using RotMud.Commands.Interp;
using RotMud.Commands.Verbs;
using RotMud.Core.Combat;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests.Unit;

/// <summary>
/// The player preference verbs: <c>alias</c>, <c>unalias</c>, <c>prefix</c>, <c>title</c>,
/// <c>description</c>, <c>nosummon</c>, <c>notran</c>, <c>forget</c>, <c>remember</c>, and
/// <c>outfit</c>, plus the input rewrite they depend on.
/// </summary>
/// <remarks>
/// The alias cases run through <see cref="Interpreter"/> rather than calling the handler,
/// because the interesting half of an alias is the substitution the input pass performs before
/// dispatch, not the table it writes to.
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class PreferenceCommandTests
{
    [Fact]
    public void Alias_StoresThePairAndReportsIt()
    {
        Fixture f = Setup();

        string text = f.Run("alias k kill");

        Assert.Contains("k is now aliased to 'kill'.", text, StringComparison.Ordinal);
        Assert.Equal(new CommandAlias("k", "kill"), Assert.Single(f.Actor.Aliases));
    }

    [Fact]
    public void Alias_LowercasesTheNameTheWayOneArgumentDoes()
    {
        Fixture f = Setup();

        f.Run("alias KI kill");

        Assert.Equal("ki", f.Actor.Aliases[0].Name);
    }

    [Fact]
    public void Alias_WithoutArguments_ListsWhatIsDefined()
    {
        Fixture f = Setup();

        f.Actor.Aliases.Add(new CommandAlias("k", "kill"));

        string text = f.Run("alias");

        Assert.Contains(PreferenceCommands.AliasesHeader, text, StringComparison.Ordinal);
        Assert.Contains("    k:  kill", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Alias_WithoutArguments_SaysWhenNothingIsDefined()
    {
        Fixture f = Setup();

        Assert.Contains(PreferenceCommands.NoAliasesLine, f.Run("alias"), StringComparison.Ordinal);
    }

    [Fact]
    public void Alias_WithOneWord_ReportsTheSubstitution()
    {
        Fixture f = Setup();

        f.Actor.Aliases.Add(new CommandAlias("k", "kill"));

        Assert.Contains("k aliases to 'kill'.", f.Run("alias k"), StringComparison.Ordinal);
    }

    [Fact]
    public void Alias_WithOneUnknownWord_SaysItIsNotDefined()
    {
        Fixture f = Setup();

        Assert.Contains("That alias is not defined.", f.Run("alias nope"), StringComparison.Ordinal);
    }

    [Fact]
    public void Alias_RefusesAreservedName()
    {
        Fixture f = Setup();

        Assert.Contains(PreferenceCommands.ReservedAliasLine, f.Run("alias unalias y"), StringComparison.Ordinal);
        Assert.Contains(PreferenceCommands.ReservedAliasLine, f.Run("alias alias y"), StringComparison.Ordinal);
        Assert.Empty(f.Actor.Aliases);
    }

    [Fact]
    public void Alias_RefusesASubstitutionThatWouldShadowAnEditor()
    {
        Fixture f = Setup();

        string text = f.Run("alias k delete");

        Assert.Contains(PreferenceCommands.ForbiddenAliasLine, text, StringComparison.Ordinal);
        Assert.Empty(f.Actor.Aliases);
    }

    [Fact]
    public void Alias_RedefinesAnExistingName()
    {
        Fixture f = Setup();

        f.Run("alias k kill");
        string text = f.Run("alias k kick");

        Assert.Contains("k is now realiased to 'kick'.", text, StringComparison.Ordinal);
        Assert.Equal(new CommandAlias("k", "kick"), Assert.Single(f.Actor.Aliases));
    }

    [Fact]
    public void Alias_StopsAtTheLimit()
    {
        Fixture f = Setup();

        for (int index = 0; index < PlayerLimits.MaxAliases; index++)
        {
            f.Run($"alias a{index} say one");
        }

        Assert.Contains(PreferenceCommands.AliasLimitLine, f.Run("alias extra say two"), StringComparison.Ordinal);
        Assert.Equal(PlayerLimits.MaxAliases, f.Actor.Aliases.Count);
    }

    [Fact]
    public void Unalias_RemovesTheNameAndClosesTheGap()
    {
        Fixture f = Setup();

        f.Actor.Aliases.Add(new CommandAlias("a", "say one"));
        f.Actor.Aliases.Add(new CommandAlias("b", "say two"));
        f.Actor.Aliases.Add(new CommandAlias("c", "say three"));

        string text = f.Run("unalias b");

        Assert.Contains("Alias removed.", text, StringComparison.Ordinal);
        Assert.Equal(["a", "c"], f.Actor.Aliases.Select(alias => alias.Name));
    }

    [Fact]
    public void Unalias_OfAnUnknownName_Refuses()
    {
        Fixture f = Setup();

        Assert.Contains(PreferenceCommands.NoSuchAliasLine, f.Run("unalias nope"), StringComparison.Ordinal);
    }

    [Fact]
    public void Unalias_WithNoArgument_TakesTheDeadSourceBranch()
    {
        Fixture f = Setup();

        // The source's "Unalias what?" test compares a pointer with a character literal, so an
        // empty argument falls through to the no-such-alias refusal instead.
        Assert.Contains(PreferenceCommands.NoSuchAliasLine, f.Run("unalias"), StringComparison.Ordinal);
    }

    [Fact]
    public void Interpreter_ExpandsAnAliasBeforeItDispatches()
    {
        Fixture f = Setup();

        f.Actor.Aliases.Add(new CommandAlias("e", "emote"));

        string text = f.Run("e waves.");

        Assert.Contains("waves.", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Huh?", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Interpreter_DoesNotExpandAnAliasInsideTheAliasCommand()
    {
        Fixture f = Setup();

        f.Actor.Aliases.Add(new CommandAlias("alias", "say oops"));

        string text = f.Run("alias k kill");

        Assert.Contains("k is now aliased to 'kill'.", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Interpreter_PrependsThePrefixToEveryLine()
    {
        Fixture f = Setup();

        f.Actor.Prefix = "say";

        string text = f.Run("hello");

        Assert.Contains("hello", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Huh?", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Interpreter_LeavesThePrefixCommandAlone()
    {
        Fixture f = Setup(immortal: true);

        f.Actor.Prefix = "say";

        string text = f.Run("prefix");

        Assert.Contains("Prefix removed.", text, StringComparison.Ordinal);
        Assert.Equal("", f.Actor.Prefix);
    }

    [Fact]
    public void Prefix_SetsChangesAndClears()
    {
        Fixture f = Setup(immortal: true);

        Assert.Contains("Prefix set to say hi.", f.Run("prefix say hi"), StringComparison.Ordinal);
        Assert.Equal("say hi", f.Actor.Prefix);

        Assert.Contains("Prefix changed to say bye.", f.Run("prefix say bye"), StringComparison.Ordinal);
        Assert.Equal("say bye", f.Actor.Prefix);

        Assert.Contains("Prefix removed.", f.Run("prefix"), StringComparison.Ordinal);
        Assert.Equal("", f.Actor.Prefix);
    }

    [Fact]
    public void Prefix_WithNothingToClear_Refuses()
    {
        Fixture f = Setup(immortal: true);

        Assert.Contains("You have no prefix to clear.", f.Run("prefix"), StringComparison.Ordinal);
    }

    [Fact]
    public void Title_AddsTheLeadingSpaceAndTheColourReset()
    {
        Fixture f = Setup();

        string text = f.Run("title the Bold");

        Assert.Contains("Ok.", text, StringComparison.Ordinal);
        Assert.Equal(" the Bold{x", f.Actor.Title);
    }

    [Fact]
    public void Title_KeepsPunctuationTight()
    {
        Fixture f = Setup();

        f.Run("title , the Bold");

        Assert.Equal(", the Bold{x", f.Actor.Title);
    }

    [Fact]
    public void Title_IsCutAtFortyFiveCharacters()
    {
        Fixture f = Setup();

        f.Run("title " + new string('a', 60));

        Assert.Equal(PlayerLimits.MaxTitleLength + 2, f.Actor.Title.Length - 1);
        Assert.EndsWith("{x", f.Actor.Title, StringComparison.Ordinal);
        Assert.Equal(" ", f.Actor.Title[..1]);
    }

    [Fact]
    public void Title_DoesNothingWhenTheFlagIsSet()
    {
        Fixture f = Setup();

        f.Actor.Act |= (ActFlags)PlayerFlags.NoTitle;
        f.Actor.Title = " the Untitled{x";

        string text = f.Run("title the Loud");

        Assert.Equal("", text);
        Assert.Equal(" the Untitled{x", f.Actor.Title);
    }

    [Fact]
    public void Title_InTheCorner_RefusesAMortal()
    {
        Fixture f = Setup(roomVnum: RoomVnums.Corner);

        Assert.Contains(PreferenceCommands.TitleCornerLine, f.Run("title the Loud"), StringComparison.Ordinal);
    }

    [Fact]
    public void Description_ReplacesThenAppendsThenDrops()
    {
        Fixture f = Setup();

        f.Run("description A tall figure.");

        Assert.Equal("A tall figure.\n\r", f.Actor.Description);

        f.Run("description + Wearing grey.");

        Assert.Equal("A tall figure.\n\rWearing grey.\n\r", f.Actor.Description);

        f.Run("description -");

        Assert.Equal("A tall figure.\n\r", f.Actor.Description);
    }

    [Fact]
    public void Description_WithNoArgument_ShowsWhatIsStored()
    {
        Fixture f = Setup();

        f.Actor.Description = "A tall figure.\n\r";

        string text = f.Run("description");

        Assert.Contains("Your description is:", text, StringComparison.Ordinal);
        Assert.Contains("A tall figure.", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Description_WhenEmpty_SaysNone()
    {
        Fixture f = Setup();

        Assert.Contains("(None).", f.Run("description"), StringComparison.Ordinal);
    }

    [Fact]
    public void Description_WithNothingToRemove_Refuses()
    {
        Fixture f = Setup();

        Assert.Contains("No lines left to remove.", f.Run("description -"), StringComparison.Ordinal);
    }

    [Fact]
    public void Description_DroppingTheOnlyLine_ClearsIt()
    {
        Fixture f = Setup();

        f.Actor.Description = "A tall figure.\n\r";

        Assert.Contains("Description cleared.", f.Run("description -"), StringComparison.Ordinal);
        Assert.Equal("", f.Actor.Description);
    }

    [Fact]
    public void NoSummon_TogglesThePlayerFlag()
    {
        Fixture f = Setup();

        Assert.Contains("You are now immune to summoning.", f.Run("nosummon"), StringComparison.Ordinal);
        Assert.NotEqual(0UL, (ulong)(f.Actor.Act & (ActFlags)PlayerFlags.NoSummon));

        Assert.Contains("You are no longer immune to summon.", f.Run("nosummon"), StringComparison.Ordinal);
        Assert.Equal(0UL, (ulong)(f.Actor.Act & (ActFlags)PlayerFlags.NoSummon));
    }

    [Fact]
    public void NoSummon_OnAMobile_TogglesTheImmunity()
    {
        Fixture f = Setup();
        Character mobile = CommandFixtures.CreateMobile(f.World, "guard", "the guard", f.Actor.InRoom!);

        string text = RunAs(f, mobile, "nosummon");

        Assert.Contains("You are now immune to summoning.", text, StringComparison.Ordinal);
        Assert.NotEqual(0UL, (ulong)(mobile.Immunity & ImmunityFlags.Summon));
    }

    [Fact]
    public void NoTran_TogglesThePlayerFlag()
    {
        Fixture f = Setup();

        Assert.Contains("You are now immune to transport.", f.Run("notran"), StringComparison.Ordinal);
        Assert.NotEqual(0UL, (ulong)(f.Actor.Act & (ActFlags)PlayerFlags.NoTran));

        Assert.Contains("You are no longer immune to transport.", f.Run("notran"), StringComparison.Ordinal);
        Assert.Equal(0UL, (ulong)(f.Actor.Act & (ActFlags)PlayerFlags.NoTran));
    }

    [Fact]
    public void Forget_AddsAPlayerWhoIsInPlay()
    {
        Fixture f = Setup();
        CommandFixtures.CreatePlayer(f.World, "Rich", f.Actor.InRoom!, level: 20);

        string text = f.Run("forget rich");

        Assert.Contains("You are now deaf to rich.", text, StringComparison.Ordinal);
        Assert.True(f.Actor.IsForgotten("Rich"));
    }

    [Fact]
    public void Forget_RefusesANameThatIsNotPlaying()
    {
        Fixture f = Setup();

        Assert.Contains(PreferenceCommands.NobodyPlayingLine, f.Run("forget nobody"), StringComparison.Ordinal);
    }

    [Fact]
    public void Forget_RefusesYourselfAndAnImmortal()
    {
        Fixture f = Setup();
        CommandFixtures.CreatePlayer(f.World, "God", f.Actor.InRoom!, level: Levels.Immortal);

        Assert.Contains(PreferenceCommands.ForgotSelfLine, f.Run("forget actor"), StringComparison.Ordinal);
        Assert.Contains(
            PreferenceCommands.ImmortalUnforgettableLine,
            f.Run("forget god"),
            StringComparison.Ordinal);
        Assert.Empty(f.Actor.Forgotten);
    }

    [Fact]
    public void Forget_ListsAndThenRemembers()
    {
        Fixture f = Setup();
        CommandFixtures.CreatePlayer(f.World, "Rich", f.Actor.InRoom!, level: 20);

        f.Run("forget rich");

        Assert.Contains(PreferenceCommands.ForgettingHeader, f.Run("forget"), StringComparison.Ordinal);
        Assert.Contains("    rich", f.Run("forget"), StringComparison.Ordinal);

        Assert.Contains("Forget removed.", f.Run("remember rich"), StringComparison.Ordinal);
        Assert.Empty(f.Actor.Forgotten);

        Assert.Contains(
            "No one by that name is forgotten.",
            f.Run("remember rich"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Forget_ReportedWhenNobodyIsForgotten()
    {
        Fixture f = Setup();

        Assert.Contains(PreferenceCommands.NotForgettingLine, f.Run("remember"), StringComparison.Ordinal);
    }

    [Fact]
    public void Forget_StopsAtTheLimit()
    {
        Fixture f = Setup();

        for (int index = 0; index < PlayerLimits.MaxForget; index++)
        {
            f.Actor.Forgotten.Add($"name{index}");
        }

        CommandFixtures.CreatePlayer(f.World, "Rich", f.Actor.InRoom!, level: 20);

        Assert.Contains(PreferenceCommands.ForgetLimitLine, f.Run("forget rich"), StringComparison.Ordinal);
    }

    [Fact]
    public void Forget_SilencesTheForgottenSpeakersChannelMessage()
    {
        Fixture f = Setup();
        Character speaker = CommandFixtures.CreatePlayer(f.World, "Rich", f.Actor.InRoom!, level: 20);

        f.Run("forget rich");
        RunAs(f, speaker, "gossip hello");

        Assert.DoesNotContain("hello", f.Sink.TextFor(f.Actor), StringComparison.Ordinal);
    }

    [Fact]
    public void Outfit_GivesTheFourSchoolPieces()
    {
        Fixture f = Setup(withSchoolRoom: true);

        string text = f.Run("outfit");

        Assert.Contains("Thoth gives you a light.", text, StringComparison.Ordinal);
        Assert.Contains("Thoth gives you a vest.", text, StringComparison.Ordinal);
        Assert.Contains("Thoth gives you a weapon.", text, StringComparison.Ordinal);
        Assert.Contains("Thoth gives you a shield.", text, StringComparison.Ordinal);

        Assert.NotNull(f.Actor.GetEquipment(WearSlots.Light));
        Assert.NotNull(f.Actor.GetEquipment(WearSlots.Body));
        Assert.NotNull(f.Actor.GetEquipment(WearSlots.Wield));
        Assert.NotNull(f.Actor.GetEquipment(WearSlots.Shield));
        Assert.Equal(0, f.Actor.GetEquipment(WearSlots.Light)!.Cost);
    }

    [Fact]
    public void Outfit_GivesNothingTwice()
    {
        Fixture f = Setup(withSchoolRoom: true);

        f.Run("outfit");
        int carried = f.Actor.CarryNumber;

        f.Run("outfit");

        Assert.Equal(carried, f.Actor.CarryNumber);
    }

    [Fact]
    public void Outfit_PicksTheWeaponTheCharacterPractisesMost()
    {
        Fixture f = Setup(withSchoolRoom: true);

        f.Actor.SetLearned(CombatSkills.Dagger, 80);

        f.Run("outfit");

        Assert.Equal(ObjectVnums.SchoolDagger, f.Actor.GetEquipment(WearSlots.Wield)!.Vnum);
    }

    [Fact]
    public void Outfit_RefusesAnyoneAboveTheNewbieLevels()
    {
        Fixture f = Setup(withSchoolRoom: true, level: 10);

        Assert.Contains(OutfitCommand.FindItYourselfLine, f.Run("outfit"), StringComparison.Ordinal);
        Assert.Equal(0, f.Actor.CarryNumber);
    }

    [Fact]
    public void Outfit_GivesNoShieldWhenTheWeaponNeedsTwoHands()
    {
        Fixture f = Setup(withSchoolRoom: true);

        ObjectData polearm = f.World.GetObjectPrototype(ObjectVnums.SchoolPolearm)!;
        polearm.Value[4] = (int)WeaponFlags.TwoHands;

        f.Actor.SetLearned(CombatSkills.Polearm, 90);

        f.Run("outfit");

        Assert.NotNull(f.Actor.GetEquipment(WearSlots.Wield));
        Assert.Null(f.Actor.GetEquipment(WearSlots.Shield));
    }

    [Theory]
    [InlineData("alia", "I'm sorry, alias must be entered in full.")]
    [InlineData("forge", "I'm sorry, forget must be entered in full.")]
    [InlineData("remembe", "I'm sorry, remember must be entered in full.")]
    public void AbbreviatedRows_RefuseToRun(string row, string expected)
    {
        Fixture f = Setup();

        Assert.Contains(expected, f.Run(row), StringComparison.Ordinal);
    }

    [Fact]
    public void PrefixCannotBeAbbreviated()
    {
        Fixture f = Setup(immortal: true);

        Assert.Contains(
            "You cannot abbreviate the prefix command.",
            f.Run("prefi"),
            StringComparison.Ordinal);
    }

    private static string RunAs(Fixture f, Character actor, string line)
    {
        RecordingSink sink = new();
        new Interpreter().Execute(new CommandContext(actor, f.World, sink, new ScriptedRandom(0)), line);
        return sink.TextFor(actor);
    }

    // ----------------------------------------------------------------- scroll

    [Fact]
    public void Scroll_WithoutArgument_ReportsTheVisiblePageLength()
    {
        Fixture f = Setup();

        Assert.Equal("You currently display 24 lines per page.", f.Run("scroll").Trim());
    }

    [Fact]
    public void Scroll_StoresTwoFewerLinesThanItReports()
    {
        Fixture f = Setup();

        Assert.Equal("Scroll set to 30 lines.", f.Run("scroll 30").Trim());
        Assert.Equal(28, f.Actor.Lines);
        Assert.EndsWith("You currently display 30 lines per page.\n", f.Run("scroll"), StringComparison.Ordinal);
    }

    [Fact]
    public void Scroll_AtTheMinimumIsAccepted()
    {
        Fixture f = Setup();

        f.Run("scroll 10");

        Assert.Equal(PageLengths.Minimum - PageLengths.Overhead, f.Actor.Lines);
    }

    [Fact]
    public void Scroll_ZeroDisablesPaging()
    {
        Fixture f = Setup();

        Assert.Equal("Paging disabled.", f.Run("scroll 0").Trim());
        Assert.Equal(0, f.Actor.Lines);
        Assert.EndsWith("You do not page long messages.\n", f.Run("scroll"), StringComparison.Ordinal);
    }

    [Fact]
    public void Scroll_RefusesANonNumber()
    {
        Fixture f = Setup();

        Assert.Equal("You must provide a number.", f.Run("scroll lots").Trim());
        Assert.Equal(PageLengths.Default, f.Actor.Lines);
    }

    [Fact]
    public void Scroll_RefusesAnUnreasonableNumber()
    {
        Fixture f = Setup();

        Assert.Equal("You must provide a reasonable number.", f.Run("scroll 5").Trim());
        Assert.EndsWith("You must provide a reasonable number.\n", f.Run("scroll 500"), StringComparison.Ordinal);
        Assert.Equal(PageLengths.Default, f.Actor.Lines);
    }

    // --------------------------------------------------------------- password

    [Fact]
    public void Password_HandsTheExchangeToTheSink()
    {
        Fixture f = Setup();
        f.Sink.HasCredentialStore = true;

        Assert.Equal("", f.Run("password"));

        Assert.Same(f.Actor, Assert.Single(f.Sink.PasswordChanges));
    }

    [Fact]
    public void Password_WithoutACredentialStore_SaysSo()
    {
        Fixture f = Setup();

        Assert.Equal("You can't change your password here.", f.Run("password").Trim());
        Assert.Single(f.Sink.PasswordChanges);
    }

    [Fact]
    public void Password_ForAMobile_DoesNothing()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Character mobile = CommandFixtures.CreateMobile(world, "guard", "a guard", world.GetRoom(3001)!);
        RecordingSink sink = new() { HasCredentialStore = true };

        PreferenceCommands.Password(new CommandContext(mobile, world, sink, new ScriptedRandom(0)), "old new");

        Assert.Empty(sink.PasswordChanges);
        Assert.Equal("", sink.Text);
    }

    private static Fixture Setup(
        int roomVnum = 3001,
        int level = 5,
        bool immortal = false,
        bool withSchoolRoom = false)
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(roomVnum));
        Room room = world.GetRoom(roomVnum)!;

        Character actor = CommandFixtures.CreatePlayer(world, "Actor", room, level: immortal ? Levels.Immortal : level);

        if (withSchoolRoom)
        {
            foreach (int vnum in SchoolVnums)
            {
                world.AddObjectPrototype(SchoolObject(vnum));
            }
        }

        return new Fixture(world, actor);
    }

    private static readonly int[] SchoolVnums =
    [
        ObjectVnums.SchoolMace,
        ObjectVnums.SchoolDagger,
        ObjectVnums.SchoolSword,
        ObjectVnums.SchoolVest,
        ObjectVnums.SchoolShield,
        ObjectVnums.SchoolBanner,
        ObjectVnums.SchoolSpear,
        ObjectVnums.SchoolStaff,
        ObjectVnums.SchoolAxe,
        ObjectVnums.SchoolFlail,
        ObjectVnums.SchoolWhip,
        ObjectVnums.SchoolPolearm,
    ];

    private static ObjectData SchoolObject(int vnum) =>
        new()
        {
            Vnum = vnum,
            Name = "school item",
            ShortDescription = "a school item",
            Description = "",
            ItemType = vnum == ObjectVnums.SchoolVest || vnum == ObjectVnums.SchoolShield
                ? ItemTypes.Armor
                : ItemTypes.Weapon,
            WearFlags = WearFlags.Take,
            Value = [0, 1, 6, 0, 0],
        };

    private sealed class Fixture(MudWorld world, Character actor)
    {
        public MudWorld World { get; } = world;

        public Character Actor { get; } = actor;

        public RecordingSink Sink { get; } = new();

        public string Run(string line)
        {
            CommandContext context = new(Actor, World, Sink, new ScriptedRandom(0));
            new Interpreter().Execute(context, line);

            return Sink.TextFor(Actor);
        }
    }
}
