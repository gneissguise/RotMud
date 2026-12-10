// Ported from RoT 1.4 (rot14-src/src/act_info.c and rot14-src/src/act_comm.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Interp;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The configuration verbs: the nine <c>auto</c> toggles, the four display toggles, the prompt
/// setter, and the corpse privacy toggle.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// Every one of them is the same shape: test one bit, say what the new state means, and flip
/// it. The lines are not symmetric, though. The first half reports the state being left
/// ("Autoloot removed.") and the second the state being entered ("Automatic corpse looting
/// set."), so a shared helper still takes both strings rather than inventing one.
/// </para>
/// <para>
/// The seven <c>auto</c> verbs that read <c>PLR_*</c> and <c>noloot</c> refuse a mobile
/// outright, because a mobile has no configuration. <c>brief</c>, <c>compact</c>,
/// <c>long</c>, <c>show</c>, <c>combine</c>, <c>prompt</c>, and <c>autostore</c> do not, which
/// is the source's own inconsistency and is kept.
/// </para>
/// </remarks>
public static class ToggleCommands
{
    /// <summary>The column heading of <c>autolist</c>.</summary>
    public const string ListHeader = "   action     status";

    /// <summary>The rule under the heading.</summary>
    public const string ListRule = "---------------------";

    /// <summary>Width every toggle name is padded to in the listing.</summary>
    public const int ListNameWidth = 15;

    /// <summary>Longest prompt <c>prompt</c> accepts.</summary>
    public const int PromptMaximumLength = 50;

    /// <summary>Runs <c>autolist</c>, the <c>do_autolist</c> port from <c>act_info.c:809</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored.</param>
    public static void AutoList(in CommandContext context, ReadOnlySpan<char> argument)
    {
        _ = argument;

        Character actor = context.Character;

        if (actor.IsNpc)
        {
            return;
        }

        SendToCharacter.WriteLine(context, ListHeader);
        SendToCharacter.WriteLine(context, ListRule);

        Line(context, actor, "autoassist", PlayerFlags.AutoAssist);
        Line(context, actor, "autoexit", PlayerFlags.AutoExit);
        Line(context, actor, "autogold", PlayerFlags.AutoGold);
        Line(context, actor, "autoloot", PlayerFlags.AutoLoot);
        Line(context, actor, "autosac", PlayerFlags.AutoSac);
        Line(context, actor, "autosplit", PlayerFlags.AutoSplit);
        Line(context, actor, "autopeek", PlayerFlags.AutoPeek);

        SendToCharacter.WriteLine(
            context,
            Pad("autostore") + ((actor.Comm & CommFlags.Store) != 0 ? "ON" : "OFF"));

        SendToCharacter.WriteLine(
            context,
            Pad("compact mode") + ((actor.Comm & CommFlags.Compact) != 0 ? "ON" : "OFF"));

        SendToCharacter.WriteLine(
            context,
            Pad("prompt") + ((actor.Comm & CommFlags.Prompt) != 0 ? "ON" : "OFF"));

        SendToCharacter.WriteLine(
            context,
            Pad("combine items") + ((actor.Comm & CommFlags.Combine) != 0 ? "ON" : "OFF"));

        SendToCharacter.WriteLine(
            context,
            Pad("long flags") + ((actor.Comm & CommFlags.Long) != 0 ? "ON" : "OFF"));

        SendToCharacter.WriteLine(
            context,
            ((ulong)actor.Act & (ulong)PlayerFlags.CanLoot) == 0
                ? "Your corpse is safe from thieves."
                : "Your corpse may be looted.");

        SendToCharacter.WriteLine(
            context,
            ((ulong)actor.Act & (ulong)PlayerFlags.NoSummon) == 0
                ? "You can be summoned."
                : "You cannot be summoned.");

        SendToCharacter.WriteLine(
            context,
            ((ulong)actor.Act & (ulong)PlayerFlags.NoFollow) == 0
                ? "You accept followers."
                : "You do not welcome followers.");
    }

