// Ported from RoT 1.4 (ROT1_4Src/src/olc_act.c and ROT1_4Src/src/olc.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using System.Text;
using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.Verbs;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Resets;

namespace RotMud.Commands.Olc;

/// <summary>
/// The area editor's commands, the <c>aedit_table</c> rows of <c>olc_act.c</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// The record is the session's target vnum, the <c>EDIT_AREA</c> macro, which here is the area's
/// OLC number rather than a file name. `aedit reset` runs the same reset walk the area phase runs,
/// so a builder sees exactly what the next repopulate would do.
/// </para>
/// <para>
/// One row is missing on purpose: `aedit recall` is compiled out of the source with `#if 0`, so it
/// is not in <c>aedit_table</c> and the port does not offer it. The recall point it would set is
/// read only by `goto`.
/// </para>
/// </remarks>
public static class AreaEditor
{
    /// <summary>Prints the area header, the <c>aedit_show</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Unused.</param>
    /// <returns><see langword="false"/>: nothing was changed.</returns>
    public static bool Show(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (Editing(context, session) is not Area area)
        {
            return false;
        }

        StringBuilder text = new();

        text.Append("Name:     [").Append(Pad(area.Vnum, 5)).Append("] ").Append(area.Name)
            .Append('\n').Append('\r');
        text.Append("File:     ").Append(area.Header.FileName).Append('\n').Append('\r');
        text.Append("Vnums:    [").Append(area.MinVnum).Append('-').Append(area.MaxVnum)
            .Append("]\n\r");
        text.Append("Age:      [").Append(area.Age).Append("]\n\r");
        text.Append("Players:  [").Append(area.PlayerCount).Append("]\n\r");
        text.Append("Security: [").Append(area.Header.Security).Append("]\n\r");
        text.Append("Builders: [").Append(area.Header.Builders).Append("]\n\r");
        text.Append("Credits : [").Append(area.Header.Credits).Append("]\n\r");
        text.Append("Flags:    [").Append(AreaFlags(area)).Append("]\n\r");

        SendToCharacter.Write(context, text.ToString());
        return false;
    }

    /// <summary>Repopulates the area, the <c>aedit_reset</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Unused.</param>
    /// <returns><see langword="false"/>: the header did not change.</returns>
    public static bool Reset(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (Editing(context, session) is not Area area)
        {
            return false;
        }

        AreaReset.ResetArea(context.World, area, context.Generator);
        SendToCharacter.WriteLine(context, "Area reset.");
        return false;
    }

    /// <summary>Creates an empty area, the <c>aedit_create</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Unused.</param>
    /// <returns><see langword="false"/>: the new area is not a change to an existing one.</returns>
    public static bool Create(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        Area area = new(new AreaHeader
        {
            FileName = "",
            Name = "New Area",
        })
        {
            Added = true,
        };

        context.World.AddArea(area);
        session.Open(OlcState.Area, area.Vnum);
        SendToCharacter.WriteLine(context, "Area Created.");
        return false;
    }

    /// <summary>Sets the area name, the <c>aedit_name</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">New name.</param>
    /// <returns>Whether the record changed.</returns>
    public static bool Name(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (Editing(context, session) is not Area area)
        {
            return false;
        }

        ReadOnlySpan<char> word = argument.TrimStart();

        if (word.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Syntax:   name [$name]");
            return false;
        }

        area.Header.Name = word.ToString();
        SendToCharacter.WriteLine(context, "Name set.");
        return true;
    }

    /// <summary>Sets the credits string, the <c>aedit_credits</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">New credits.</param>
    /// <returns>Whether the record changed.</returns>
    public static bool Credits(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (Editing(context, session) is not Area area)
        {
            return false;
        }

        ReadOnlySpan<char> word = argument.TrimStart();

        if (word.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Syntax:   credits [$credits]");
            return false;
        }

        area.Header.Credits = word.ToString();
        SendToCharacter.WriteLine(context, "Credits set.");
        return true;
    }

    /// <summary>Sets the file name, the <c>aedit_file</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">New base name.</param>
    /// <returns>Whether the record changed.</returns>
    /// <remarks>
    /// The source appends <c>.are</c> itself and allows at most eight characters of base name, all
    /// letters or digits, which is why a builder types <c>filename midgaard</c> and reads back
    /// <c>midgaard.are</c>.
    /// </remarks>
    public static bool File(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (Editing(context, session) is not Area area)
        {
            return false;
        }

        ReadOnlySpan<char> word = ArgumentReader.Word(argument, out _);

        if (word.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Syntax:  filename [$file]");
            return false;
        }

        if (word.Length > 8)
        {
            SendToCharacter.WriteLine(context, "No more than eight characters allowed.");
            return false;
        }

        foreach (char letter in word)
        {
            if (!char.IsAsciiLetterOrDigit(letter))
            {
                SendToCharacter.WriteLine(context, "Only letters and numbers are valid.");
                return false;
            }
        }

        area.Header.FileName = string.Concat(word.ToString().ToLowerInvariant(), ".are");
        SendToCharacter.WriteLine(context, "Filename set.");
        return true;
    }

