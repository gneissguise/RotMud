// Ported from RoT 1.4 (ROT1_4Src/src/mob_prog.c, the seven trigger entry points).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using System.Globalization;
using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.MobCmds;
using RotMud.Core.Dice;
using RotMud.Core.Domain;

namespace RotMud.Commands.MobProg;

/// <summary>
/// The seven entry points a program can be fired from, the <c>mp_*_trigger</c> family of
/// <c>mob_prog.c</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// A mobile's bindings live on its prototype, and each binding names a trigger bit, a program
/// vnum, and a phrase whose meaning depends on the trigger: a substring for <c>act</c> and
/// <c>speech</c>, a percentage for <c>percent</c>'s family, an amount of silver for
/// <c>bribe</c>, a direction for <c>exit</c>, an object vnum or keyword for <c>give</c>, and a
/// hit point percentage for <c>hpcnt</c>.
/// </para>
/// <para>
/// The compiled program arrives through <see cref="MudWorld.Programs"/>, which the host installs
/// from its per-area <c>MobProgSet</c>s. A binding whose program never compiled is skipped, and
/// for <c>act</c> and <c>exit</c> the first phrase match still ends the scan, because the source
/// breaks whether the program exists or not.
/// </para>
/// <para>
/// Three triggers the table names have no caller anywhere in ROT 1.4: <c>random</c>,
/// <c>time</c>, and <c>delay</c>. <c>mob delay</c> writes <c>mprog_delay</c> and nothing ever
/// decrements it, so a <c>delay</c> binding can only be fired by the port inventing a caller.
/// They are left unfired, which is what the source does, and `isdelay` consequently tests false
/// for everything.
/// </para>
/// </remarks>
public static class Triggers
{
    /// <summary>Whether a mobile's prototype carries a trigger bit, the <c>HAS_TRIGGER</c> macro.</summary>
    /// <param name="character">Character to test.</param>
    /// <param name="trigger">Trigger bit.</param>
    /// <returns><see langword="true"/> when the prototype binds that kind of program.</returns>
    public static bool Has(Character character, MobProgTrigger trigger) =>
        character.Prototype is MobileData prototype
        && (prototype.MobProgFlags & trigger) != 0;

    /// <summary>
    /// Fires a line-matching trigger on one mobile, the <c>mp_act_trigger</c> port.
    /// </summary>
    /// <param name="context">Command context of the line's actor.</param>
    /// <param name="mobile">Mobile the line was written to or spoken to.</param>
    /// <param name="actor">Character the line is about, the <c>$n</c> of the program.</param>
    /// <param name="victim">Second character the line named, if any.</param>
    /// <param name="primary">Object the line named, for <c>$o</c> and <c>$p</c>.</param>
    /// <param name="secondary">Second object, if any.</param>
    /// <param name="line">The expanded line, which the phrase is searched in.</param>
    /// <param name="trigger"><c>act</c> or <c>speech</c>, the two triggers that search a line.</param>
    /// <remarks>
    /// The first binding whose phrase appears in the line runs and ends the scan. The search is
    /// a case-sensitive substring, which is what <c>strstr</c> is, so a phrase a builder
    /// capitalised only matches a capitalised line.
    /// </remarks>
    public static void ActLine(
        in CommandContext context,
        Character mobile,
        Character? actor,
        Character? victim,
        GameObject? primary,
        GameObject? secondary,
        ReadOnlySpan<char> line,
        MobProgTrigger trigger = MobProgTrigger.Act)
    {
        foreach (MobProgBinding binding in Bindings(mobile))
        {
            if (binding.Trigger != trigger)
            {
                continue;
            }

            if (line.IndexOf(binding.Phrase.AsSpan(), StringComparison.Ordinal) < 0)
            {
                continue;
            }

            Run(context, mobile, binding, actor, victim, primary, secondary, "");
            return;
        }
    }