    /// <summary>Runs <c>autoassist</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored.</param>
    public static void AutoAssist(in CommandContext context, ReadOnlySpan<char> argument)
    {
        _ = argument;

        PlayerFlag(
            context,
            PlayerFlags.AutoAssist,
            "Autoassist removed.",
            "You will now assist when needed.");
    }

    /// <summary>Runs <c>autoexit</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored.</param>
    public static void AutoExit(in CommandContext context, ReadOnlySpan<char> argument)
    {
        _ = argument;

        PlayerFlag(
            context,
            PlayerFlags.AutoExit,
            "Exits will no longer be displayed.",
            "Exits will now be displayed.");
    }

    /// <summary>Runs <c>autogold</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored.</param>
    public static void AutoGold(in CommandContext context, ReadOnlySpan<char> argument)
    {
        _ = argument;

        PlayerFlag(
            context,
            PlayerFlags.AutoGold,
            "Autogold removed.",
            "Automatic gold looting set.");
    }

    /// <summary>Runs <c>autoloot</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored.</param>
    public static void AutoLoot(in CommandContext context, ReadOnlySpan<char> argument)
    {
        _ = argument;

        PlayerFlag(
            context,
            PlayerFlags.AutoLoot,
            "Autolooting removed.",
            "Automatic corpse looting set.");
    }

    /// <summary>Runs <c>autosac</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored.</param>
    public static void AutoSac(in CommandContext context, ReadOnlySpan<char> argument)
    {
        _ = argument;

        PlayerFlag(
            context,
            PlayerFlags.AutoSac,
            "Autosacrificing removed.",
            "Automatic corpse sacrificing set.");
    }

    /// <summary>Runs <c>autosplit</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored.</param>
    public static void AutoSplit(in CommandContext context, ReadOnlySpan<char> argument)
    {
        _ = argument;

        PlayerFlag(
            context,
            PlayerFlags.AutoSplit,
            "Autosplitting removed.",
            "Automatic gold splitting set.");
    }

    /// <summary>Runs <c>autopeek</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored.</param>
    public static void AutoPeek(in CommandContext context, ReadOnlySpan<char> argument)
    {
        _ = argument;

        PlayerFlag(
            context,
            PlayerFlags.AutoPeek,
            "Autopeek removed.",
            "Automatic peek set.");
    }

    /// <summary>Runs <c>autostore</c>, the <c>do_autostore</c> port from <c>act_comm.c:364</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored.</param>
    public static void AutoStore(in CommandContext context, ReadOnlySpan<char> argument)
    {
        _ = argument;

        CommFlag(
            context,
            CommFlags.Store,
            "You will no longer store tells during fights.",
            "You will now store tells during fights.");
    }

    /// <summary>Runs <c>brief</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored.</param>
    public static void Brief(in CommandContext context, ReadOnlySpan<char> argument)
    {
        _ = argument;

        CommFlag(
            context,
            CommFlags.Brief,
            "Full descriptions activated.",
            "Short descriptions activated.");
    }

    /// <summary>Runs <c>compact</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored.</param>
    public static void Compact(in CommandContext context, ReadOnlySpan<char> argument)
    {
        _ = argument;

        CommFlag(
            context,
            CommFlags.Compact,
            "Compact mode removed.",
            "Compact mode set.");
    }

    /// <summary>Runs <c>long</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored.</param>
    public static void Long(in CommandContext context, ReadOnlySpan<char> argument)
    {
        _ = argument;

        // The source writes this one inside out, testing for the bit being clear first, so a
        // first `long` reports the long flags being turned on. The meaning matches every other
        // toggle; only the order of the two lines is reversed.
        CommFlag(
            context,
            CommFlags.Long,
            "Short flags activated.",
            "Long flags activated.");
    }

    /// <summary>Runs <c>show</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored.</param>
    public static void Show(in CommandContext context, ReadOnlySpan<char> argument)
    {
        _ = argument;

        CommFlag(
            context,
            CommFlags.ShowAffects,
            "Affects will no longer be shown in score.",
            "Affects will now be shown in score.");
    }

