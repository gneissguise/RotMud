// Ported from RoT 1.4 (ROT1_4Src/src/wizlist.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using System.Text;
using RotMud.Core.Domain;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The <c>wizlist</c> banner, the frame <c>do_wizlist</c> builds in <c>wizlist.c</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// The frame is drawn once per level from <c>IMPLEMENTOR</c> down to <c>HERO + 1</c>, and a
/// level with nobody in it is skipped unless it is the bottom one, which still gets its bare
/// shelf. Names are laid out one, two, or three to a row depending on how many share the level,
/// which is the <c>lngth</c> state machine of the source: a level of three or more names packs
/// three across and closes the last, possibly short, row with whatever is left.
/// </para>
/// <para>
/// The colour of the name band depends on the level rather than on the reader: DemiGod and
/// above are bright green and everything below is cyan.
/// </para>
/// </remarks>
internal static class WizListBanner
{
    private const string Break = "\n\r";

    /// <summary>Width of the title row, which the source centres in seventy columns.</summary>
    private const int TitleWidth = 70;

    /// <summary>Renders the whole banner.</summary>
    /// <param name="roster">Roster to print, which must not be empty.</param>
    /// <returns>Text with ROT brace tokens and one break per line.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="roster"/> is null.</exception>
    public static string Build(WizList roster)
    {
        ArgumentNullException.ThrowIfNull(roster);

        StringBuilder banner = new(4096);

        banner.Append("{x  ").Append('_', 75).Append(Break);
        banner.Append("{x /\\_\\").Append(' ', 70).Append("\\_\\").Append(Break);

        int centring = (TitleWidth - StaffRecordCommands.WizListTitle.Length) / 2;
        string centred = StaffRecordCommands.WizListTitle + new string(' ', centring + 1);

        banner.Append("|/\\\\_\\{W")
            .Append(' ', Math.Max(0, TitleWidth - centred.Length))
            .Append(centred)
            .Append("{x\\_\\")
            .Append(Break);

        banner.Append("{x\\_/_|_|").Append(' ', 69).Append("|_|").Append(Break);

        for (int level = Levels.Implementor; level > Levels.Hero; level--)
        {
            int amount = roster.CountAt(level);

            if (amount == 0)
            {
                if (level == WizList.LowestLevel)
                {
                    WriteShelf(banner, level, top: true);
                }

                continue;
            }

            string title = WizList.TitleOf(level);

            banner.Append("{x    |_|{R")
                .Append(' ', Math.Max(0, 37 - title.Length))
                .Append(title)
                .Append(" {B[")
                .Append(VerbText.Number(level)).Append("]{x").Append(' ', 26).Append("|_|").Append(Break);
            banner.Append("{x    |_|{Y").Append(' ', 25).Append("******************{x")
                .Append(' ', 26).Append("|_|").Append(Break);

            WriteBand(banner, roster, level, amount);
            WriteShelf(banner, level, top: false);
        }

        banner.Append("{x/ \\ |_|").Append(' ', 69).Append("|_|").Append(Break);
        banner.Append("{x|\\//_/").Append(' ', 70).Append("/_/").Append(Break);
        banner.Append("{x \\/_/").Append('_', 71).Append("/_/").Append(Break);

        return banner.ToString();
    }

    /// <summary>
    /// One level's worth of names, laid out one, two, or three to a row.
    /// </summary>
    /// <param name="banner">Buffer being built.</param>
    /// <param name="roster">Roster to read.</param>
    /// <param name="level">Level being printed.</param>
    /// <param name="amount">How many names that level holds.</param>
    private static void WriteBand(StringBuilder banner, WizList roster, int level, int amount)
    {
        string colour = level >= StaffRecordCommands.DemiLevel ? "G" : "C";
        int column = 0;

        foreach (WizEntry entry in roster.Entries)
        {
            if (entry.Level != level)
            {
                continue;
            }

            switch (column)
            {
                case 0:
                    banner.Append("{x    |_|{").Append(colour);

                    if (amount > 2)
                    {
                        banner.Append(' ', 12).Append(VerbText.Pad(entry.Name, 17)).Append(' ');
                        column = 1;
                    }
                    else if (amount > 1)
                    {
                        banner.Append(' ', 21).Append(VerbText.Pad(entry.Name, 17)).Append(' ');
                        column = 1;
                    }
                    else
                    {
                        banner.Append(' ', 30).Append(VerbText.Pad(entry.Name, 39))
                            .Append("{x|_|").Append(Break);
                    }

                    break;

                case 1:
                    if (amount > 2)
                    {
                        banner.Append(VerbText.Pad(entry.Name, 17)).Append(' ');
                        column = 2;
                    }
                    else
                    {
                        banner.Append(VerbText.Pad(entry.Name, 30)).Append("{x|_|").Append(Break);
                        column = 0;
                    }

                    break;

                default:
                    banner.Append(VerbText.Pad(entry.Name, 21)).Append("{x|_|").Append(Break);
                    column = 0;
                    amount -= 3;
                    break;
            }
        }
    }

    /// <summary>
    /// Writes the shelf under a band, or the bottom shelf on its own, which the source indents
    /// with three spaces rather than four.
    /// </summary>
    /// <param name="banner">Buffer being built.</param>
    /// <param name="level">Level the shelf sits under.</param>
    /// <param name="top">Whether this is the bottom shelf drawn without a band above it.</param>
    private static void WriteShelf(StringBuilder banner, int level, bool top)
    {
        bool indented = !top && level == WizList.LowestLevel;

        banner.Append(indented || top ? "{x ___|_|" : "{x    |_|")
            .Append(' ', 69)
            .Append("|_|")
            .Append(Break);
    }
}
