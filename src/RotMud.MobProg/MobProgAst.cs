// Ported from RoT 1.4 (rot14-src/src/mob_prog.c, program_flow and cmd_eval).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

namespace RotMud.MobProg;

/// <summary>
/// The statement tree of one <c>#MOBPROGS</c> record, ready for the interpreter or the transpiler.
/// </summary>
/// <remarks>
/// The source does not build a tree: <c>program_flow</c> walks the program a line at a time and
/// keeps a <c>state[]</c>/<c>cond[]</c> stack to decide what to skip. The port resolves that stack
/// once, at parse time, into nested blocks, because both the interpreter and the transpiler
/// execute structured blocks rather than jumps.
/// </remarks>
public sealed record MobProgProgram
{
    /// <summary>The top-level statements, in source order.</summary>
    public required IReadOnlyList<MobProgStatement> Body { get; init; }
}

/// <summary>One node of a program's tree.</summary>
public abstract record MobProgStatement;

/// <summary>A line the program runs.</summary>
public sealed record MobProgAction : MobProgStatement
{
    /// <summary>
    /// The whole line as written and trimmed, with no expansion applied, so a diagnostic can quote
    /// it back.
    /// </summary>
    public required string Text { get; init; }

    /// <summary>
    /// True when the line carries the <c>mob</c> prefix, which sends it to <c>mob_interpret</c>
    /// instead of the ordinary interpreter. The prefix is still part of <see cref="Text"/>; the
    /// parser records the stripped form once in <see cref="MobText"/> so neither the interpreter
    /// nor the transpiler has to strip it on every invocation.
    /// </summary>
    public bool MobOnly { get; init; }

    /// <summary>
    /// The executable text of a mob-only action, with the <c>mob</c> prefix removed, or null for
    /// an ordinary action. The parser fills it once; a manually built action may leave it null,
    /// in which case the interpreter strips <see cref="Text"/>.
    /// </summary>
    public string? MobText { get; init; }
}

/// <summary>
/// The <c>break</c> line, and its synonym <c>end</c>: leave the program from whatever depth the
/// block stack has reached.
/// </summary>
public sealed record MobProgBreak : MobProgStatement;

/// <summary>
/// An <c>if</c> block. The C evaluates the tests as it walks the lines and keeps one boolean per
/// depth level; the port keeps the tests in source order with the join that reached them, which is
/// the same information and lets the transpiler emit one condition expression.
/// </summary>
public sealed record MobProgConditional : MobProgStatement
{
    /// <summary>
    /// The <c>if</c> test followed by every <c>and</c> and <c>or</c> test, in source order. Never
    /// empty.
    /// </summary>
    public required IReadOnlyList<MobProgTest> Tests { get; init; }

    /// <summary>The statements between the tests and the <c>else</c> or <c>endif</c>.</summary>
    public required IReadOnlyList<MobProgStatement> Then { get; init; }

    /// <summary>The statements after an <c>else</c>, empty when the block has none.</summary>
    public IReadOnlyList<MobProgStatement> Else { get; init; } = [];
}

/// <summary>
/// One test of an <c>if</c> block, which is one row of the source's five <c>cmd_eval</c> shapes.
/// </summary>
public sealed record MobProgTest
{
    /// <summary>The check keyword, the first word after <c>if</c>, <c>and</c>, or <c>or</c>.</summary>
    public required MobProgCheck Check { get; init; }

    /// <summary>How this test joins the one before it.</summary>
    /// <remarks>
    /// <see cref="MobProgJoin.None"/> on the <c>if</c> line. The C folds each continuation into the
    /// level's boolean left to right with no precedence, so <c>a or b and c</c> is
    /// <c>(a or b) and c</c>, and it evaluates every test even once the answer is settled. The
    /// transpiler therefore emits <c>|</c> and <c>&amp;</c> rather than <c>||</c> and
    /// <c>&amp;&amp;</c>.
    /// </remarks>
    public MobProgJoin Join { get; init; }

    /// <summary>
    /// The <c>$</c> code naming who or what the test looks at, or
    /// <see cref="MobProgActor.None"/> for a test that takes no actor.
    /// </summary>
    public MobProgActor Actor { get; init; }

    /// <summary>
    /// The word after the actor, or the only word of a test that takes no actor: the object name or
    /// vnum of <c>carries</c>, the flag word of <c>affected</c>, the item type of <c>has</c>, the
    /// percentage of <c>rand</c>.
    /// </summary>
    public string Operand { get; init; } = "";

