using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The <c>do_train</c> port from <c>act_move.c:1819</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// Needs a mob carrying <see cref="ActFlags.Train"/> in the room. With no argument it
/// reports the sessions left and lists what can still be raised. A named attribute
/// costs one session, capped by <see cref="Character.GetMaximumTrain"/>; the three
/// vitals each add ten to both the maximum and the current value.
/// </para>
/// <para>
/// Compared with the source, the stat name has to match exactly, which is what
/// <c>str_cmp</c> does, so <c>tra s</c> is refused rather than guessed at. The room
/// lines are built directly because the act engine has no <c>$T</c> token yet.
/// </para>
/// </remarks>
public static class TrainCommand
{
    private const string NoTrainerMessage = "You can't do that here.";
    private const string NotEnoughMessage = "You don't have enough training sessions.";

    /// <summary>Runs <c>train</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Attribute or vital name, or empty to list.</param>
    public static void Execute(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character character = context.Character;

        if (character.IsNpc)
        {
            return;
        }

        if (!RoomSearch.HasMobileWithAct(character.InRoom, ActFlags.Train))
        {
            SendToCharacter.WriteLine(context, NoTrainerMessage);
            return;
        }

        ReadOnlySpan<char> word = ArgumentReader.Word(argument, out _);

        if (word.IsEmpty)
        {
            SendToCharacter.WriteLine(
                context,
                "You have " + VerbText.Number(character.Train) + " training sessions.");

            WriteMenu(context, character);
            return;
        }

        if (word.Equals("hp", StringComparison.OrdinalIgnoreCase))
        {
            TrainVital(context, character, VitalKind.Hit, "durability");
            return;
        }

        if (word.Equals("mana", StringComparison.OrdinalIgnoreCase))
        {
            TrainVital(context, character, VitalKind.Mana, "power");
            return;
        }

        if (word.Equals("move", StringComparison.OrdinalIgnoreCase))
        {
            TrainVital(context, character, VitalKind.Move, "endurance");
            return;
        }

        int stat = Stats.Lookup(word);

        if (stat < 0)
        {
            WriteMenu(context, character);
            return;
        }

        // A loaded player always has the full vector. A hand-built character might not,
        // and the C source indexes a fixed array, so there is nothing to port here.
        if ((uint)stat >= (uint)character.PermStats.Length)
        {
            return;
        }

        if (character.PermStats[stat] >= character.GetMaximumTrain(stat))
        {
            SendToCharacter.WriteLine(
                context,
                "Your " + Stats.NameOf(stat).ToString() + " is already at maximum.");
            return;
        }

        if (character.Train < 1)
        {
            SendToCharacter.WriteLine(context, NotEnoughMessage);
            return;
        }

        character.Train--;
        character.PermStats[stat]++;

        SendToCharacter.WriteLine(context, "Your " + Stats.NameOf(stat).ToString() + " increases!");
        Act.Write(context, "$n's " + Stats.NameOf(stat).ToString() + " increases!", ActTarget.ToRoom);
    }

    private static void TrainVital(
        in CommandContext context,
        Character character,
        VitalKind vital,
        string word)
    {
        if (character.Train < 1)
        {
            SendToCharacter.WriteLine(context, NotEnoughMessage);
            return;
        }

        character.Train--;

        // do_train adds ten to perm_hit, max_hit, and hit together. The port keeps no
        // separate permanent pool, so the maximum is the permanent value.
        ref Vitals vitals = ref character.Vitals;

        switch (vital)
        {
            case VitalKind.Hit:
                vitals.MaxHit = (short)Math.Min(vitals.MaxHit + 10, Vitals.MaxValue);
                vitals.Hit += 10;
                break;

            case VitalKind.Mana:
                vitals.MaxMana = (short)Math.Min(vitals.MaxMana + 10, Vitals.MaxValue);
                vitals.Mana += 10;
                break;

            default:
                vitals.MaxMove = (short)Math.Min(vitals.MaxMove + 10, Vitals.MaxValue);
                vitals.Move += 10;
                break;
        }

        vitals.Clamp();

        SendToCharacter.WriteLine(context, "Your " + word + " increases!");
        Act.Write(context, "$n's " + word + " increases!", ActTarget.ToRoom);
    }

    private enum VitalKind
    {
        Hit = 0,
        Mana = 1,
        Move = 2,
    }

    private static void WriteMenu(in CommandContext context, Character character)
    {
        string menu = "You can train:";

        for (int stat = 0; stat < Stats.Count; stat++)
        {
            if ((uint)stat < (uint)character.PermStats.Length
                && character.PermStats[stat] < character.GetMaximumTrain(stat))
            {
                menu += " " + Stats.ShortNameOf(stat).ToString();
            }
        }

        menu += " hp mana move";

        if (menu.EndsWith(':'))
        {
            string pronoun = character.Sex switch
            {
                1 => "hot babe",
                2 => "wild thing",
                _ => "big stud",
            };

            SendToCharacter.WriteLine(context, "You have nothing left to train, you " + pronoun + "!");
            return;
        }

        SendToCharacter.WriteLine(context, menu + ".");
    }
}