    /// <summary>Sets the reset age, the <c>aedit_age</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">New age.</param>
    /// <returns>Whether the record changed.</returns>
    public static bool Age(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (Editing(context, session) is not Area area)
        {
            return false;
        }

        if (!TryNumber(argument, out int value))
        {
            SendToCharacter.WriteLine(context, "Syntax:  age [#xage]");
            return false;
        }

        area.Age = value;
        SendToCharacter.WriteLine(context, "Age set.");
        return true;
    }

    /// <summary>Sets the builder security, the <c>aedit_security</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">New security level.</param>
    /// <returns>Whether the record changed.</returns>
    /// <remarks>
    /// A builder may not raise an area above their own security, so the ceiling is the editor's
    /// own number rather than a constant.
    /// </remarks>
    public static bool Security(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (Editing(context, session) is not Area area)
        {
            return false;
        }

        if (!TryNumber(argument, out int value))
        {
            SendToCharacter.WriteLine(context, "Syntax:  security [#xlevel]");
            return false;
        }

        if (value > context.Character.Security || value < 0)
        {
            if (context.Character.Security != 0)
            {
                SendToCharacter.WriteLine(context, $"Security is 0-{context.Character.Security}.");
            }
            else
            {
                SendToCharacter.WriteLine(context, "Security is 0 only.");
            }

            return false;
        }

        area.Header.Security = value;
        SendToCharacter.WriteLine(context, "Security set.");
        return true;
    }

    /// <summary>Toggles one name in the builder list, the <c>aedit_builder</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Builder name.</param>
    /// <returns>Whether the record changed.</returns>
    public static bool Builder(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (Editing(context, session) is not Area area)
        {
            return false;
        }

        ReadOnlySpan<char> word = ArgumentReader.Word(argument, out _);

        if (word.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Syntax:  builder [$name]  -toggles builder");
            SendToCharacter.WriteLine(context, "Syntax:  builder All      -allows everyone");
            return false;
        }

        string name = Capitalise(word.ToString());

        if (area.Header.Builders.Contains(name, StringComparison.Ordinal))
        {
            string remaining = OlcText.Unpad(OlcText.Replace(area.Header.Builders, name, ""));

            area.Header.Builders = remaining.Length == 0 ? "None" : remaining;
            SendToCharacter.WriteLine(context, "Builder removed.");
            return true;
        }

        string builders = area.Header.Builders;

        if (builders.Contains("None", StringComparison.Ordinal))
        {
            builders = OlcText.Unpad(OlcText.Replace(builders, "None", ""));
        }

        string combined = builders.Length != 0 ? string.Concat(builders, " ", name) : name;

        area.Header.Builders = OlcText.Proper(combined);
        SendToCharacter.WriteLine(context, "Builder added.");
        SendToCharacter.Write(context, area.Header.Builders);
        return true;
    }

    /// <summary>Sets both vnum bounds, the <c>aedit_vnum</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Lower and upper bound.</param>
    /// <returns>Whether the record changed.</returns>
    /// <remarks>
    /// The source sets the lower bound and then the upper, so a refused upper still leaves the
    /// lower in place and still reports a change. That order is kept.
    /// </remarks>
    public static bool Vnum(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (Editing(context, session) is not Area area)
        {
            return false;
        }

        ReadOnlySpan<char> lowerWord = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);
        ReadOnlySpan<char> upperWord = ArgumentReader.Word(rest, out _);

        if (!TryNumber(lowerWord, out int lower) || !TryNumber(upperWord, out int upper))
        {
            SendToCharacter.WriteLine(context, "Syntax:  vnum [#xlower] [#xupper]");
            return false;
        }

        if (lower > upper)
        {
            SendToCharacter.WriteLine(context, "AEdit:  Upper must be larger then lower.");
            return false;
        }

        if (!CheckRange(context, lower, upper))
        {
            SendToCharacter.WriteLine(context, "AEdit:  Range must include only this area.");
            return false;
        }

        if (context.World.GetAreaForVnum(lower) is Area owned && owned != area)
        {
            SendToCharacter.WriteLine(context, "AEdit:  Lower vnum already assigned.");
            return false;
        }

        area.Header.MinVnum = lower;
        SendToCharacter.WriteLine(context, "Lower vnum set.");

        if (context.World.GetAreaForVnum(upper) is Area taken && taken != area)
        {
            SendToCharacter.WriteLine(context, "AEdit:  Upper vnum already assigned.");
            return true;
        }

