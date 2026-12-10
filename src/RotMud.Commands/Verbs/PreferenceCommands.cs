// Ported from RoT 1.4 (rot14-src/src/alias.c, rot14-src/src/forget.c,
// rot14-src/src/act_info.c, rot14-src/src/act_wiz.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using System.Globalization;
using RotMud.Commands.Combat;
using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The player preference verbs: <c>alias</c> and <c>unalias</c> from <c>alias.c</c>,
/// <c>forget</c> and <c>remember</c> from <c>forget.c</c>, <c>title</c> and <c>description</c>
/// from <c>act_info.c</c>, <c>nosummon</c> and <c>notran</c> from <c>act_info.c</c>, and
/// <c>prefix</c> from <c>act_wiz.c</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// Everything here is per-player state that survives a relog: the alias pairs and the forgotten
/// names travel in the save document beside the title, the description, and the prefix that were
/// already there. None of these verbs touch the world, so all of them are cheap and none roll.
/// </para>
/// <para>
/// <c>alias</c> and <c>unalias</c> refuse the reserved spellings the source refuses, which is what
/// keeps <c>unalias</c> itself reachable: an alias named <c>una</c> would swallow the command that
/// removes it. The <c>alias</c> and <c>prefix</c> exemptions in
/// <see cref="InputSubstitution"/> are the other half of that rule.
/// </para>
/// <para>
/// <c>password</c> is here rather than with the transport because the row belongs to this family,
/// even though the work happens on the session: the old and new passwords are masked prompts and
/// an Argon2id verification, neither of which can live on the pulse thread. <c>scroll</c> is here
/// for the same reason, since the page length it writes is read by the pager on the session.
/// </para>
/// </remarks>
public static class PreferenceCommands
{
    /// <summary>Shown by <c>alias</c> when nothing is defined.</summary>
    public const string NoAliasesLine = "You have no aliases defined.";

    /// <summary>Header of the <c>alias</c> listing.</summary>
    public const string AliasesHeader = "Your current aliases are:";

    /// <summary>Refusal for a reserved alias name.</summary>
    public const string ReservedAliasLine = "Sorry, that word is reserved.";

    /// <summary>Refusal for a substitution that would shadow an editing command.</summary>
    public const string ForbiddenAliasLine = "That shall not be done!";

    /// <summary>Refusal once the alias table is full.</summary>
    public const string AliasLimitLine = "Sorry, you have reached the alias limit.";

    /// <summary>Shown by <c>unalias</c> when nothing matched.</summary>
    public const string NoSuchAliasLine = "No alias of that name to remove.";

    /// <summary>Shown when the player is not screening anybody.</summary>
    public const string NotForgettingLine = "You are not forgetting anyone.";

    /// <summary>Header of the <c>forget</c> and <c>remember</c> listing.</summary>
    public const string ForgettingHeader = "You are currently forgetting:";

    /// <summary>Refusal for a name that is already screened.</summary>
    public const string AlreadyForgottenLine = "You have already forgotten that person.";

    /// <summary>Refusal for the player's own name.</summary>
    public const string ForgotSelfLine = "You forget yourself for a moment, but it passes.";

    /// <summary>Refusal for an immortal, who cannot be screened.</summary>
    public const string ImmortalUnforgettableLine = "That person is very hard to forget.";

    /// <summary>Refusal for a name that is not in play.</summary>
    public const string NobodyPlayingLine = "No one by that name is playing.";

    /// <summary>Refusal once the forget table is full.</summary>
    public const string ForgetLimitLine = "Sorry, you have reached the forget limit.";

    /// <summary>The corner room refusal <c>title</c> shares with the channels.</summary>
    public const string TitleCornerLine = "Just keep your nose in the corner like a good little player.";

    /// <summary>Runs <c>alias</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Name and, when given, the substitution.</param>
    public static void Alias(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;

        if (actor.IsNpc)
        {
            return;
        }

        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);