    /// <summary>The comparison operator, or <see cref="MobProgComparison.None"/>.</summary>
    public MobProgComparison Comparison { get; init; }

    /// <summary>
    /// The right-hand side of a comparison, or the percentage of <c>rand</c>. Read with the source's
    /// <c>atoi</c>, so a word that is not a number reads as zero.
    /// </summary>
    /// <remarks>
    /// <c>rand</c> is true when this value is <em>less than</em> the roll, so <c>if rand 30</c> fires
    /// about seventy times in a hundred. The source's own table comment says the opposite; the code
    /// is what the port follows.
    /// </remarks>
    public int Value { get; init; }
}

/// <summary>How a test joins the condition built so far.</summary>
public enum MobProgJoin : byte
{
    /// <summary>The <c>if</c> line itself, which starts the condition.</summary>
    None = 0,

    /// <summary>An <c>and</c> line, folded in with the accumulated answer.</summary>
    And = 1,

    /// <summary>An <c>or</c> line, folded in with the accumulated answer.</summary>
    Or = 2,
}

/// <summary>The <c>$</c> code a test or an action reads, which is the <c>expand_arg</c> code set.</summary>
public enum MobProgActor : byte
{
    /// <summary>The test takes no actor.</summary>
    None = 0,

    /// <summary><c>$i</c>: the mobile running the program.</summary>
    Mob = 1,

    /// <summary><c>$n</c>: the character the trigger carried, which is <c>ProgContext.Victim</c>.</summary>
    Actor = 2,

    /// <summary><c>$t</c>: the trigger's second argument when it is a character.</summary>
    Victim = 3,

    /// <summary><c>$r</c>: a random player character in the room.</summary>
    Random = 4,

    /// <summary><c>$o</c>: the trigger's first argument when it is an object.</summary>
    Object = 5,

    /// <summary><c>$p</c>: the trigger's second argument when it is an object.</summary>
    OtherObject = 6,

    /// <summary><c>$q</c>: the mobile's remembered program target.</summary>
    Target = 7,
}

/// <summary>The comparison operators of the source's <c>fn_evals</c> table, in its order.</summary>
public enum MobProgComparison : byte
{
    /// <summary>The test takes no comparison.</summary>
    None = 0,

    /// <summary><c>==</c></summary>
    Equal = 1,

    /// <summary><c>&gt;=</c></summary>
    AtLeast = 2,

    /// <summary><c>&lt;=</c></summary>
    AtMost = 3,

    /// <summary><c>&gt;</c></summary>
    Greater = 4,

    /// <summary><c>&lt;</c></summary>
    Less = 5,

    /// <summary><c>!=</c></summary>
    NotEqual = 6,
}

/// <summary>The check keywords of the source's <c>fn_keyword</c> table, in its order.</summary>
public enum MobProgCheck : byte
{
    /// <summary><c>rand</c></summary>
    Rand = 0,

    /// <summary><c>mobhere</c></summary>
    MobHere = 1,

    /// <summary><c>objhere</c></summary>
    ObjHere = 2,

    /// <summary><c>mobexists</c></summary>
    MobExists = 3,

    /// <summary><c>objexists</c></summary>
    ObjExists = 4,

    /// <summary><c>people</c></summary>
    People = 5,

    /// <summary><c>players</c></summary>
    Players = 6,

    /// <summary><c>mobs</c></summary>
    Mobs = 7,

    /// <summary><c>clones</c></summary>
    Clones = 8,

    /// <summary><c>order</c></summary>
    Order = 9,

    /// <summary><c>hour</c></summary>
    Hour = 10,

    /// <summary><c>ispc</c></summary>
    IsPc = 11,

    /// <summary><c>isnpc</c></summary>
    IsNpc = 12,

    /// <summary><c>isgood</c></summary>
    IsGood = 13,

    /// <summary><c>isevil</c></summary>
    IsEvil = 14,

    /// <summary><c>isneutral</c></summary>
    IsNeutral = 15,

    /// <summary><c>isimmort</c></summary>
    IsImmortal = 16,

    /// <summary><c>ischarm</c></summary>
    IsCharm = 17,

    /// <summary><c>isfollow</c></summary>
    IsFollow = 18,

    /// <summary><c>isactive</c></summary>
    IsActive = 19,

    /// <summary><c>isdelay</c></summary>
    IsDelay = 20,

    /// <summary><c>isvisible</c></summary>
    IsVisible = 21,

    /// <summary><c>hastarget</c></summary>
    HasTarget = 22,

    /// <summary><c>istarget</c></summary>
    IsTarget = 23,

