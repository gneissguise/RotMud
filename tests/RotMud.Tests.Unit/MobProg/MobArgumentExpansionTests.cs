using RotMud.Commands.MobCmds;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests.Unit;

/// <summary>
/// The <c>expand_arg</c> port: every <c>$</c> token with the character it names present and with it
/// absent, and the tokens the source does not know.
/// </summary>
/// <remarks>
/// <para>
/// A MobProg speaks entirely in these tokens, so one wired to the wrong character produces a program
/// that reads plausibly and says the wrong thing: every token answered <c>someone</c> for the wrong
/// actor before this sweep existed, because the eight second-character tokens read the trigger's
/// first character. The table below is the source's own switch, in its order, and each row says what
/// the token must expand to when its actor is there and when it is not.
/// </para>
/// <para>
/// This is the highest-value expansion in the engine to enumerate, because the source's switch has
/// three families that look alike: the character the trigger fired for (<c>$n $N $e $m $s</c>), the
/// trigger's second character (<c>$t $T $E $M $S</c>), and one random player in the room
/// (<c>$r $R $J $K $L</c>), plus the two objects and the mobile's own name and pronouns.
/// </para>
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class MobArgumentExpansionTests
{
    /// <summary>Every token of the source's switch, with what it expands to and its fallback.</summary>
    /// <remarks>
    /// The three sex tables are read with <c>URANGE(0, sex, 2)</c>, so the mobile is female here and
    /// the two characters are male and female in turn, which is what makes a pronoun row a statement
    /// about the actor rather than about the table.
    /// </remarks>
    public static TheoryData<string, string, string> Tokens { get; } = new()
    {
        { "$i", "guard", "guard" },
        { "$I", "the guard", "the guard" },
        { "$n", "Bob", "someone" },
        { "$N", "Bob", "someone" },
        { "$t", "Carol", "someone" },
        { "$T", "Carol", "someone" },
        { "$r", "Dave", "someone" },
        { "$R", "Bob", "someone" },
        { "$q", "Dave", "someone" },
        { "$Q", "Dave", "someone" },
        { "$j", "she", "she" },
        { "$e", "he", "someone" },
        { "$E", "she", "someone" },
        { "$J", "he", "someone" },
        { "$X", "he", "someone" },
        { "$k", "her", "her" },
        { "$m", "him", "someone" },
        { "$M", "her", "someone" },
        { "$K", "him", "someone" },
        { "$Y", "him", "someone" },
        { "$l", "her", "her" },
        { "$s", "his", "someone's" },
        { "$S", "her", "someone's" },
        { "$L", "his", "someone's" },
        { "$Z", "his", "someone's" },
        { "$o", "sword", "something" },
        { "$O", "a sword", "something" },
        { "$p", "shield", "something" },
        { "$P", "a shield", "something" },
    };

    /// <summary>
    /// Every token names the character the source says it does, and falls back to <c>someone</c> or
    /// <c>something</c> when that character is not there.
    /// </summary>
    /// <param name="token">Token, with its <c>$</c>.</param>
    /// <param name="present">What it expands to when its actor is in the room.</param>
    /// <param name="absent">What it expands to when its actor is not.</param>
    [Theory]
    [MemberData(nameof(Tokens))]
    public void EveryTokenNamesItsOwnActor(string token, string present, string absent)
    {
        Assert.Equal(present, Expand(token, Actor.Present));
        Assert.Equal(absent, Expand(token, Actor.Absent));
    }

    /// <summary>
    /// A token the source does not implement prints the marker a builder sees, rather than passing
    /// through or vanishing. <c>expand_arg</c>'s <c>default</c> is <c> &lt;@@@&gt; </c>, which is why
    /// an unknown token is loud in a program's own output.
    /// </summary>
    /// <param name="token">Letter the source has no case for.</param>
    [Theory]
    [InlineData("$a")]
    [InlineData("$A")]
    [InlineData("$d")]
    [InlineData("$D")]
    [InlineData("$x")]
    [InlineData("$z")]
    public void ATokenTheSourceDoesNotKnowIsMarked(string token) =>
        Assert.Equal(" <@@@> ", Expand(token, Actor.Present));

    /// <summary>A <c>$</c> at the end of a line has no token after it, and the port drops it.</summary>
    [Fact]
    public void ATrailingDollarIsDropped()
    {
        // The source reads the terminating NUL as a code, which falls to its default, and then jumps
        // its pointer one past the end. The port stops at the end of the span instead, so the dollar
        // is dropped rather than read as a code.
        string expanded = Expand("name $", Actor.Present);

        Assert.Equal("name ", expanded);
    }

    /// <summary>
    /// <c>$</c> is not an escape: two of them are the marker twice, which is what the source's switch
    /// does with a code it does not know.
    /// </summary>
    [Fact]
    public void ADollarIsNotEscapable() => Assert.Equal("x  <@@@>  <@@@> ", Expand("x $ $x", Actor.Present));

    /// <summary>An empty format expands to nothing and rents no buffer.</summary>
    [Fact]
    public void AnEmptyLineExpandsToNothing() => Assert.Equal("", Expand("", Actor.Present));

    /// <summary>
    /// The source's <c>$R</c> bug is kept: it chooses a random character but then prints the long name
    /// of <c>ch</c>, so a builder sees the wrong actor when the pick is somebody else.
    /// </summary>
    /// <remarks>
    /// The roll is scripted per occupant, so Carol is the random pick while Bob remains the character
    /// the trigger fired for. <c>$r</c> names the pick and <c>$R</c> names Bob, which is the source's
    /// own mistake rather than the port's.
    /// </remarks>
    [Fact]
    public void TheRandomLongNameTokenReadsTheFirstCharacter()
    {
        Built built = Build(Actor.Present, new ScriptedSequence(1, 50, 2));

        Assert.Equal("Carol", Text(built, "$r"));
        Assert.Equal("Bob", Text(built, "$R"));
    }

    /// <summary>
    /// An expansion that would overrun the source's line limit stops rather than growing, because the
    /// C writes into a fixed <c>MAX_STRING_LENGTH</c> buffer.
    /// </summary>
    [Fact]
    public void AnOverlongExpansionStopsAtTheLineLimit()
    {
        Built built = Build(Actor.Present, new ScriptedRandom(0));
        Character victim = built.Mobile.Prototype is null ? built.Context.Victim! : built.Context.Victim!;

        victim.ShortDescription = new string('x', MobProgramText.MaxLineLength);

        string format = string.Concat(Enumerable.Repeat("$N", MobProgramText.MaxLineLength));

        using ExpandedLine expanded = MobProgramText.Expand(built.Context, built.World, format);

        Assert.True(expanded.Text.Length <= MobProgramText.MaxLineLength);
    }

    /// <summary>Which of the three contexts a case wants.</summary>
    private enum Actor
    {
        /// <summary>The trigger's characters, both objects, and the prog target are all there.</summary>
        Present,

        /// <summary>Only the mobile is there, which is the fallback row of every token.</summary>
        Absent,
    }

    private static string Expand(string format, Actor actors) => Text(Build(actors, new ScriptedRandom(0)), format);

    private static string Text(Built built, string format)
    {
        using ExpandedLine expanded = MobProgramText.Expand(built.Context, built.World, format);

        return expanded.Text.ToString();
    }

    /// <summary>A world and the invocation the tokens are expanded against.</summary>
    private sealed record Built(MudWorld World, ProgContext Context, Character Mobile);

    /// <summary>
    /// A mobile in a room with the characters, objects, and prog target the tokens read, or with none
    /// of them.
    /// </summary>
    private static Built Build(Actor actors, Random generator)
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Room room = world.GetRoom(3001)!;

        Character mob = CommandFixtures.CreateMobile(world, "guard", "the guard", room);

        mob.Sex = 2;
        mob.ProgTarget = null;

        if (actors == Actor.Absent)
        {
            return new Built(world, new ProgContext { Character = mob, Generator = generator }, mob);
        }

        Character bob = CommandFixtures.CreatePlayer(world, "Bob", room, level: 10);
        Character carol = CommandFixtures.CreatePlayer(world, "Carol", room, level: 10);
        Character dave = CommandFixtures.CreatePlayer(world, "Dave", room, level: 10);

        bob.Sex = 1;
        carol.Sex = 2;
        dave.Sex = 1;

        GameObject sword = Item(world, 3110, "sword", "a sword");
        GameObject shield = Item(world, 3111, "shield", "a shield");

        room.AddObject(sword);
        room.AddObject(shield);

        mob.ProgTarget = dave;

        return new Built(
            world,
            new ProgContext
            {
                Character = mob,
                Victim = bob,
                SecondaryCharacter = carol,
                PrimaryObject = sword,
                SecondaryObject = shield,
                Room = room,
                Generator = generator,
            },
            mob);
    }

    private static GameObject Item(MudWorld world, int vnum, string name, string shortDescription)
    {
        GameObject item = new(new ObjectData
        {
            Vnum = vnum,
            Name = name,
            ShortDescription = shortDescription,
            Description = "",
            WearFlags = WearFlags.Take,
        });

        world.AddGameObject(item);
        return item;
    }
}