        if (name.IsEmpty)
        {
            if (actor.Aliases.Count == 0)
            {
                SendToCharacter.WriteLine(context, NoAliasesLine);
                return;
            }

            SendToCharacter.WriteLine(context, AliasesHeader);

            foreach (CommandAlias alias in actor.Aliases)
            {
                SendToCharacter.Write(context, "    ");
                SendToCharacter.Write(context, alias.Name);
                SendToCharacter.Write(context, ":  ");
                SendToCharacter.WriteLine(context, alias.Substitution);
            }

            return;
        }

        if (InputSubstitution.IsReservedName(name))
        {
            SendToCharacter.WriteLine(context, ReservedAliasLine);
            return;
        }

        if (rest.IsEmpty)
        {
            foreach (CommandAlias alias in actor.Aliases)
            {
                if (alias.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                {
                    SendToCharacter.Write(context, alias.Name);
                    SendToCharacter.Write(context, " aliases to '");
                    SendToCharacter.Write(context, alias.Substitution);
                    SendToCharacter.WriteLine(context, "'.");
                    return;
                }
            }

            SendToCharacter.WriteLine(context, "That alias is not defined.");
            return;
        }

        if (InputSubstitution.IsReservedSubstitution(rest))
        {
            SendToCharacter.WriteLine(context, ForbiddenAliasLine);
            return;
        }

        for (int index = 0; index < actor.Aliases.Count; index++)
        {
            if (!actor.Aliases[index].Name.Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            actor.Aliases[index] = new CommandAlias(actor.Aliases[index].Name, new string(rest));

            SendToCharacter.Write(context, actor.Aliases[index].Name);
            SendToCharacter.Write(context, " is now realiased to '");
            SendToCharacter.Write(context, rest);
            SendToCharacter.WriteLine(context, "'.");
            return;
        }

        if (actor.Aliases.Count >= PlayerLimits.MaxAliases)
        {
            SendToCharacter.WriteLine(context, AliasLimitLine);
            return;
        }

        actor.Aliases.Add(new CommandAlias(Lower(name), new string(rest)));

        SendToCharacter.Write(context, name);
        SendToCharacter.Write(context, " is now aliased to '");
        SendToCharacter.Write(context, rest);
        SendToCharacter.WriteLine(context, "'.");
    }

    /// <summary>Runs <c>alia</c>, the abbreviation the source refuses.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored.</param>
    public static void AliasAbbreviated(in CommandContext context, ReadOnlySpan<char> argument)
    {
        _ = argument;

        SendToCharacter.WriteLine(context, "I'm sorry, alias must be entered in full.");
    }

    /// <summary>Runs <c>unalias</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Name to remove.</param>
    /// <remarks>
    /// The source tests <c>if (arg == '\0')</c>, a pointer comparison that can never be true, so
    /// its <c>Unalias what?</c> line is dead and an empty argument falls through to the
    /// no-such-alias refusal. That is kept, because a player who types nothing gets the same
    /// answer here as on the original server.
    /// </remarks>
    public static void Unalias(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;

        if (actor.IsNpc)
        {
            return;
        }

        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out _);

        // The source removes the first exact match and then walks the rest of the table down one
        // slot, which is what removing from the list does for us.
        int index = -1;

        for (int candidate = 0; candidate < actor.Aliases.Count; candidate++)
        {
            if (actor.Aliases[candidate].Name.Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                index = candidate;
                break;
            }
        }

        if (index < 0)
        {
            SendToCharacter.WriteLine(context, NoSuchAliasLine);
            return;
        }

        SendToCharacter.WriteLine(context, "Alias removed.");
        actor.Aliases.RemoveAt(index);
    }

    /// <summary>Runs <c>prefi</c>, the abbreviation the source refuses.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored.</param>
    public static void PrefixAbbreviated(in CommandContext context, ReadOnlySpan<char> argument)
    {
        _ = argument;

        SendToCharacter.WriteLine(context, "You cannot abbreviate the prefix command.");
    }

    /// <summary>Runs <c>prefix</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">New prefix, or empty to clear.</param>
    public static void Prefix(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;

        if (argument.IsEmpty)
        {
            if (actor.Prefix.Length == 0)
            {
                SendToCharacter.WriteLine(context, "You have no prefix to clear.");
                return;
            }

            SendToCharacter.WriteLine(context, "Prefix removed.");
            actor.Prefix = "";
            return;
        }

        bool changed = actor.Prefix.Length > 0;

        actor.Prefix = new string(argument);

        SendToCharacter.Write(context, changed ? "Prefix changed to " : "Prefix set to ");
        SendToCharacter.Write(context, argument);
        SendToCharacter.WriteLine(context, ".");
    }