    /// <summary><c>exists</c>, which the source never implements.</summary>
    Exists = 24,

    /// <summary><c>affected</c></summary>
    Affected = 25,

    /// <summary><c>act</c></summary>
    Act = 26,

    /// <summary><c>off</c></summary>
    Off = 27,

    /// <summary><c>imm</c></summary>
    Imm = 28,

    /// <summary><c>carries</c></summary>
    Carries = 29,

    /// <summary><c>wears</c></summary>
    Wears = 30,

    /// <summary><c>has</c></summary>
    Has = 31,

    /// <summary><c>uses</c></summary>
    Uses = 32,

    /// <summary><c>name</c></summary>
    Name = 33,

    /// <summary><c>pos</c></summary>
    Position = 34,

    /// <summary><c>clan</c></summary>
    Clan = 35,

    /// <summary><c>race</c></summary>
    Race = 36,

    /// <summary><c>class</c>, which the source never implements.</summary>
    Class = 37,

    /// <summary><c>objtype</c></summary>
    ObjType = 38,

    /// <summary><c>vnum</c></summary>
    Vnum = 39,

    /// <summary><c>hpcnt</c></summary>
    HpPercent = 40,

    /// <summary><c>room</c></summary>
    Room = 41,

    /// <summary><c>sex</c></summary>
    Sex = 42,

    /// <summary><c>level</c></summary>
    Level = 43,

    /// <summary><c>align</c></summary>
    Alignment = 44,

    /// <summary><c>money</c></summary>
    Money = 45,

    /// <summary><c>objval0</c></summary>
    ObjValue0 = 46,

    /// <summary><c>objval1</c></summary>
    ObjValue1 = 47,

    /// <summary><c>objval2</c></summary>
    ObjValue2 = 48,

    /// <summary><c>objval3</c></summary>
    ObjValue3 = 49,

    /// <summary><c>objval4</c></summary>
    ObjValue4 = 50,

    /// <summary><c>grpsize</c></summary>
    GroupSize = 51,
}

/// <summary>The shape of a check, which is the <c>cmd_eval</c> case it falls into.</summary>
public enum MobProgCheckShape : byte
{
    /// <summary>Keyword and value: <c>rand 30</c>, <c>mobhere fido</c>.</summary>
    Value = 0,

    /// <summary>Keyword, comparison and value: <c>people &gt; 4</c>.</summary>
    Comparison = 1,

    /// <summary>Keyword and actor: <c>ispc $n</c>.</summary>
    Actor = 2,

    /// <summary>Keyword, actor and value: <c>carries $n sword</c>.</summary>
    ActorValue = 3,

    /// <summary>Keyword, actor, comparison and value: <c>level $n &lt; 10</c>.</summary>
    ActorComparison = 4,

    /// <summary>
    /// A keyword the source's table lists but <c>cmd_eval</c> never handles, so it always tests
    /// false and logs a syntax error on every evaluation.
    /// </summary>
    Unimplemented = 5,
}

/// <summary>The <c>fn_keyword</c> table and the shapes its rows take.</summary>
public static class MobProgChecks
{
    private static readonly string[] Names =
    [
        "rand", "mobhere", "objhere", "mobexists", "objexists",
        "people", "players", "mobs", "clones", "order", "hour",
        "ispc", "isnpc", "isgood", "isevil", "isneutral", "isimmort", "ischarm", "isfollow",
        "isactive", "isdelay", "isvisible", "hastarget", "istarget", "exists",
        "affected", "act", "off", "imm", "carries", "wears", "has", "uses", "name", "pos",
        "clan", "race", "class", "objtype",
        "vnum", "hpcnt", "room", "sex", "level", "align", "money",
        "objval0", "objval1", "objval2", "objval3", "objval4",
        "grpsize",
    ];

    /// <summary>How many checks the source's table carries.</summary>
    public static int Count => Names.Length;

    /// <summary>The table name of a check, for a diagnostic or a rebuilt program.</summary>
    public static string NameOf(MobProgCheck check) => Names[(int)check];

    /// <summary>
    /// Looks a check up the way <c>keyword_lookup</c> does: the whole word, case insensitive, with no
    /// prefix matching.
    /// </summary>
    public static bool TryMatch(ReadOnlySpan<char> word, out MobProgCheck check)
    {
        for (int i = 0; i < Names.Length; i++)
        {
            if (word.Equals(Names[i], StringComparison.OrdinalIgnoreCase))
            {
                check = (MobProgCheck)i;
                return true;
            }
        }

        check = MobProgCheck.Rand;
        return false;
    }