        area.Header.MaxVnum = upper;
        SendToCharacter.WriteLine(context, "Upper vnum set.");
        return true;
    }

    /// <summary>Sets the lower vnum bound, the <c>aedit_lvnum</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">New lower bound.</param>
    /// <returns>Whether the record changed.</returns>
    public static bool LowerVnum(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (Editing(context, session) is not Area area)
        {
            return false;
        }

        if (!TryNumber(argument, out int lower))
        {
            SendToCharacter.WriteLine(context, "Syntax:  min_vnum [#xlower]");
            return false;
        }

        if (lower > area.MaxVnum)
        {
            SendToCharacter.WriteLine(context, "AEdit:  Value must be less than the max_vnum.");
            return false;
        }

        if (!CheckRange(context, lower, area.MaxVnum))
        {
            SendToCharacter.WriteLine(context, "AEdit:  Range must include only this area.");
            return false;
        }

        if (context.World.GetAreaForVnum(lower) is Area owned && owned != area)
        {
            SendToCharacter.WriteLine(context, "AEdit:  Lower vnum already assigned.");
            return false;
        }

        area.Header.MinVnum = lower;
        SendToCharacter.WriteLine(context, "Lower vnum set.");
        return true;
    }

    /// <summary>Sets the upper vnum bound, the <c>aedit_uvnum</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">New upper bound.</param>
    /// <returns>Whether the record changed.</returns>
    public static bool UpperVnum(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (Editing(context, session) is not Area area)
        {
            return false;
        }

        if (!TryNumber(argument, out int upper))
        {
            SendToCharacter.WriteLine(context, "Syntax:  max_vnum [#xupper]");
            return false;
        }

        if (upper < area.MinVnum)
        {
            SendToCharacter.WriteLine(context, "AEdit:  Value must be greater than the min_vnum.");
            return false;
        }

        if (!CheckRange(context, area.MinVnum, upper))
        {
            SendToCharacter.WriteLine(context, "AEdit:  Range must include only this area.");
            return false;
        }

        if (context.World.GetAreaForVnum(upper) is Area owned && owned != area)
        {
            SendToCharacter.WriteLine(context, "AEdit:  Upper vnum already assigned.");
            return false;
        }

        area.Header.MaxVnum = upper;
        SendToCharacter.WriteLine(context, "Upper vnum set.");
        return true;
    }

    /// <summary>
    /// Whether a range touches at most one area, the <c>check_range</c> port.
    /// </summary>
    /// <param name="context">Command context.</param>
    /// <param name="lower">Lower bound.</param>
    /// <param name="upper">Upper bound.</param>
    /// <returns><see langword="false"/> when two areas fall inside the range.</returns>
    private static bool CheckRange(in CommandContext context, int lower, int upper)
    {
        int count = 0;

        foreach (Area area in context.World.Areas)
        {
            if ((lower <= area.MinVnum && area.MinVnum <= upper)
                || (lower <= area.MaxVnum && area.MaxVnum <= upper))
            {
                count++;
            }

            if (count > 1)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>The area the session is editing, the <c>EDIT_AREA</c> macro.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <returns>The area, or null when the target is gone.</returns>
    private static Area? Editing(in CommandContext context, OlcSession session)
    {
        if (session.State != OlcState.Area)
        {
            return null;
        }

        foreach (Area area in context.World.Areas)
        {
            if (area.Vnum == session.TargetVnum)
            {
                return area;
            }
        }

        return null;
    }

    /// <summary>The area flag words, the <c>flag_string(area_flags, ...)</c> call.</summary>
    /// <param name="area">Area being shown.</param>
    /// <returns>The bits the port models, or <c>none</c>.</returns>
    /// <remarks>
    /// Only two of the four <c>area_flags</c> bits mean anything here: <c>AREA_CHANGED</c> and
    /// <c>AREA_ADDED</c>, which are <see cref="Area.Changed"/> and <see cref="Area.Added"/>.
    /// <c>AREA_LOADING</c> is boot-time state the port never shows and <c>AREA_NONE</c> is zero.
    /// </remarks>
    private static string AreaFlags(Area area)
    {
        if (!area.Changed && !area.Added)
        {
            return FlagTables.None;
        }

        return area.Added ? "added changed" : "changed";
    }

    /// <summary>Upper-cases the first character of a string, the <c>UPPER</c> macro.</summary>
    /// <param name="word">Text to capitalise.</param>
    /// <returns>The text with its first character upper-cased.</returns>
    private static string Capitalise(string word) =>
        word.Length == 0 ? word : string.Concat(char.ToUpperInvariant(word[0]).ToString(), word.AsSpan(1));

    /// <summary>Right-aligns a number to a column, the source's <c>%5d</c>.</summary>
    /// <param name="value">Number to print.</param>
    /// <param name="width">Column width.</param>
    /// <returns>The padded digits.</returns>
    private static string Pad(int value, int width)
    {
        string text = value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return text.Length >= width ? text : new string(' ', width - text.Length) + text;
    }

    /// <summary>Parses a whole argument as a number, the <c>is_number</c> plus <c>atoi</c> pair.</summary>
    /// <param name="word">Argument to read.</param>
    /// <param name="value">Parsed value.</param>
    /// <returns>Whether the argument is a number.</returns>
    private static bool TryNumber(ReadOnlySpan<char> word, out int value)
    {
        word = word.Trim();

        if (word.IsEmpty)
        {
            value = 0;
            return false;
        }

        return int.TryParse(word, out value);
    }
}