    /// <summary>Runs <c>title</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">New title.</param>
    /// <remarks>
    /// The title ends in <c>{x</c> so a colour cannot leak into the next thing the who list
    /// prints, and it is cut at <see cref="PlayerLimits.MaxTitleLength"/> characters first.
    /// <c>set_title</c> then adds a leading space, unless the title starts with punctuation,
    /// which is what makes <c>title , the Bold</c> read as one phrase after the name.
    /// </remarks>
    public static void Title(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;

        if (actor.IsNpc || (actor.Act & (ActFlags)PlayerFlags.NoTitle) != 0)
        {
            return;
        }

        if (actor.InRoom?.Prototype.Vnum == RoomVnums.Corner && !actor.IsImmortal)
        {
            SendToCharacter.WriteLine(context, TitleCornerLine);
            return;
        }

        if (argument.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Change your title to what?");
            return;
        }

        ReadOnlySpan<char> text = argument.Length > PlayerLimits.MaxTitleLength
            ? argument[..PlayerLimits.MaxTitleLength]
            : argument;

        string title = string.Concat(text, "{x");

        actor.Title = NeedsNoSpace(title[0]) ? title : " " + title;

        SendToCharacter.WriteLine(context, "Ok.");
    }

    /// <summary>Runs <c>description</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">
    /// Empty to show, a leading <c>-</c> to drop the last line, a leading <c>+</c> to append, or
    /// text to replace.
    /// </param>
    /// <remarks>
    /// Lines are stored with the source's <c>\n\r</c> terminator, so a saved description is the
    /// same bytes the player file carried and <c>look</c> prints it unchanged.
    /// </remarks>
    public static void Description(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;

        if (!argument.IsEmpty)
        {
            if (argument[0] == '-')
            {
                RemoveLastDescriptionLine(context, actor);
                return;
            }

            string existing = actor.Description;

            if (argument[0] == '+')
            {
                argument = argument[1..].TrimStart();
            }
            else
            {
                existing = "";
            }

            if (existing.Length + argument.Length >= PlayerLimits.MaxStringLength - 2)
            {
                SendToCharacter.WriteLine(context, "Description too long.");
                return;
            }

            actor.Description = string.Concat(existing, argument, "\n\r");
        }

        SendToCharacter.WriteLine(context, "Your description is:");

        if (actor.Description.Length > 0)
        {
            SendToCharacter.Write(context, actor.Description);
        }
        else
        {
            SendToCharacter.WriteLine(context, "(None).");
        }
    }

    /// <summary>Runs <c>nosummon</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored, as in the source.</param>
    /// <remarks>
    /// A mobile toggles the <c>IMM_SUMMON</c> immunity instead of the player flag, which is the
    /// only place in the port where this verb reads the immunity vector.
    /// </remarks>
    public static void NoSummon(in CommandContext context, ReadOnlySpan<char> argument)
    {
        _ = argument;

        Character actor = context.Character;

        if (actor.IsNpc)
        {
            bool immune = (actor.Immunity & ImmunityFlags.Summon) != 0;

            actor.Immunity = immune ? actor.Immunity & ~ImmunityFlags.Summon : actor.Immunity | ImmunityFlags.Summon;

            SendToCharacter.WriteLine(
                context,
                immune ? "You are no longer immune to summon." : "You are now immune to summoning.");
            return;
        }

        TogglePlayerFlag(
            context,
            actor,
            PlayerFlags.NoSummon,
            "You are no longer immune to summon.",
            "You are now immune to summoning.");
    }

    /// <summary>Runs <c>notran</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored, as in the source.</param>
    public static void NoTran(in CommandContext context, ReadOnlySpan<char> argument)
    {
        _ = argument;

        Character actor = context.Character;

        if (actor.IsNpc)
        {
            return;
        }

        TogglePlayerFlag(
            context,
            actor,
            PlayerFlags.NoTran,
            "You are no longer immune to transport.",
            "You are now immune to transport.");
    }