    /// <summary>Which of the five argument shapes a check takes.</summary>
    public static MobProgCheckShape ShapeOf(MobProgCheck check) => check switch
    {
        MobProgCheck.Rand
            or MobProgCheck.MobHere
            or MobProgCheck.ObjHere
            or MobProgCheck.MobExists
            or MobProgCheck.ObjExists => MobProgCheckShape.Value,

        MobProgCheck.People
            or MobProgCheck.Players
            or MobProgCheck.Mobs
            or MobProgCheck.Clones
            or MobProgCheck.Order
            or MobProgCheck.Hour => MobProgCheckShape.Comparison,

        MobProgCheck.IsPc
            or MobProgCheck.IsNpc
            or MobProgCheck.IsGood
            or MobProgCheck.IsEvil
            or MobProgCheck.IsNeutral
            or MobProgCheck.IsImmortal
            or MobProgCheck.IsCharm
            or MobProgCheck.IsFollow
            or MobProgCheck.IsActive
            or MobProgCheck.IsDelay
            or MobProgCheck.IsVisible
            or MobProgCheck.HasTarget
            or MobProgCheck.IsTarget => MobProgCheckShape.Actor,

        MobProgCheck.Affected
            or MobProgCheck.Act
            or MobProgCheck.Off
            or MobProgCheck.Imm
            or MobProgCheck.Carries
            or MobProgCheck.Wears
            or MobProgCheck.Has
            or MobProgCheck.Uses
            or MobProgCheck.Name
            or MobProgCheck.Position
            or MobProgCheck.Clan
            or MobProgCheck.Race
            or MobProgCheck.ObjType => MobProgCheckShape.ActorValue,

        MobProgCheck.Vnum
            or MobProgCheck.HpPercent
            or MobProgCheck.Room
            or MobProgCheck.Sex
            or MobProgCheck.Level
            or MobProgCheck.Alignment
            or MobProgCheck.Money
            or MobProgCheck.ObjValue0
            or MobProgCheck.ObjValue1
            or MobProgCheck.ObjValue2
            or MobProgCheck.ObjValue3
            or MobProgCheck.ObjValue4
            or MobProgCheck.GroupSize => MobProgCheckShape.ActorComparison,

        _ => MobProgCheckShape.Unimplemented,
    };
}

/// <summary>The <c>fn_evals</c> table, which is the comparison operator set.</summary>
public static class MobProgComparisons
{
    private static readonly (string Text, MobProgComparison Value)[] Table =
    [
        ("==", MobProgComparison.Equal),
        (">=", MobProgComparison.AtLeast),
        ("<=", MobProgComparison.AtMost),
        (">", MobProgComparison.Greater),
        ("<", MobProgComparison.Less),
        ("!=", MobProgComparison.NotEqual),
    ];

    /// <summary>Looks an operator up the way <c>keyword_lookup</c> does.</summary>
    public static bool TryMatch(ReadOnlySpan<char> word, out MobProgComparison comparison)
    {
        foreach ((string text, MobProgComparison value) in Table)
        {
            if (word.Equals(text, StringComparison.OrdinalIgnoreCase))
            {
                comparison = value;
                return true;
            }
        }

        comparison = MobProgComparison.None;
        return false;
    }

    /// <summary>The operator as written, for a diagnostic or a rebuilt program.</summary>
    public static string TextOf(MobProgComparison comparison)
    {
        foreach ((string text, MobProgComparison value) in Table)
        {
            if (value == comparison)
            {
                return text;
            }
        }

        return "";
    }
}

/// <summary>The <c>$</c> codes an if-check may name, which is the lowercase half of <c>expand_arg</c>'s set.</summary>
public static class MobProgActors
{
    /// <summary>Reads a <c>$</c> code, refusing anything <c>cmd_eval</c> would refuse.</summary>
    public static bool TryMatch(ReadOnlySpan<char> code, out MobProgActor actor)
    {
        if (code.Length == 2 && code[0] == '$')
        {
            switch (code[1])
            {
                case 'i': actor = MobProgActor.Mob; return true;
                case 'n': actor = MobProgActor.Actor; return true;
                case 't': actor = MobProgActor.Victim; return true;
                case 'r': actor = MobProgActor.Random; return true;
                case 'o': actor = MobProgActor.Object; return true;
                case 'p': actor = MobProgActor.OtherObject; return true;
                case 'q': actor = MobProgActor.Target; return true;
                default: break;
            }
        }

        actor = MobProgActor.None;
        return false;
    }
}
