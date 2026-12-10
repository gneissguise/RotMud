// Ported from RoT 1.4 (rot14-src/src/mob_cmds.c, the do_mp* statement bodies).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Combat;
using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.Spells;
using RotMud.Commands.Verbs;
using RotMud.Core.Combat;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.MobCmds;

/// <summary>
/// The <c>mob_interpret</c> statements: everything a MobProg may do that an ordinary command may
/// not, plus the two staff inspectors.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// Each body keeps the source's refusal order and its silence: most of these answer nothing at
/// all when the argument is wrong, because a MobProg author is expected to have checked first.
/// The malformed cases the C logs as a bug stay silent here, since the port has no bug file on
/// the pulse thread and a builder never sees the line either way.
/// </para>
/// <para>
/// <c>mob call</c> is the one statement that needs more than the command context: it re-enters
/// the program engine, which lives in <c>RotMud.Scripting</c> behind the runtime the host built.
/// It is therefore the only statement that takes the runtime, and a builder who types
/// <c>mob call</c> from the command line reaches the source's invalid-program branch and does
/// nothing.
/// </para>
/// </remarks>
public static partial class MobStatements
{
    /// <summary>
    /// Lists a mobile's MobProg triggers, the <c>do_mpstat</c> port.
    /// </summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Mobile name.</param>
    public static void Stat(in CommandContext context, ReadOnlySpan<char> argument)
    {
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out _);

        if (name.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Mpstat whom?");
            return;
        }

        if (WorldSearch.FindCharacter(context, name) is not Character victim)
        {
            SendToCharacter.WriteLine(context, "No such creature.");
            return;
        }

        if (!victim.IsNpc)
        {
            SendToCharacter.WriteLine(context, "That is not a mobile.");
            return;
        }

        MobileData? prototype = victim.Prototype;

        SendToCharacter.WriteLine(
            context,
            $"Mobile #{prototype?.Vnum ?? 0,-6} [{victim.ShortDescription}]");

        SendToCharacter.WriteLine(
            context,
            $"Delay   {victim.ProgDelay,-6} [{victim.ProgTarget?.Name ?? "No target"}]");

        if (prototype is null || prototype.MobProgs.Count == 0)
        {
            SendToCharacter.WriteLine(context, "[No programs set]");
            return;
        }

        int index = 0;

        foreach (MobProgBinding binding in prototype.MobProgs)
        {
            string trigger = MobProgTriggers.NameOf(binding.Trigger).ToString().ToUpperInvariant();

            SendToCharacter.WriteLine(
                context,
                $"[{++index,2}] Trigger [{trigger,-8}] Program [{binding.Vnum,4}] Phrase [{binding.Phrase}]");
        }
    }

    /// <summary>Prints a program's source, the <c>do_mpdump</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Program vnum.</param>
    public static void Dump(in CommandContext context, ReadOnlySpan<char> argument)
    {
        ReadOnlySpan<char> word = ArgumentReader.Word(argument, out _);

        if (FindProgram(context.World, (int)MobProgRuntime.ParseNumber(word)) is not MobProgData program)
        {
            SendToCharacter.WriteLine(context, "No such MOBprogram.");
            return;
        }

        SendToCharacter.Write(context, program.Source);

        if (!program.Source.EndsWith('\n'))
        {
            SendToCharacter.WriteLine(context, "");
        }
    }

    /// <summary>Finds a program by vnum anywhere in the world, the <c>get_mprog_index</c> port.</summary>
    /// <param name="world">Live world.</param>
    /// <param name="vnum">Program vnum.</param>
    /// <returns>The record, or null.</returns>
    public static MobProgData? FindProgram(MudWorld world, int vnum)
    {
        ArgumentNullException.ThrowIfNull(world);

        foreach (Area area in world.Areas)
        {
            foreach (MobProgData program in area.MobProgs)
            {
                if (program.Vnum == vnum)
                {
                    return program;
                }
            }
        }

        return null;
    }

    /// <summary>The <c>get_char_room</c> the statements use, which needs no count prefix.</summary>
    private static Character? Target(in CommandContext context, ReadOnlySpan<char> name) =>
        name.IsEmpty ? null : RoomSearch.FindCharacter(context, context.Character.InRoom, name);

    /// <summary>The <c>find_location</c> the statements share.</summary>
    private static Room? Location(in CommandContext context, ReadOnlySpan<char> word) =>
        word.IsEmpty ? null : ImmortalTravelCommands.FindLocation(context, word);

    /// <summary>Whether a character is still in the world, the <c>char_list</c> walk in <c>mpat</c>.</summary>
    private static bool InWorld(MudWorld world, Character character)
    {
        foreach (Character candidate in world.Characters)
        {
            if (ReferenceEquals(candidate, character))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>A fight engine over this context's world, sink, and generator.</summary>
    private static Fight Fight(in CommandContext context) =>
        new(context.World, context.Sink, context.Generator);
}
