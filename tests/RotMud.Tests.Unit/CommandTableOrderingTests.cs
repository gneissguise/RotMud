using RotMud.Commands.Interp;
using RotMud.Core.Domain;

namespace RotMud.Tests.Unit;

[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class CommandTableOrderingTests
{
    // The active rows of cmd_table in interp.c, in order. Every name here must
    // appear at the same index in CommandTable, because resolution is first match
    // wins and moving a row changes which abbreviation wins.
    private const string ExpectedNames =
        "north east south west up down " +
        "at cast buy channels exits get goto group guild hit inventory kill look clan music mock " +
        "order practice rest sit sockets stand tell unlock wield wizhelp " +
        "affects areas bug changes commands compare consider count credits equipment examine ? help " +
        "idea info motd news peek read report rules score scan skills socials show spells story time " +
        "typo weather who whois wizlist worth " +
        "alia alias autolist autoassist autoexit autogold autoloot autosac autosplit autostore autopeek " +
        "brief colour color combine compact description long nofollow noloot nosummon notran outfit " +
        "password prompt scroll title unalias wimpy " +
        "afk answer ansi deaf emote pmote . gossip = cgossip - qgossip , grats gtell ; note pose quest " +
        "ask quote quiet reply replay say ' shout unread weddings yell " +
        "brandish close drink drop eat envenom fill give heal repent curse hold list lock open pick pour " +
        "put quaff recite remove sell second take sacrifice junk tap value wear zap " +
        "backstab bash bs berserk circle feed dirt disarm flee gouge kick murde murder rescue surrender trip " +
        "mob " +
        "enter follow gain go groups hide member play qui quit recall / rent save sleep sneak split steal " +
        "train track visible wake where donate cdonate class forge forget remembe remember voodoo " +
        "advance dump trust violate " +
        "allow ban deny disconnect dupe finger flag freeze permban protect reboo reboot set shutdow " +
        "shutdown wedpost wizlock " +
        "force load newlock nochannels noemote noclan norestore noshout notell notitle pack pecho purge " +
        "restore sla slay teleport transfer corner twit pardon " +
        "poofin poofout gecho ghost holylight incognito invis log memory mwhere owhere peace allpeace " +
        "penalty echo return snoop stat string switch wizinvis wecho vnum zecho clead " +
        "clone " +
        "wiznet immtalk imotd : smote prefi prefix mpoint mquest randclan sign immkiss squire knight " +
        "recover gset wizslap wipe mpdump mpstat " +
        "edit asave alist resets redit medit aedit oedit mpedit " +
        "restring delet delete rerol reroll";

    // Rows the port adds after the last source row. They sit at the end so no abbreviation above
    // moves: nothing in cmd_table starts with `ev`, so `e`, `ex`, and `exa` still reach east,
    // exits, and examine, and nothing starts with `remor`, so `rem` and `remo` still reach
    // remove.
    private const string PortNames = "eval remort";

    [Fact]
    public void TableMatchesTheSourceOrderExactly()
    {
        string[] expected = ExpectedNames.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        string[] ported = PortNames.Split(' ', StringSplitOptions.RemoveEmptyEntries);

        Assert.Equal(306, expected.Length);
        Assert.Equal(expected.Length + ported.Length, CommandTable.Entries.Length);

        for (int index = 0; index < expected.Length; index++)
        {
            Assert.Equal(expected[index], CommandTable.Entries[index].Name);
        }

        for (int index = 0; index < ported.Length; index++)
        {
            Assert.Equal(ported[index], CommandTable.Entries[expected.Length + index].Name);
        }
    }

    [Theory]
    [InlineData("k", "kill")]
    [InlineData("ki", "kill")]
    [InlineData("kil", "kill")]
    [InlineData("kic", "kick")]
    [InlineData("kick", "kick")]
    [InlineData("s", "south")]
    [InlineData("so", "south")]
    [InlineData("sa", "say")]
    [InlineData("sav", "save")]
    [InlineData("sc", "score")]
    [InlineData("sca", "scan")]
    [InlineData("soc", "sockets")]
    [InlineData("sh", "show")]
    [InlineData("shou", "shout")]
    [InlineData("se", "sell")]
    [InlineData("sl", "sleep")]
    [InlineData("sla", "sla")]
    [InlineData("slay", "slay")]
    [InlineData("st", "stand")]
    [InlineData("sto", "story")]
    [InlineData("str", "string")]
    [InlineData("su", "surrender")]
    [InlineData("sw", "switch")]
    [InlineData("sp", "spells")]
    [InlineData("spl", "split")]
    [InlineData("c", "cast")]
    [InlineData("ch", "channels")]
    [InlineData("cl", "clan")]
    [InlineData("clo", "close")]
    [InlineData("co", "commands")]
    [InlineData("com", "commands")]
    [InlineData("comp", "compare")]
    [InlineData("con", "consider")]
    [InlineData("cou", "count")]
    [InlineData("cre", "credits")]
    [InlineData("w", "west")]
    [InlineData("we", "west")]
    [InlineData("wea", "weather")]
    [InlineData("wear", "wear")]
    [InlineData("wak", "wake")]
    [InlineData("wh", "who")]
    [InlineData("whe", "where")]
    [InlineData("whoi", "whois")]
    [InlineData("wi", "wield")]
    [InlineData("wiz", "wizhelp")]
    [InlineData("wo", "worth")]
    [InlineData("n", "north")]
    [InlineData("ne", "news")]
    [InlineData("no", "north")]
    [InlineData("nof", "nofollow")]
    [InlineData("nol", "noloot")]
    [InlineData("nos", "nosummon")]
    [InlineData("not", "notran")]
    [InlineData("note", "note")]
    [InlineData("o", "order")]
    [InlineData("ou", "outfit")]
    [InlineData("op", "open")]
    [InlineData("ow", "owhere")]
    [InlineData("e", "east")]
    [InlineData("ex", "exits")]
    [InlineData("exa", "examine")]
    [InlineData("ev", "eval")]
    [InlineData("eva", "eval")]
    [InlineData("em", "emote")]
    [InlineData("ent", "enter")]
    [InlineData("en", "envenom")]
    [InlineData("ec", "echo")]
    [InlineData("a", "at")]
    [InlineData("af", "affects")]
    [InlineData("al", "alia")]
    [InlineData("alias", "alias")]
    [InlineData("alis", "alist")]
    [InlineData("all", "allow")]
    [InlineData("an", "answer")]
    [InlineData("as", "ask")]
    [InlineData("au", "autolist")]
    [InlineData("adv", "advance")]
    [InlineData("g", "get")]
    [InlineData("go", "goto")]
    [InlineData("gra", "grats")]
    [InlineData("gos", "gossip")]
    [InlineData("gt", "gtell")]
    [InlineData("gu", "guild")]
    [InlineData("ga", "gain")]
    [InlineData("d", "down")]
    [InlineData("de", "description")]
    [InlineData("dea", "deaf")]
    [InlineData("den", "deny")]
    [InlineData("di", "dirt")]
    [InlineData("dis", "disarm")]
    [InlineData("disc", "disconnect")]
    [InlineData("don", "donate")]
    [InlineData("dri", "drink")]
    [InlineData("dro", "drop")]
    [InlineData("du", "dump")]
    [InlineData("dup", "dupe")]
    [InlineData("p", "practice")]
    [InlineData("pr", "practice")]
    [InlineData("pre", "prefi")]
    [InlineData("pro", "prompt")]
    [InlineData("pe", "peek")]
    [InlineData("pi", "pick")]
    [InlineData("pl", "play")]
    [InlineData("pm", "pmote")]
    [InlineData("po", "pose")]
    [InlineData("pa", "password")]
    [InlineData("par", "pardon")]
    [InlineData("pu", "put")]
    [InlineData("t", "tell")]
    [InlineData("te", "tell")]
    [InlineData("tel", "tell")]
    [InlineData("tele", "teleport")]
    [InlineData("ti", "time")]
    [InlineData("tit", "title")]
    [InlineData("tr", "trip")]
    [InlineData("tra", "train")]
    [InlineData("trac", "track")]
    [InlineData("tran", "transfer")]
    [InlineData("tw", "twit")]
    [InlineData("ty", "typo")]
    [InlineData("r", "rest")]
    [InlineData("re", "rest")]
    [InlineData("rea", "read")]
    [InlineData("rep", "report")]
    [InlineData("rem", "remove")]
    [InlineData("rec", "recite")]
    [InlineData("ren", "rent")]
    [InlineData("ret", "return")]
    [InlineData("ra", "randclan")]
    [InlineData("h", "hit")]
    [InlineData("he", "help")]
    [InlineData("hid", "hide")]
    [InlineData("ho", "hold")]
    [InlineData("m", "music")]
    [InlineData("mo", "mock")]
    [InlineData("mob", "mob")]
    [InlineData("mot", "motd")]
    [InlineData("me", "member")]
    [InlineData("memo", "memory")]
    [InlineData("mw", "mwhere")]
    [InlineData("med", "medit")]
    [InlineData("mpe", "mpedit")]
    [InlineData("b", "buy")]
    [InlineData("bu", "buy")]
    [InlineData("ba", "backstab")]
    [InlineData("bas", "bash")]
    [InlineData("bs", "bs")]
    [InlineData("be", "berserk")]
    [InlineData("br", "brief")]
    [InlineData("f", "fill")]
    [InlineData("fi", "fill")]
    [InlineData("fe", "feed")]
    [InlineData("fl", "flee")]
    [InlineData("fo", "follow")]
    [InlineData("forc", "force")]
    [InlineData("fin", "finger")]
    [InlineData("l", "look")]
    [InlineData("lo", "look")]
    [InlineData("li", "list")]
    [InlineData("loc", "lock")]
    [InlineData("loa", "load")]
    [InlineData("log", "log")]
    [InlineData("i", "inventory")]
    [InlineData("in", "inventory")]
    [InlineData("id", "idea")]
    [InlineData("inf", "info")]
    [InlineData("inc", "incognito")]
    [InlineData("im", "immtalk")]
    [InlineData("imot", "imotd")]
    [InlineData("q", "qgossip")]
    [InlineData("qu", "quest")]
    [InlineData("quo", "quote")]
    [InlineData("qui", "quiet")]
    [InlineData("qua", "quaff")]
    [InlineData("quit", "quit")]
    [InlineData("u", "up")]
    [InlineData("un", "unlock")]
    [InlineData("una", "unalias")]
    [InlineData("unr", "unread")]
    [InlineData("v", "value")]
    [InlineData("vi", "visible")]
    [InlineData("vio", "violate")]
    [InlineData("vo", "voodoo")]
    [InlineData("vn", "vnum")]
    [InlineData("y", "yell")]
    [InlineData("j", "junk")]
    [InlineData("z", "zap")]
    [InlineData("ze", "zecho")]
    [InlineData("?", "?")]
    [InlineData("'", "'")]
    [InlineData(":", ":")]
    [InlineData("/", "/")]
    [InlineData(",", ",")]
    [InlineData(";", ";")]
    [InlineData("=", "=")]
    [InlineData("-", "-")]
    [InlineData(".", ".")]
    public void AbbreviationsResolveInTableOrder(string typed, string expected)
    {
        Assert.True(CommandTable.TryResolve(typed, 200, 7, 110, out CommandDef entry));
        Assert.Equal(expected, entry.Name);
    }

    [Fact]
    public void ShorterPrefixLosesToAnEarlierRow()
    {
        // go and qui are in the table but unreachable by their own names.
        Assert.True(CommandTable.TryResolve("go", 200, 7, 110, out CommandDef goEntry));
        Assert.Equal("goto", goEntry.Name);

        Assert.True(CommandTable.TryResolve("qui", 200, 7, 110, out CommandDef quiEntry));
        Assert.Equal("quiet", quiEntry.Name);

        Assert.True(CommandTable.TryResolve("quit", 200, 7, 110, out CommandDef quitEntry));
        Assert.Equal("quit", quitEntry.Name);
    }

    [Fact]
    public void BucketLookupAgreesWithALinearScanForEveryPrefix()
    {
        ReadOnlySpan<CommandDef> entries = CommandTable.Entries;

        foreach (CommandDef entry in entries)
        {
            for (int length = 1; length <= entry.Name.Length; length++)
            {
                ReadOnlySpan<char> typed = entry.Name.AsSpan(0, length);

                bool linearFound = LinearMatch(entries, typed, out string? linearName);
                bool bucketFound = CommandTable.TryResolve(typed, 200, 7, 110, out CommandDef resolved);

                Assert.Equal(linearFound, bucketFound);

                if (linearFound)
                {
                    Assert.Equal(linearName, resolved.Name);
                }
            }
        }
    }

    [Fact]
    public void ImplementedRowsCarryHandlers()
    {
        foreach (string name in new[] { "north", "east", "south", "west", "up", "down", "look", "say", "'", "help", "?", "credits", "cast", "affects", "exits", "scan", "where", "worth", "spells", "socials" })
        {
            Assert.True(CommandTable.TryResolve(name, 200, 7, 110, out CommandDef entry));
            Assert.NotNull(entry.Handler);
        }

        Assert.True(CommandTable.TryResolve("password", 200, 7, 110, out CommandDef password));
        Assert.NotNull(password.Handler);

        // mpedit was the last unbound row and 5.7 bound it, so every row of cmd_table now
        // carries a handler. The type says so: CommandDef.Handler is no longer nullable and the
        // interpreter has no "not available yet" branch left to reach.
        Assert.True(CommandTable.TryResolve("mpedit", 200, 7, 110, out CommandDef mpedit));
        Assert.NotNull(mpedit.Handler);
    }

    [Fact]
    public void ShortInitializerRowsKeepTheCZeroFill()
    {
        Assert.True(CommandTable.TryResolve("edit", 200, 7, 110, out CommandDef edit));
        Assert.Equal(0, edit.Tier);
        Assert.Equal(CommandLog.Always, edit.Log);
        Assert.False(edit.Show);
        Assert.Equal(Positions.Dead, edit.Position);

        Assert.True(CommandTable.TryResolve("mob", 200, 7, 110, out CommandDef mob));
        Assert.Equal(2, mob.Tier);
        Assert.Equal(CommandLog.Normal, mob.Log);
        Assert.False(mob.Show);
    }

    [Fact]
    public void TierGateNeedsAClassOrHeroLevel()
    {
        Assert.False(CommandTable.TryResolve("wizhelp", 200, 0, 50, out _));

        Assert.True(CommandTable.TryResolve("wizhelp", 200, Levels.TierClassMinimum, 50, out CommandDef classed));
        Assert.Equal("wizhelp", classed.Name);

        Assert.True(CommandTable.TryResolve("wizhelp", 200, 0, Levels.Hero, out CommandDef hero));
        Assert.Equal("wizhelp", hero.Name);
    }

    [Fact]
    public void LevelGateRunsBeforeThePrefixMatch()
    {
        // at sits at index 6 with level 104, so a low-trust scan must fall through
        // to the next row that starts with a, which is affects.
        Assert.True(CommandTable.TryResolve("a", 10, 0, 10, out CommandDef entry));
        Assert.Equal("affects", entry.Name);
    }

    [Fact]
    public void MovementRowsSuppressLogging()
    {
        foreach (string name in new[] { "north", "east", "south", "west", "up", "down" })
        {
            Assert.True(CommandTable.TryResolve(name, 200, 7, 110, out CommandDef entry));
            Assert.Equal(CommandLog.Never, entry.Log);
            Assert.False(entry.Show);
            Assert.Equal(Positions.Standing, entry.Position);
        }
    }

    private static bool LinearMatch(ReadOnlySpan<CommandDef> entries, ReadOnlySpan<char> typed, out string? name)
    {
        foreach (CommandDef entry in entries)
        {
            if (entry.Level <= 200
                && entry.Name.AsSpan().StartsWith(typed, StringComparison.OrdinalIgnoreCase)
                && CommandTable.AllowsTier(entry, 7, 110))
            {
                name = entry.Name;
                return true;
            }
        }

        name = null;
        return false;
    }
}