    /// <summary>Runs <c>forget</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Player name to screen, or empty to list.</param>
    /// <remarks>
    /// The source walks the descriptor list looking for a playing character the actor can see,
    /// which is the world character list here. Only a name that is in play can be forgotten, so
    /// the list cannot be filled with people who do not exist.
    /// </remarks>
    public static void Forget(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;

        if (actor.IsNpc)
        {
            return;
        }

        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out _);

        if (name.IsEmpty)
        {
            WriteForgottenList(context, actor);
            return;
        }

        if (actor.IsForgotten(name))
        {
            SendToCharacter.WriteLine(context, AlreadyForgottenLine);
            return;
        }

        bool found = false;

        foreach (Character other in context.World.Characters)
        {
            if (other.IsNpc
                || !Visibility.CanSee(actor, other, context.World)
                || !name.Equals(other.Name, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            found = true;

            if (ReferenceEquals(other, actor))
            {
                SendToCharacter.WriteLine(context, ForgotSelfLine);
                return;
            }

            if (other.Level >= Levels.Immortal)
            {
                SendToCharacter.WriteLine(context, ImmortalUnforgettableLine);
                return;
            }
        }

        if (!found)
        {
            SendToCharacter.WriteLine(context, NobodyPlayingLine);
            return;
        }

        if (actor.Forgotten.Count >= PlayerLimits.MaxForget)
        {
            SendToCharacter.WriteLine(context, ForgetLimitLine);
            return;
        }

        actor.Forgotten.Add(Lower(name));

        SendToCharacter.Write(context, "You are now deaf to ");
        SendToCharacter.Write(context, name);
        SendToCharacter.WriteLine(context, ".");
    }

    /// <summary>Runs <c>forge</c>, the abbreviation the source refuses.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored.</param>
    public static void ForgetAbbreviated(in CommandContext context, ReadOnlySpan<char> argument)
    {
        _ = argument;

        SendToCharacter.WriteLine(context, "I'm sorry, forget must be entered in full.");
    }

    /// <summary>Runs <c>remember</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Player name to hear again, or empty to list.</param>
    public static void Remember(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;

        if (actor.IsNpc)
        {
            return;
        }

        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out _);

        if (name.IsEmpty)
        {
            WriteForgottenList(context, actor);
            return;
        }

        for (int index = 0; index < actor.Forgotten.Count; index++)
        {
            if (!actor.Forgotten[index].Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            SendToCharacter.WriteLine(context, "Forget removed.");
            actor.Forgotten.RemoveAt(index);
            return;
        }

        SendToCharacter.WriteLine(context, "No one by that name is forgotten.");
    }

    /// <summary>Runs <c>remembe</c>, the abbreviation the source refuses.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored.</param>
    public static void RememberAbbreviated(in CommandContext context, ReadOnlySpan<char> argument)
    {
        _ = argument;

        SendToCharacter.WriteLine(context, "I'm sorry, remember must be entered in full.");
    }

    private static void WriteForgottenList(in CommandContext context, Character actor)
    {
        if (actor.Forgotten.Count == 0)
        {
            SendToCharacter.WriteLine(context, NotForgettingLine);
            return;
        }

        SendToCharacter.WriteLine(context, ForgettingHeader);

        foreach (string entry in actor.Forgotten)
        {
            SendToCharacter.Write(context, "    ");
            SendToCharacter.WriteLine(context, entry);
        }
    }

    private static void TogglePlayerFlag(
        in CommandContext context,
        Character actor,
        PlayerFlags flag,
        string onLine,
        string offLine)
    {
        bool set = (actor.Act & (ActFlags)flag) != 0;

        actor.Act = set ? actor.Act & ~(ActFlags)flag : actor.Act | (ActFlags)flag;

        SendToCharacter.WriteLine(context, set ? onLine : offLine);
    }

    // one_argument lowercases the word it returns, so an alias name and a forgotten name are
    // stored the way the source stores them even though every comparison is case-insensitive.
    private static string Lower(ReadOnlySpan<char> text) => new string(text).ToLowerInvariant();

    /// <summary>Whether a whole word is an optionally signed integer, the <c>is_number</c> test.</summary>
    /// <param name="text">Word to test.</param>
    /// <returns>Whether the word is a number.</returns>
    private static bool IsNumber(ReadOnlySpan<char> text) =>
        !text.IsEmpty && int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out _);