    /// <summary>Runs <c>combine</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored.</param>
    public static void Combine(in CommandContext context, ReadOnlySpan<char> argument)
    {
        _ = argument;

        CommFlag(
            context,
            CommFlags.Combine,
            "Long inventory selected.",
            "Combined inventory selected.");
    }

    /// <summary>Runs <c>prompt</c>, the <c>do_prompt</c> port from <c>act_info.c:1080</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Prompt to set, empty to toggle prompts, or <c>all</c>.</param>
    /// <remarks>
    /// A prompt that ends with <c>%c</c> gets a reset and a space appended, because that token
    /// is a newline and anything after it would start on the wrong line. The source smashes
    /// tildes here as well; the port has already done that in the interpreter, which is the
    /// only way a tilde can arrive.
    /// </remarks>
    public static void Prompt(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;
        ReadOnlySpan<char> text = argument.TrimStart();

        if (text.IsEmpty)
        {
            CommFlag(
                context,
                CommFlags.Prompt,
                "You will no longer see prompts.",
                "You will now see prompts.");

            return;
        }

        string prompt;

        if (text.Equals("all", StringComparison.Ordinal))
        {
            prompt = "<%hhp %mm %vmv> ";
        }
        else
        {
            if (text.Length > PromptMaximumLength)
            {
                text = text[..PromptMaximumLength];
            }

            prompt = text.ToString();

            if (prompt.EndsWith("%c", StringComparison.Ordinal))
            {
                prompt += "{x ";
            }
        }

        actor.Prompt = prompt;
        SendToCharacter.WriteLine(context, "Prompt set to " + actor.Prompt);
    }

    /// <summary>Runs <c>noloot</c>, the <c>do_noloot</c> port from <c>act_info.c:1133</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored.</param>
    public static void NoLoot(in CommandContext context, ReadOnlySpan<char> argument)
    {
        _ = argument;

        PlayerFlag(
            context,
            PlayerFlags.CanLoot,
            "Your corpse is now safe from thieves.",
            "Your corpse may now be looted.");
    }

    /// <summary>Flips one player flag and says what the new state means.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="flag">Flag being flipped.</param>
    /// <param name="cleared">Line for the state being left.</param>
    /// <param name="set">Line for the state being entered.</param>
    private static void PlayerFlag(
        in CommandContext context,
        PlayerFlags flag,
        string cleared,
        string set)
    {
        Character actor = context.Character;

        if (actor.IsNpc)
        {
            return;
        }

        if (((ulong)actor.Act & (ulong)flag) != 0)
        {
            SendToCharacter.WriteLine(context, cleared);
            actor.Act &= ~(ActFlags)flag;
            return;
        }

        SendToCharacter.WriteLine(context, set);
        actor.Act |= (ActFlags)flag;
    }

    /// <summary>Flips one communication flag and says what the new state means.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="flag">Flag being flipped.</param>
    /// <param name="cleared">Line for the state being left.</param>
    /// <param name="set">Line for the state being entered.</param>
    private static void CommFlag(
        in CommandContext context,
        CommFlags flag,
        string cleared,
        string set)
    {
        Character actor = context.Character;

        if ((actor.Comm & flag) != 0)
        {
            SendToCharacter.WriteLine(context, cleared);
            actor.Comm &= ~flag;
            return;
        }

        SendToCharacter.WriteLine(context, set);
        actor.Comm |= flag;
    }

    /// <summary>One <c>autolist</c> row for a player flag.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="actor">Character being reported on.</param>
    /// <param name="name">Toggle name.</param>
    /// <param name="flag">Flag the toggle owns.</param>
    private static void Line(
        in CommandContext context,
        Character actor,
        string name,
        PlayerFlags flag) =>
        SendToCharacter.WriteLine(
            context,
            Pad(name) + (((ulong)actor.Act & (ulong)flag) != 0 ? "ON" : "OFF"));

    /// <summary>Pads a toggle name to the listing's column width.</summary>
    /// <param name="name">Toggle name.</param>
    /// <returns>The name followed by spaces.</returns>
    private static string Pad(string name) => name.PadRight(ListNameWidth, ' ');
}
