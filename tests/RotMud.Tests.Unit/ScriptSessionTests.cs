using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Server.Configuration;
using RotMud.Server.Scripting;

namespace RotMud.Tests.Unit;

/// <summary>
/// Behavioral tests for the scripting session: expressions, state, control flow, the domain
/// registry, and the session commands.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class ScriptSessionTests
{
    [Fact]
    public void AnExpressionReturnsItsValue()
    {
        ScriptSession host = Build();

        ScriptResult result = host.Submit("1 + 1");

        Assert.True(result.Success);
        Assert.Empty(result.Diagnostics);
        Assert.Equal("2", result.Value);
    }

    [Fact]
    public void PrecedenceMatchesCSharp()
    {
        ScriptSession host = Build();

        Assert.Equal("14", host.Submit("2 + 3 * 4").Value);
        Assert.Equal("20", host.Submit("(2 + 3) * 4").Value);
        Assert.Equal("true", host.Submit("1 < 2 && 3 > 2").Value);
    }

    [Fact]
    public void AStringIsQuoted()
    {
        ScriptSession host = Build();

        Assert.Equal("\"hello\"", host.Submit("\"hello\"").Value);
    }

    [Fact]
    public void StatePersistsAcrossSubmissions()
    {
        ScriptSession host = Build();

        Assert.True(host.Submit("var x = 41;").Success);
        Assert.Equal("42", host.Submit("x + 1").Value);
    }

    [Fact]
    public void ResetForgetsTheSessionState()
    {
        ScriptSession host = Build();

        host.Submit("var x = 41;");
        Assert.True(host.Submit(":reset").Success);
        ScriptResult result = host.Submit("x + 1");

        Assert.False(result.Success);
        Assert.Contains(result.Diagnostics, static line => line.Contains("Unknown name 'x'", StringComparison.Ordinal));
    }

    [Fact]
    public void AParseErrorLeavesThePreviousStateAlone()
    {
        ScriptSession host = Build();

        host.Submit("var x = 7;");
        ScriptResult refused = host.Submit("x +");
        ScriptResult result = host.Submit("x");

        Assert.False(refused.Success);
        Assert.True(result.Success);
        Assert.Equal("7", result.Value);
    }

    [Fact]
    public void IfElseRunsOneBranch()
    {
        ScriptSession host = Build();

        host.Submit("int x = 1;");
        host.Submit("if (x == 1) { x = 2; } else { x = 3; }");

        Assert.Equal("2", host.Submit("x").Value);
    }

    [Fact]
    public void ForeachWalksACollection()
    {
        ScriptSession host = Build();

        host.Submit("int total = 0;");
        Assert.True(host.Submit("foreach (var room in World.Rooms) { total = total + 1; }").Success);

        Assert.Equal("1", host.Submit("total").Value);
    }

    [Fact]
    public void ANewListHoldsValues()
    {
        ScriptSession host = Build();

        Assert.True(host.Submit("var items = new List<Character>();").Success);
        Assert.True(host.Submit("items.Add(Self!);").Success);

        Assert.Equal("1", host.Submit("items.Count").Value);
    }

    [Fact]
    public void AnObjectInitializerSetsAProperty()
    {
        ScriptSession host = Build();

        Assert.Equal("5", host.Submit("var probe = new Character(1, \"probe\") { Level = 5 };\nprobe.Level").Value);
    }

    [Fact]
    public void EnumFlagsRoundTrip()
    {
        ScriptSession host = Build();

        host.Submit("Self!.AffectedBy |= AffectedBy.Hide;");

        Assert.Equal("true", host.Submit("Self!.AffectedBy.HasFlag(AffectedBy.Hide)").Value);
        Assert.Equal("true", host.Submit("(Self!.AffectedBy & AffectedBy.Sneak) == AffectedBy.None").Value);
    }

    [Fact]
    public void AVitalsWriteReachesTheLiveCharacter()
    {
        (MudWorld world, Character self) = BuildWorld();
        ScriptSession host = new(world, self);

        Assert.True(host.Submit("Self!.Vitals.Hit = 37;").Success);

        Assert.Equal(37, self.Vitals.Hit);
        Assert.Equal("37", host.Submit("Self!.Vitals.Hit").Value);
    }

    [Fact]
    public void AnnounceJoinsTheOutputWithoutASink()
    {
        ScriptSession host = Build();

        ScriptResult result = host.Submit("Announce(\"the world is on fire\");");

        Assert.Contains("the world is on fire", result.Output);
    }

    [Fact]
    public void AnIncompleteLineIsReported()
    {
        ScriptSession host = Build();

        Assert.True(host.Submit("if (true) {").Incomplete);
    }

    [Fact]
    public void TheSessionCommandsAnswer()
    {
        ScriptSession host = Build();

        Assert.Contains(host.Submit(":help").Output, static line => line.Contains(":reset", StringComparison.Ordinal));
        Assert.Contains(host.Submit(":globals").Output, static line => line.Contains("World", StringComparison.Ordinal));
        Assert.True(host.Submit(":quit").Exits);
    }

    [Fact]
    public void EveryAllowedTypeIsRegistered()
    {
        string root = ContentPaths.LocateRepositoryRoot(AppContext.BaseDirectory);
        string path = Path.Combine(root, "src", "RotMud.Server", "Scripting", "MemberRegistry.Types.txt");

        foreach (string raw in File.ReadLines(path))
        {
            string name = raw.Trim();

            if (name.Length == 0 || name.StartsWith('#'))
            {
                continue;
            }

            string shortName = name[(name.LastIndexOf('.') + 1)..];
            Assert.True(
                MemberRegistry.Default.TryResolveType(shortName, out _),
                $"{name} was not registered as {shortName}.");
        }
    }

    [Theory]
    [InlineData("if (true) {", false)]
    [InlineData("if (true) {}", true)]
    [InlineData("f([1, 2]", false)]
    [InlineData("f([1, 2])", true)]
    [InlineData("}", true)]
    [InlineData("/* {", false)]
    [InlineData("/* { */ 1", true)]
    [InlineData("// {\n1", true)]
    [InlineData("\"{\"", true)]
    [InlineData("\"unterminated", true)]
    [InlineData("@\"unterminated", false)]
    [InlineData("@\"a \"\"{ \"\" b\"", true)]
    [InlineData("\"\"\"unterminated", false)]
    [InlineData("\"\"\" { \"\"\"", true)]
    [InlineData("'{'", true)]
    [InlineData("'\\''", true)]
    public void CompletionIgnoresDelimitersInsideLiteralsAndComments(string input, bool expected) => Assert.Equal(expected, ScriptSession.IsComplete(input));

    [Theory]
    [InlineData("0x10 + 2", "18")]
    [InlineData("7L + 2", "9")]
    [InlineData("1.25e2", "125")]
    [InlineData("10 - 3 - 2", "5")]
    [InlineData("10 / 2 + 3 % 2", "6")]
    [InlineData("1 + 2 << 2", "12")]
    [InlineData("8 >> 2", "2")]
    [InlineData("5 & 3 | 8", "9")]
    [InlineData("5 ^ 3", "6")]
    [InlineData("~0", "-1")]
    [InlineData("!false", "true")]
    [InlineData("1 != 2 && 2 <= 2 && 3 >= 2", "true")]
    [InlineData("null ?? 3", "3")]
    [InlineData("false ? 1 : 2", "2")]
    [InlineData("null is null", "true")]
    [InlineData("1 is not null", "true")]
    [InlineData("'\\n'", "'\n'")]
    [InlineData("'\\''", "'''")]
    [InlineData("'\\\\'", "'\\'")]
    [InlineData("@\"a \"\"quote\"\"\"", "\"a \"quote\"\"")]
    public void ExpressionsRespectLiteralAndOperatorSemantics(string code, string expected)
    {
        ScriptResult result = Build().Submit(code);

        Assert.True(result.Success, string.Join("; ", result.Diagnostics));
        Assert.Equal(expected, result.Value);
    }

    [Fact]
    public void ShortCircuitAndConditionalExpressionsDoNotEvaluateUnusedBranches()
    {
        ScriptSession host = Build();

        Assert.Equal("false", host.Submit("false && missing").Value);
        Assert.Equal("true", host.Submit("true || missing").Value);
        Assert.Equal("4", host.Submit("true ? 4 : missing").Value);
        Assert.Equal("4", host.Submit("4 ?? missing").Value);
    }

    [Fact]
    public void RuntimeFailureKeepsAssignmentsAlreadyExecuted()
    {
        ScriptSession host = Build();
        Assert.True(host.Submit("int x = 1;").Success);

        ScriptResult result = host.Submit("x = 2; 1 / 0;");

        Assert.False(result.Success);
        Assert.Contains(result.Diagnostics, static line => line.Contains("Division by zero", StringComparison.Ordinal));
        Assert.Equal("2", host.Submit("x").Value);
    }

    [Theory]
    [InlineData("'")]
    [InlineData("'ab'")]
    [InlineData("\"unterminated")]
    [InlineData("#")]
    public void InvalidLiteralsAndCharactersProduceParseErrors(string input) => Assert.Throws<ScriptParseException>(() => ScriptLexer.Tokenize(input));

    [Fact]
    public void DictionaryPreservesNullKeysAndRendersTheirValues()
    {
        ScriptDictionary values = new();
        ScriptValue name = ScriptValue.FromObject("name");
        values.Add(ScriptValue.Null, ScriptValue.FromObject("unknown"));
        values.Add(name, ScriptValue.FromObject(42));

        Assert.True(values.ContainsKey(ScriptValue.Null));
        Assert.True(values.Keys[0].IsNull);
        Assert.Equal("{null = unknown, name = 42}", ScriptRenderer.RenderValue(ScriptValue.FromDictionary(values)));
        Assert.Equal("unknown", values[ScriptValue.Null].AsString());
        Assert.True(values.Remove(ScriptValue.Null));
        Assert.Throws<ScriptRuntimeException>(() => values[ScriptValue.Null]);
    }

    [Fact]
    public void CollectionsRenderBoundedResultsAndPreserveNullSetValues()
    {
        ScriptList list = new();
        ScriptSet set = new();
        ScriptDictionary dictionary = new();
        set.Add(ScriptValue.Null);

        for (int index = 0; index < 25; index++)
        {
            ScriptValue value = ScriptValue.FromObject(index);
            list.Add(value);
            set.Add(value);
            dictionary.Add(value, value);
        }

        Assert.StartsWith("[0, 1, ", ScriptRenderer.RenderValue(ScriptValue.FromList(list)), StringComparison.Ordinal);
        Assert.EndsWith(", ...]", ScriptRenderer.RenderValue(ScriptValue.FromList(list)), StringComparison.Ordinal);
        Assert.StartsWith("{null, 0, ", ScriptRenderer.RenderValue(ScriptValue.FromSet(set)), StringComparison.Ordinal);
        Assert.EndsWith(", ...}", ScriptRenderer.RenderValue(ScriptValue.FromSet(set)), StringComparison.Ordinal);
        Assert.StartsWith("{0 = 0, 1 = 1, ", ScriptRenderer.RenderValue(ScriptValue.FromDictionary(dictionary)), StringComparison.Ordinal);
        Assert.EndsWith(", ...}", ScriptRenderer.RenderValue(ScriptValue.FromDictionary(dictionary)), StringComparison.Ordinal);
        Assert.True(set.Remove(ScriptValue.Null));
        Assert.False(set.Contains(ScriptValue.Null));
    }

    [Fact]
    public void ScriptCollectionsSupportUpdatesMembershipAndIteration()
    {
        ScriptSession host = Build();

        ScriptResult created = host.Submit("var counts = new Dictionary<string, int>(); counts.Add(\"one\", 2);");
        Assert.True(created.Success, string.Join("; ", created.Diagnostics));
        Assert.Equal("2", host.Submit("counts[\"one\"]").Value);
        Assert.Equal("true", host.Submit("counts.ContainsKey(\"one\")").Value);
        Assert.True(host.Submit("int total = 0; foreach (var key in counts) { total = total + counts[key]; }").Success);
        Assert.Equal("2", host.Submit("total").Value);
        Assert.True(host.Submit("counts.Remove(\"one\");").Success);
        Assert.Equal("false", host.Submit("counts.ContainsKey(\"one\")").Value);
        Assert.False(host.Submit("counts[\"one\"]").Success);

        Assert.True(host.Submit("var ids = new HashSet<int>(); ids.Add(4); ids.Add(4);").Success);
        Assert.Equal("1", host.Submit("ids.Count").Value);
        Assert.Equal("true", host.Submit("ids.Contains(4)").Value);
        Assert.True(host.Submit("ids.Clear();").Success);
        Assert.Equal("0", host.Submit("ids.Count").Value);
    }

    [Fact]
    public void StringOperationsAreAvailableToScripts()
    {
        ScriptSession host = Build();

        Assert.Equal("\"cde\"", host.Submit("\"abcdef\".Substring(2, 3)").Value);
        Assert.Equal("\"AB\"", host.Submit("\" ab \".Trim().ToUpperInvariant()").Value);
        Assert.Equal("true", host.Submit("\"abcdef\".StartsWith(\"abc\")").Value);
        Assert.Equal("'c'", host.Submit("\"abcdef\"[2]").Value);
        Assert.False(host.Submit("\"abcdef\"[9]").Success);
    }

    [Theory]
    [InlineData("\"abc\".Contains(\"b\")", "true")]
    [InlineData("\"abc\".EndsWith(\"bc\")", "true")]
    [InlineData("\"AbC\".ToLowerInvariant()", "\"abc\"")]
    [InlineData("\"a-b-a\".Replace(\"a\", \"x\")", "\"x-b-x\"")]
    [InlineData("\"abc\".Substring(1)", "\"bc\"")]
    [InlineData("\"abc\".ToString()", "\"abc\"")]
    [InlineData("\"abc\".Length", "3")]
    [InlineData("\"abc\" < \"abd\"", "true")]
    [InlineData("\"value \" + 5", "\"value 5\"")]
    [InlineData("2.5 * 4", "10")]
    [InlineData("7.5 % 2", "1.5")]
    [InlineData("-(1.5)", "-1.5")]
    [InlineData("(double)3", "3")]
    [InlineData("(char)\"A\"", "'A'")]
    [InlineData("(long)5", "5")]
    [InlineData("(AffectedBy.Hide | AffectedBy.Sneak).HasFlag(AffectedBy.Hide)", "true")]
    [InlineData("AffectedBy.Hide.ToString()", "\"Hide\"")]
    [InlineData("0x10L", "16")]
    [InlineData("1.5e+2", "150")]
    [InlineData("1.5e-2", "0.015")]
    [InlineData("2.5F", "2.5")]
    [InlineData("\"a\\tb\"", "\"a\tb\"")]
    [InlineData("1 /* comment */ + 2 // comment\n", "3")]
    [InlineData("Levels.Hero", "101")]
    [InlineData("Positions.Standing", "8")]
    public void DocumentedOperatorsAndMethodsProduceTheirValues(string code, string expected)
    {
        ScriptResult result = Build().Submit(code);

        Assert.True(result.Success, string.Join("; ", result.Diagnostics));
        Assert.Equal(expected, result.Value);
    }

    [Theory]
    [InlineData("missing = 1;", "Unknown variable")]
    [InlineData("Self!.Id = 1;", "read-only")]
    [InlineData("Self!.NoSuchMember", "no member")]
    [InlineData("Self!.NoSuchMethod()", "no method")]
    [InlineData("World.EnqueueAction(null)", "no method")]
    [InlineData("System.IO.File", "Unknown name")]
    [InlineData("new MissingType()", "Unknown type")]
    [InlineData("new Character(\"bad\", \"name\")", "Expected an integer")]
    [InlineData("1 / 0", "Division by zero")]
    [InlineData("1.0 / 0", "Division by zero")]
    [InlineData("1.0 % 0", "Division by zero")]
    [InlineData("\"abc\".Substring(10)", "ArgumentOutOfRangeException")]
    [InlineData("(int)65.0", "Expected an integer")]
    [InlineData("(char)65", "Expected a character")]
    [InlineData("foreach (var value in 1) { }", "Cannot iterate")]
    [InlineData("int x = 1; x.NoSuchMember", "no member")]
    [InlineData("var values = new List<int>(); values.NoSuchMember", "no member")]
    [InlineData("var values = new Dictionary<string, int>(); values.NoSuchMember", "no member")]
    [InlineData("var values = new HashSet<int>(); values.NoSuchMember", "no member")]
    [InlineData("\"abc\".NoSuchMember", "no member")]
    [InlineData("var values = new List<int>(); values.Add()", "no method")]
    [InlineData("var values = new Dictionary<string, int>(); values.Clear(1)", "no method")]
    [InlineData("var values = new HashSet<int>(); values.Add()", "no method")]
    [InlineData("AffectedBy.Hide.NoSuchMethod()", "no method")]
    [InlineData("UnknownMethod()", "Unknown function")]
    [InlineData("\"abc\".Contains()", "no method")]
    [InlineData("1[0]", "Cannot index")]
    [InlineData("Announce()", "expects one string")]
    public void InvalidScriptsReportErrorsWithoutEscapingTheSession(string code, string expected)
    {
        ScriptResult result = Build().Submit(code);

        Assert.False(result.Success);
        Assert.NotEmpty(result.Diagnostics);
        Assert.Contains(result.Diagnostics, line => line.Contains(expected, StringComparison.Ordinal));
    }

    [Fact]
    public void ScriptListMutationsAndStringIterationAreObservable()
    {
        ScriptSession host = Build();

        Assert.True(host.Submit("var values = new List<int>(); values.Add(1); values.Add(2); values[0] += 3;").Success);
        Assert.Equal("4", host.Submit("values[0]").Value);
        Assert.Equal("true", host.Submit("values.Contains(2)").Value);
        Assert.Equal("true", host.Submit("values.Remove(2)").Value);
        Assert.True(host.Submit("string text = \"\"; foreach (char c in \"ab\") { text += c; }").Success);
        Assert.Equal("\"ab\"", host.Submit("text").Value);
        Assert.True(host.Submit("values.Clear();").Success);
        Assert.Equal("0", host.Submit("values.Count").Value);
    }

    [Theory]
    [InlineData("int x = 20; x -= 3; x", "17")]
    [InlineData("int x = 20; x *= 3; x", "60")]
    [InlineData("int x = 20; x /= 4; x", "5")]
    [InlineData("int x = 20; x %= 6; x", "2")]
    [InlineData("int x = 20; x &= 7; x", "4")]
    [InlineData("int x = 20; x |= 3; x", "23")]
    [InlineData("int x = 20; x ^= 3; x", "23")]
    [InlineData("int x = 20; x <<= 2; x", "80")]
    [InlineData("int x = 20; x >>= 2; x", "5")]
    public void CompoundAssignmentsUpdateTheVariable(string code, string expected)
    {
        ScriptResult result = Build().Submit(code);

        Assert.True(result.Success, string.Join("; ", result.Diagnostics));
        Assert.Equal(expected, result.Value);
    }

    [Fact]
    public void ScriptCanMoveAndUpdateALiveCharacter()
    {
        MudWorld world = CommandFixtures.CreateWorld(
            CommandFixtures.CreateRoomData(3001),
            CommandFixtures.CreateRoomData(3002));
        Character self = CommandFixtures.CreatePlayer(world, "tester", world.GetRoom(3001)!);
        ScriptSession host = new(world, self);
        ScriptResult result = host.Submit(
            "var visitor = new Character(200, \"visitor\") { Level = 12 }; " +
            "World.AddCharacter(visitor); visitor.MoveToRoom(World.GetRoom(3002)); " +
            "visitor.Vitals.Hit = 43; visitor.Vitals.Mana = 25; visitor.Vitals.Move = 50; " +
            "visitor.ShieldedBy = ShieldFlags.Sanctuary;");

        Assert.True(result.Success, string.Join("; ", result.Diagnostics));
        Character visitor = Assert.Single(world.Characters, static character => character.Name == "visitor");
        Assert.Same(world.GetRoom(3002), visitor.InRoom);
        Assert.Equal(12, visitor.Level);
        Assert.Equal(43, visitor.Vitals.Hit);
        Assert.Equal(25, visitor.Vitals.Mana);
        Assert.Equal(50, visitor.Vitals.Move);
        Assert.Equal(ShieldFlags.Sanctuary, visitor.ShieldedBy);

        result = host.Submit("visitor.LeaveRoom(); World.RemoveCharacter(visitor);");
        Assert.True(result.Success, string.Join("; ", result.Diagnostics));
        Assert.Null(visitor.InRoom);
        Assert.DoesNotContain(visitor, world.Characters);
    }

    [Fact]
    public void RegistryFormatsKnownAndUnknownFlagBits()
    {
        long hide = (long)AffectedBy.Hide;
        long sneak = (long)AffectedBy.Sneak;
        const long unknown = 1L << 60;

        Assert.Equal("Hide", MemberRegistry.Default.FormatEnum(typeof(AffectedBy), hide));
        string combination = MemberRegistry.Default.FormatEnum(typeof(AffectedBy), hide | sneak | unknown);
        Assert.Contains("Hide", combination, StringComparison.Ordinal);
        Assert.Contains("Sneak", combination, StringComparison.Ordinal);
        Assert.Contains(unknown.ToString(System.Globalization.CultureInfo.InvariantCulture), combination, StringComparison.Ordinal);
        Assert.Equal("7", MemberRegistry.Default.FormatEnum(typeof(DateTime), 7));
    }

    [Theory]
    [InlineData(typeof(int), 42)]
    [InlineData(typeof(long), 42L)]
    [InlineData(typeof(short), (short)42)]
    [InlineData(typeof(byte), (byte)42)]
    [InlineData(typeof(sbyte), (sbyte)42)]
    [InlineData(typeof(ushort), (ushort)42)]
    [InlineData(typeof(uint), 42U)]
    [InlineData(typeof(ulong), 42UL)]
    [InlineData(typeof(double), 42D)]
    [InlineData(typeof(float), 42F)]
    public void ScriptNumericArgumentsConvertToRegisteredMemberTypes(Type target, object expected) => Assert.Equal(expected, ScriptValue.FromObject(42).ToObject(target));

    [Fact]
    public void ScriptConversionsRejectInvalidOrOverflowingArguments()
    {
        Assert.Null(ScriptValue.Null.ToObject(typeof(string)));
        Assert.Throws<ScriptRuntimeException>(() => ScriptValue.Null.ToObject(typeof(int)));
        Assert.Throws<ScriptRuntimeException>(() => ScriptValue.FromObject("text").AsBool());
        Assert.Throws<ScriptRuntimeException>(() => ScriptValue.FromObject("text").AsInt64());
        Assert.Throws<ScriptRuntimeException>(() => ScriptValue.FromObject(true).AsDouble());
        Assert.Throws<ScriptRuntimeException>(() => ScriptValue.FromObject("many").AsChar());
        Assert.Throws<OverflowException>(() => ScriptValue.FromObject(256).ToObject(typeof(byte)));
        Assert.Throws<OverflowException>(() => ScriptValue.FromObject(-1).ToObject(typeof(uint)));
        Assert.Equal(42M, ScriptValue.FromObject(42).ToObject(typeof(decimal)));
        Assert.Equal(AffectedBy.Hide, ScriptValue.FromEnum(typeof(AffectedBy), (long)AffectedBy.Hide).ToObject(typeof(AffectedBy)));
    }

    [Fact]
    public void ScriptWrapsHostCollectionsAsIndependentValues()
    {
        Dictionary<string, int> original = new() { ["first"] = 1, ["second"] = 2 };
        ScriptValue wrapped = ScriptValue.FromObject(original);
        ScriptDictionary dictionary = Assert.IsType<ScriptDictionary>(wrapped.Box);

        Assert.Equal("{first = 1, second = 2}", ScriptRenderer.RenderValue(wrapped));
        Assert.True(dictionary.Remove(ScriptValue.FromObject("first")));
        Assert.True(original.ContainsKey("first"));
        List<string> words = ["a", "b"];
        Assert.Equal("[a, b]", ScriptRenderer.RenderValue(ScriptValue.FromObject(words)));
    }

    [Fact]
    public void NullConditionalAccessAvoidsDereferencingMissingCharacters()
    {
        ScriptSession host = new(CommandFixtures.CreateWorld());

        Assert.Equal("null", host.Submit("Self?.Name").Value);
        Assert.Equal("null", host.Submit("Self?.StopFighting()").Value);
        Assert.Equal("\"absent\"", host.Submit("Self?.Name ?? \"absent\"").Value);
        ScriptResult invalid = host.Submit("Self.Name");
        Assert.False(invalid.Success);
        Assert.Contains(invalid.Diagnostics, static message => message.Contains("from null", StringComparison.Ordinal));
    }

    [Fact]
    public void DictionaryKeysAndValuesCanBeUsedByScripts()
    {
        ScriptSession host = Build();
        ScriptResult setup = host.Submit(
            "var values = new Dictionary<string, int>(); values.Add(\"a\", 4); values.Add(\"b\", 5);");
        Assert.True(setup.Success, string.Join("; ", setup.Diagnostics));
        Assert.Equal("[a, b]", host.Submit("values.Keys").Value);
        Assert.Equal("[4, 5]", host.Submit("values.Values").Value);
        Assert.True(host.Submit("values.Clear();").Success);
        Assert.Equal("0", host.Submit("values.Count").Value);
    }

    private static ScriptSession Build()
    {
        (MudWorld world, Character self) = BuildWorld();
        return new ScriptSession(world, self);
    }

    private static (MudWorld World, Character Self) BuildWorld()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Character self = CommandFixtures.CreatePlayer(
            world,
            "tester",
            world.GetRoom(3001)!,
            level: Levels.Immortal);

        return (world, self);
    }
}