    /// <summary>Reads a whole word as an integer, the <c>atoi</c> the source applies.</summary>
    /// <param name="text">Word to read.</param>
    /// <returns>The value, or zero when the word is not a number.</returns>
    private static int ParseNumber(ReadOnlySpan<char> text) =>
        int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int value) ? value : 0;

    private static bool NeedsNoSpace(char first) =>
        first is '.' or ',' or '!' or '?';

    private static void RemoveLastDescriptionLine(in CommandContext context, Character actor)
    {
        string description = actor.Description;

        if (description.Length == 0)
        {
            SendToCharacter.WriteLine(context, "No lines left to remove.");
            return;
        }

        // Every line the verb stores ends with "\n\r", so the last line starts just after the
        // second-to-last break. Dropping one line is therefore a scan back for the previous
        // '\r' rather than a split.
        int end = description.Length;

        while (end > 0 && description[end - 1] == '\r')
        {
            end--;
        }

        int previous = description.LastIndexOf('\r', Math.Max(0, end - 1));

        actor.Description = previous < 0 ? "" : description[..(previous + 1)];

        if (actor.Description.Length == 0)
        {
            SendToCharacter.WriteLine(context, "Description cleared.");
            return;
        }

        SendToCharacter.WriteLine(context, "Your description is:");
        SendToCharacter.Write(context, actor.Description);
    }

    /// <summary>Runs <c>scroll</c>, the page length setting.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Line count, or empty to report the current setting.</param>
    /// <remarks>
    /// The stored value is two less than what the player sees, so the report and the three refusals
    /// all speak in visible lines while <see cref="Character.Lines"/> holds the smaller number. A
    /// zero turns paging off entirely, which the pager reads as "send the whole thing".
    /// </remarks>
    public static void Scroll(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;
        ReadOnlySpan<char> word = ArgumentReader.Word(argument, out _);

        if (word.IsEmpty)
        {
            if (actor.Lines == 0)
            {
                SendToCharacter.WriteLine(context, "You do not page long messages.");
                return;
            }

            SendToCharacter.WriteLine(
                context,
                string.Concat(
                    "You currently display ",
                    VerbText.Number(actor.Lines + PageLengths.Overhead),
                    " lines per page."));

            return;
        }

        if (!IsNumber(word))
        {
            SendToCharacter.WriteLine(context, "You must provide a number.");
            return;
        }

        int lines = ParseNumber(word);

        if (lines == 0)
        {
            SendToCharacter.WriteLine(context, "Paging disabled.");
            actor.Lines = 0;
            return;
        }

        if (lines < PageLengths.Minimum || lines > PageLengths.Maximum)
        {
            SendToCharacter.WriteLine(context, "You must provide a reasonable number.");
            return;
        }

        actor.Lines = lines - PageLengths.Overhead;

        SendToCharacter.WriteLine(
            context,
            string.Concat("Scroll set to ", VerbText.Number(lines), " lines."));
    }

    /// <summary>Runs <c>password</c>, the masked credential change.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored; the source reads the pair off the line, the port masks both.</param>
    /// <remarks>
    /// The source takes <c>password &lt;old&gt; &lt;new&gt;</c> and verifies the old value with
    /// <c>crypt</c> on the spot. An Argon2id verification costs sixty four mebibytes and three
    /// passes, which cannot run on the pulse thread, so the port asks the session for the two
    /// values behind a mask and does the work on the thread pool. That is the one recorded
    /// deviation of the row, and it is why the arguments are ignored rather than parsed.
    /// </remarks>
    public static void Password(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;

        _ = argument;

        if (actor.IsNpc)
        {
            return;
        }

        if (context.Sink.BeginPasswordChange(actor))
        {
            return;
        }

        SendToCharacter.WriteLine(context, "You can't change your password here.");
    }
}