    /// <summary>
    /// Fires a percentage trigger on one mobile, the <c>mp_percent_trigger</c> port.
    /// </summary>
    /// <param name="context">Command context.</param>
    /// <param name="mobile">Mobile whose bindings are scanned.</param>
    /// <param name="actor">Character the program acts on, or null.</param>
    /// <param name="primary">First object argument, or null.</param>
    /// <param name="secondary">Second object argument, or null.</param>
    /// <param name="trigger">Trigger bit to fire.</param>
    /// <returns><see langword="true"/> when a program ran.</returns>
    public static bool Percent(
        in CommandContext context,
        Character mobile,
        Character? actor,
        GameObject? primary,
        GameObject? secondary,
        MobProgTrigger trigger)
    {
        foreach (MobProgBinding binding in Bindings(mobile))
        {
            if (binding.Trigger != trigger)
            {
                continue;
            }

            if (Roll.Percent(context.Generator) < (int)MobProgRuntime.ParseNumber(binding.Phrase))
            {
                return Run(context, mobile, binding, actor, null, primary, secondary, "");
            }
        }

        return false;
    }

    /// <summary>Fires the bribe trigger, the <c>mp_bribe_trigger</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="mobile">Mobile being given money.</param>
    /// <param name="giver">Character handing the money over.</param>
    /// <param name="amount">The gift in silver.</param>
    public static void Bribe(in CommandContext context, Character mobile, Character giver, int amount)
    {
        foreach (MobProgBinding binding in Bindings(mobile))
        {
            if (binding.Trigger == MobProgTrigger.Bribe
                && amount >= (int)MobProgRuntime.ParseNumber(binding.Phrase))
            {
                Run(context, mobile, binding, giver, null, null, null, "");
                return;
            }
        }
    }

