using System.Text;
using RotMud.Commands.Lookup;
using RotMud.Core.Combat;
using RotMud.Core.Domain;
using RotMud.Core.Progression;

namespace RotMud.Server.Net;

/// <summary>
/// The last three states of <c>nanny</c>: the customization question
/// (<c>CON_DEFAULT_CHOICE</c>), the group menu (<c>CON_GEN_GROUPS</c>), and the weapon pick
/// (<c>CON_PICK_WEAPON</c>) from <c>ROT1_4Src/src/comm.c:2467-2576</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// The menu itself is <see cref="GroupMenu"/> in <c>RotMud.Core.Progression</c>; this file
/// only routes lines and writes what it returns, so the whole branch is testable without a
/// socket. The one seam the other way is the help lookup: the entries live in the corpus
/// (<c>area/group.are</c>), so the menu asks for a topic and this file answers from
/// <see cref="MudWorld.Helps"/>.
/// </para>
/// <para>
/// The menu's help answers are written whole rather than paged, which is a choice rather than a
/// gap: <c>do_help</c> ends in <c>page_to_char</c>, but a pager consumes input lines and the
/// menu's next line is a menu command, so a page would swallow the builder's answer.
/// </para>
/// </remarks>
public sealed partial class LoginFlow
{
    /// <summary>Learned percentage the weapon pick grants, from <c>learned[gsn] = 40</c>.</summary>
    private const int CreationWeaponSkill = 40;

    private const string CustomizeQuestion = "Do you wish to customize this character?";
    private const string CustomizeExplanation =
        "Customization takes time, but allows a wider range of skills and abilities.";
    private const string CustomizePrompt = "Customize (Y/N)? ";
    private const string CustomizeRetry = "Please answer (Y/N)? ";
    private const string AlreadyHaveSkills = "You already have the following skills:";
    private const string NoSkillsMessage = "You know no skills.";
    private const string WeaponHeader = "Please pick a weapon from the following choices:";
    private const string WeaponInvalid = "That's not a valid selection. Choices are:";
    private const string WeaponPrompt = "Your choice? ";
    private const string MenuChoices = "Choices are: list,learned,premise,add,drop,info,help, and done.";
    private const string NoHelpMessage = "No help on that word.";

    // weapon_table from const.c:102, in table order. The staff row practises the spear skill,
    // which is why the listed name and the skill it trains differ.
    private static readonly (string Name, int Skill)[] CreationWeapons =
    [
        ("sword", CombatSkills.Sword),
        ("mace", CombatSkills.Mace),
        ("dagger", CombatSkills.Dagger),
        ("axe", CombatSkills.Axe),
        ("staff", CombatSkills.Spear),
        ("flail", CombatSkills.Flail),
        ("whip", CombatSkills.Whip),
        ("polearm", CombatSkills.Polearm),
    ];

    /// <summary>Answers <c>Customize (Y/N)?</c>.</summary>
    /// <param name="session">Session in creation.</param>
    /// <param name="line">Line the player typed.</param>
    private void HandleDefaultChoice(DescriptorData session, ReadOnlySpan<char> line)
    {
        // nanny opens both branches with a blank line.
        _writer.WriteLine(session, "");

        Character? draft = session.PendingCharacter;

        if (draft is null)
        {
            ReturnToNamePrompt(session, _options.FailureMessage);
            return;
        }

        ReadOnlySpan<char> trimmed = line.Trim();

        if (trimmed.IsEmpty)
        {
            _writer.WriteText(session, CustomizeRetry);
            return;
        }

        switch (char.ToLowerInvariant(trimmed[0]))
        {
            case 'y':
                BeginMenu(session, draft);
                break;

            case 'n':
                // The TRUE here is the deduct argument: the balanced package is paid for out
                // of the race's points, which is why declining to customize can cost.
                SkillGrants.Add(draft, ClassTable.DefaultGroupOf(draft.Class), deduct: true);
                BeginWeaponPick(session, draft);
                break;

            default:
                _writer.WriteText(session, CustomizeRetry);
                break;
        }
    }

    /// <summary>Runs one line of the customization menu.</summary>
    /// <param name="session">Session in creation.</param>
    /// <param name="line">Line the player typed.</param>
    private void HandleGenGroups(DescriptorData session, ReadOnlySpan<char> line)
    {
        _writer.WriteLine(session, "");

        Character? draft = session.PendingCharacter;
        GroupMenu? menu = session.PendingMenu;

        if (draft is null || menu is null)
        {
            ReturnToNamePrompt(session, _options.FailureMessage);
            return;
        }

        ReadOnlySpan<char> trimmed = line.Trim();

        // nanny tests this word itself, with str_cmp, so "don" never reaches the parser.
        if (trimmed.Equals("done", StringComparison.OrdinalIgnoreCase))
        {
            StringBuilder summary = new();
            menu.Done(summary);
            _writer.WriteText(session, summary.ToString());

            session.PendingMenu = null;
            BeginWeaponPick(session, draft);
            return;
        }

        StringBuilder output = new();
        bool handled = menu.Parse(trimmed, output, LookupHelp);

        if (output.Length > 0)
        {
            _writer.WriteText(session, output.ToString());
        }

        if (!handled)
        {
            _writer.WriteLine(session, MenuChoices);
        }

        WriteHelp(session, "menu choice", draft);
    }

