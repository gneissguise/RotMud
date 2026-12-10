using System.Globalization;
using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.Progression;
using RotMud.Core.Domain;
using RotMud.Core.Progression;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The <c>do_advance</c> port from <c>act_wiz.c:3293</c>, the immortal level setter.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// Raising a level calls <see cref="LevelUp.Apply"/> once per level and prints the
/// gain line <c>advance_level</c> produces, "Your gain is: hp/mana/move/practice".
/// Lowering first resets the character to level 1 with the <c>new_char</c> vital
/// defaults and then re-raises them, exactly as the source does, so a demotion cannot
/// leave inflated maxima behind.
/// </para>
/// <para>
/// Both directions keep the wizlist in step through <c>MudWorld.Wizards.Update</c>, and the save
/// after the change goes through <see cref="ICommandSink.SaveCharacter"/>, so it is asynchronous.
/// </para>
/// </remarks>
public static class AdvanceCommand
{
    /// <summary>Runs <c>advance</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Target name and level.</param>
    public static void Execute(in CommandContext context, ReadOnlySpan<char> argument)
    {
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);
        ReadOnlySpan<char> levelText = ArgumentReader.Word(rest, out _);

        if (name.IsEmpty || !TryParseLevel(levelText, out int level))
        {
            SendToCharacter.WriteLine(context, "Syntax: advance <char> <level>.");
            return;
        }

        Character? victim = FindWorldCharacter(context, name);

        if (victim is null)
        {
            SendToCharacter.WriteLine(context, "That player is not here.");
            return;
        }

        if (victim.IsNpc)
        {
            SendToCharacter.WriteLine(context, "Not on NPC's.");
            return;
        }

        if (level < 1 || level > Levels.MaxLevel)
        {
            SendToCharacter.WriteLine(context, "Level must be 1 to 110.");
            return;
        }

        if (level > TrustResolver.Resolve(context.Character))
        {
            SendToCharacter.WriteLine(context, "Limited to your trust level.");
            return;
        }

        if (level <= victim.Level)
        {
            Demote(context, victim, level);
        }
        else
        {
            SendToCharacter.WriteLine(context, "Raising a player's level!");
            SendToCharacter.WriteLine(context, victim, "{B******* {GOOOOHHHHHHHHHH  YYYYEEEESSS {B******{x");
            SendToCharacter.WriteLine(context, victim, "{B**** {WYou've been advanced to level " + VerbText.Number(level) + " {B****{x");
        }

        // do_advance keeps the wizlist in step in both directions, but only when the old or
        // the new level is above hero, which is the roster's own floor.
        if (victim.Level > Levels.Hero || level > Levels.Hero)
        {
            context.World.Wizards.Update(victim, level);
        }

        for (int step = victim.Level; step < level; step++)
        {
            victim.Level++;
            LevelGain gain = LevelUp.Apply(victim, context.Generator, context.World.NowSeconds);
            victim.Title = CharacterCreation.TitleFor(victim);

            SendGain(context, victim, gain);
        }

        victim.Experience = Experience.Cost(victim) * Math.Max(1, victim.Level);
        victim.Trust = 0;

        context.Sink.SaveCharacter(victim);
    }

    private static void Demote(in CommandContext context, Character victim, int level)
    {
        SendToCharacter.WriteLine(context, "Lowering a player's level!");
        SendToCharacter.WriteLine(context, victim, "{R******** {GOOOOHHHHHHHHHH  NNNNOOOO {R*******{x");
        SendToCharacter.WriteLine(context, victim, "{R**** {WYou've been demoted to level " + VerbText.Number(level) + " {R****{x");

        int practices = victim.Practice;

        victim.Level = 1;
        victim.Experience = Experience.Cost(victim);

        ref Vitals vitals = ref victim.Vitals;
        vitals.MaxHit = Vitals.NewCharacterValue;
        vitals.MaxMana = Vitals.NewCharacterValue;
        vitals.MaxMove = Vitals.NewCharacterValue;
        victim.Practice = 0;

        vitals.Hit = vitals.MaxHit;
        vitals.Mana = vitals.MaxMana;
        vitals.Move = vitals.MaxMove;

        // advance_level_quiet is silent but still refreshes the title, so a demotion to
        // level one lands on the level-one rank rather than keeping the old title.
        LevelUp.Apply(victim, context.Generator, context.World.NowSeconds);
        victim.Title = CharacterCreation.TitleFor(victim);
        victim.Practice = practices;
    }

    private static void SendGain(in CommandContext context, Character victim, LevelGain gain)
    {
        ref Vitals vitals = ref victim.Vitals;

        SendToCharacter.WriteLine(
            context,
            victim,
            LevelUps.GainLine(
                gain,
                vitals.MaxHit,
                vitals.MaxMana,
                vitals.MaxMove,
                victim.Practice));
    }

    private static Character? FindWorldCharacter(in CommandContext context, ReadOnlySpan<char> name)
    {
        Character actor = context.Character;

        if (KeywordResolver.IsName(name, actor.Name))
        {
            return actor;
        }

        // get_char_world finds mobiles as well, and do_advance then refuses them with
        // "Not on NPC's.", so the search must not filter them out.
        foreach (Character candidate in context.World.Characters)
        {
            if (KeywordResolver.IsName(name, candidate.Name))
            {
                return candidate;
            }
        }

        return null;
    }

    private static bool TryParseLevel(ReadOnlySpan<char> text, out int level) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out level);
}