    /// <summary>
    /// Fires the exit triggers on every mobile in the room, the <c>mp_exit_trigger</c> port.
    /// </summary>
    /// <param name="context">Command context of the traveler.</param>
    /// <param name="traveller">Character about to walk.</param>
    /// <param name="door">Direction index.</param>
    /// <returns>
    /// <see langword="true"/> when a program ran, which cancels the step: the caller returns
    /// before moving, exactly as <c>do_move</c> does.
    /// </returns>
    /// <remarks>
    /// <c>exit</c> only fires on a mobile that is standing at its default position, so a busy
    /// guard cannot stop a player walking past; <c>exall</c> has no such guard and is the trigger
    /// a builder uses when every entry must be caught.
    /// </remarks>
    public static bool Exit(in CommandContext context, Character traveller, int door)
    {
        if (traveller.InRoom is not Room room)
        {
            return false;
        }

        for (Character? mobile = room.People; mobile is not null; mobile = mobile.NextInRoom)
        {
            if (!mobile.IsNpc
                || (!Has(mobile, MobProgTrigger.Exit) && !Has(mobile, MobProgTrigger.Exall)))
            {
                continue;
            }

            foreach (MobProgBinding binding in Bindings(mobile))
            {
                if (door != (int)MobProgRuntime.ParseNumber(binding.Phrase))
                {
                    continue;
                }

                if (binding.Trigger == MobProgTrigger.Exit
                    && mobile.Position == mobile.DefaultPosition
                    && Visibility.CanSee(mobile, traveller, context.World))
                {
                    Run(context, mobile, binding, traveller, null, null, null, "");
                    return true;
                }

                if (binding.Trigger == MobProgTrigger.Exall)
                {
                    Run(context, mobile, binding, traveller, null, null, null, "");
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Fires the give trigger on a mobile, the <c>mp_give_trigger</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="mobile">Mobile receiving the object.</param>
    /// <param name="giver">Character handing it over.</param>
    /// <param name="item">Object given.</param>
    /// <remarks>
    /// The phrase is either an object vnum or a list of keywords, and the object is handed to the
    /// program as <c>$o</c> rather than only being findable by keyword, which is what lets a
    /// program act on the piece it was just given.
    /// </remarks>
    public static void Give(
        in CommandContext context,
        Character mobile,
        Character giver,
        GameObject item)
    {
        foreach (MobProgBinding binding in Bindings(mobile))
        {
            if (binding.Trigger != MobProgTrigger.Give)
            {
                continue;
            }

            if (MobProgRuntime.IsNumber(binding.Phrase))
            {
                if (item.Vnum == (int)MobProgRuntime.ParseNumber(binding.Phrase))
                {
                    Run(context, mobile, binding, giver, null, item, null, "");
                    return;
                }

                continue;
            }

            ReadOnlySpan<char> phrase = binding.Phrase.AsSpan();

            while (!phrase.IsEmpty)
            {
                ReadOnlySpan<char> word = ArgumentReader.Word(phrase, out phrase);

                if (word.IsEmpty)
                {
                    break;
                }

                if (word.Equals("all", StringComparison.OrdinalIgnoreCase)
                    || KeywordResolver.IsName(word, item.Keywords))
                {
                    Run(context, mobile, binding, giver, null, item, null, "");
                    return;
                }
            }
        }
    }

    /// <summary>
    /// Greets a character arriving in a room, the <c>mp_greet_trigger</c> port.
    /// </summary>
    /// <param name="context">Command context of the arriving character.</param>
    /// <param name="traveller">Character who just arrived.</param>
    public static void Greet(in CommandContext context, Character traveller)
    {
        if (traveller.InRoom is not Room room)
        {
            return;
        }

        for (Character? mobile = room.People; mobile is not null; mobile = mobile.NextInRoom)
        {
            if (!mobile.IsNpc
                || (!Has(mobile, MobProgTrigger.Greet) && !Has(mobile, MobProgTrigger.Grall)))
            {
                continue;
            }

            if (Has(mobile, MobProgTrigger.Greet)
                && mobile.Position == mobile.DefaultPosition
                && Visibility.CanSee(mobile, traveller, context.World))
            {
                Percent(context, mobile, traveller, null, null, MobProgTrigger.Greet);
                continue;
            }

            if (Has(mobile, MobProgTrigger.Grall))
            {
                Percent(context, mobile, traveller, null, null, MobProgTrigger.Grall);
            }
        }
    }

    /// <summary>Fires the hit point percentage trigger, the <c>mp_hprct_trigger</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="mobile">Wounded mobile.</param>
    /// <param name="attacker">Its opponent.</param>
    public static void HitPercent(in CommandContext context, Character mobile, Character attacker)
    {
        int percent = (mobile.Vitals.Hit * 100) / Math.Max(1, (int)mobile.Vitals.MaxHit);

        foreach (MobProgBinding binding in Bindings(mobile))
        {
            if (binding.Trigger == MobProgTrigger.Hpcnt
                && percent < (int)MobProgRuntime.ParseNumber(binding.Phrase))
            {
                Run(context, mobile, binding, attacker, null, null, null, "");
                return;
            }
        }
    }

    /// <summary>
    /// Runs the arrival triggers a step or a portal owes, the tail of <c>move_char</c> and
    /// <c>do_enter</c>.
    /// </summary>
    /// <param name="context">Command context of the mover.</param>
    /// <param name="mover">Character who arrived.</param>
    /// <remarks>
    /// A mobile moving on its own fires its own <c>entry</c> trigger; a player arriving lets every
    /// mobile in the room greet them. Both run after the followers have been brought through,
    /// which is the order the source comments on.
    /// </remarks>
    public static void Arrival(in CommandContext context, Character mover)
    {
        if (mover.IsNpc)
        {
            if (Has(mover, MobProgTrigger.Entry))
            {
                Percent(context, mover, null, null, null, MobProgTrigger.Entry);
            }

            return;
        }

        Greet(context, mover);
    }

    /// <summary>The bindings a mobile's prototype carries, in the order the loader left them.</summary>
    private static IReadOnlyList<MobProgBinding> Bindings(Character mobile) =>
        mobile.Prototype?.MobProgs ?? [];

    /// <summary>Runs one binding's program, the <c>program_flow</c> call every trigger makes.</summary>
    private static bool Run(
        in CommandContext context,
        Character mobile,
        MobProgBinding binding,
        Character? victim,
        Character? second,
        GameObject? primary,
        GameObject? secondary,
        string argument)
    {
        Func<int, Action<ProgContext>?>? programs = context.World.Programs;

        if (programs?.Invoke(binding.Vnum) is not Action<ProgContext> program)
        {
            return false;
        }

        MobProgRuntime runtime = new(context.For(mobile)) { Programs = programs };

        try
        {
            program(new ProgContext
            {
                Character = mobile,
                Victim = victim,
                SecondaryCharacter = second,
                Room = mobile.InRoom,
                Argument = argument,
                PrimaryObject = primary,
                SecondaryObject = secondary,
                Generator = context.Generator,
                Runtime = runtime,
            });
        }
        catch (Exception exception)
        {
            // A compiled program can fault on its own logic, and a fault here would otherwise
            // reach the pulse loop. The trigger is spent and the world keeps running; the host
            // turns the report into one log line.
            context.World.ReportError(
                "MobProg " + binding.Vnum.ToString(CultureInfo.InvariantCulture)
                    + " on " + mobile.Name + " failed.",
                exception);
        }

        return true;
    }
}