    /// <summary>Answers the weapon prompt.</summary>
    /// <param name="session">Session in creation.</param>
    /// <param name="line">Line the player typed.</param>
    private void HandlePickWeapon(DescriptorData session, ReadOnlySpan<char> line)
    {
        _writer.WriteLine(session, "");

        Character? draft = session.PendingCharacter;

        if (draft is null)
        {
            ReturnToNamePrompt(session, _options.FailureMessage);
            return;
        }

        int skill = LookupWeapon(draft, FirstWord(line));

        if (skill < 0)
        {
            _writer.WriteLine(session, WeaponInvalid);
            WriteWeaponChoices(session, draft);
            return;
        }

        draft.SetLearned(skill, CreationWeaponSkill);
        _writer.WriteLine(session, "");

        // nanny sends "motd" and then enters the world. The port has no CON_READ_MOTD stage,
        // so the entry is written here and registration follows.
        WriteHelp(session, "motd", draft);

        FinishCreation(session);
    }

    private void BeginMenu(DescriptorData session, Character draft)
    {
        GroupMenu menu = new(draft);
        session.PendingMenu = menu;

        WriteHelp(session, "group header", draft);

        StringBuilder costs = new();
        GroupCosts.ListAvailable(draft, menu, costs);
        _writer.WriteText(session, costs.ToString());

        _writer.WriteLine(session, AlreadyHaveSkills);
        WriteSkills(session, draft);
        WriteHelp(session, "menu choice", draft);

        session.TrySetState(ConnectionState.GenGroups);
        SendState(session);
    }

    private void BeginWeaponPick(DescriptorData session, Character draft)
    {
        _writer.WriteLine(session, "");
        _writer.WriteLine(session, WeaponHeader);
        WriteWeaponChoices(session, draft);

        session.TrySetState(ConnectionState.PickWeapon);
        SendState(session);
    }

    /// <summary>
    /// Lists the weapons the character has the skill for, which is the set the source builds
    /// by walking <c>weapon_table</c> and testing <c>learned</c>.
    /// </summary>
    private void WriteWeaponChoices(DescriptorData session, Character character)
    {
        StringBuilder names = new();

        foreach ((string name, int skill) in CreationWeapons)
        {
            if (character.GetLearned(skill) > 0)
            {
                names.Append(name).Append(' ');
            }
        }

        _writer.WriteLine(session, names.ToString());
        _writer.WriteText(session, WeaponPrompt);
    }

    /// <summary>Matches a word against <c>weapon_table</c>, the <c>weapon_lookup</c> port.</summary>
    /// <param name="character">Character whose skill gates the choice.</param>
    /// <param name="word">Word the player typed.</param>
    /// <returns>The skill the weapon practises, or -1 when the choice is not open to them.</returns>
    private static int LookupWeapon(Character character, ReadOnlySpan<char> word)
    {
        if (word.IsEmpty)
        {
            return -1;
        }

        foreach ((string name, int skill) in CreationWeapons)
        {
            if (char.ToLowerInvariant(name[0]) != char.ToLowerInvariant(word[0])
                || !name.AsSpan().StartsWith(word, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            return character.GetLearned(skill) > 0 ? skill : -1;
        }

        return -1;
    }

    private void WriteSkills(DescriptorData session, Character character)
    {
        StringBuilder output = new();

        if (!GroupCosts.ListSkills(character, output))
        {
            _writer.WriteLine(session, NoSkillsMessage);
            return;
        }

        _writer.WriteText(session, output.ToString());
    }

    private void WriteHelp(DescriptorData session, string topic, Character character)
    {
        _writer.WriteText(session, FindHelp(topic, character.Level) ?? NoHelpMessage);
        _writer.WriteLine(session, "");
    }

    /// <summary>Adapts the help lookup to the menu's callback shape.</summary>
    /// <remarks>
    /// The menu only ever runs for a character that has not entered the world, so its trust is
    /// zero and every ungated entry is readable.
    /// </remarks>
    private string? LookupHelp(string topic) => FindHelp(topic, 0);

    /// <summary>
    /// Resolves a help topic from the loaded corpus, the one seam the menu needs from this
    /// class. The gate is <c>do_help</c>'s own: an entry above the reader's trust is invisible.
    /// </summary>
    private string? FindHelp(ReadOnlySpan<char> topic, int trust)
    {
        if (topic.IsEmpty)
        {
            return null;
        }

        foreach (HelpData help in _world.Helps)
        {
            if (help.Level > trust || !KeywordResolver.IsName(topic, help.Keywords))
            {
                continue;
            }

            ReadOnlySpan<char> text = help.Text.AsSpan();

            // A leading period preserves the blank lines the author typed.
            if (!text.IsEmpty && text[0] == '.')
            {
                text = text[1..];
            }

            return text.ToString();
        }

        return null;
    }
}
