using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.MobCmds;
using RotMud.Commands.MobProg;
using RotMud.Core.Domain;

namespace RotMud.Commands.Verbs;

/// <summary>
/// Who receives an <c>act()</c> message.
/// </summary>
public enum ActTarget
{
    /// <summary><c>TO_CHAR</c>: the actor only.</summary>
    ToChar = 0,

    /// <summary><c>TO_ROOM</c>: every other occupant who can see the actor.</summary>
    ToRoom = 1,

    /// <summary><c>TO_VICT</c>: the victim only.</summary>
    ToVictim = 2,

    /// <summary><c>TO_NOTVICT</c>: every other occupant except the victim.</summary>
    ToNotVictim = 3,

    /// <summary>
    /// <c>TO_ALL</c>: every occupant, the actor and the victim included.
    /// </summary>
    /// <remarks>
    /// The source's <c>act_new</c> skips recipients by comparing the target against the four
    /// narrower values, so <c>TO_ALL</c> matches none of the skip tests and reaches the whole
    /// room. Several special procedures speak this way, talking to themselves and their mark
    /// in the same breath.
    /// </remarks>
    ToAll = 4,
}

/// <summary>
/// The <c>act()</c> message engine: expands the <c>$</c> mini-language once per
/// recipient, so names and pronouns read correctly from every point of view.
/// </summary>
/// <remarks>
/// <para>
/// Ported from <c>act_new</c> (<c>comm.c:3108</c>) and its <c>act</c> wrapper at
/// <c>comm.c:3102</c>, which passes <c>POS_RESTING</c> as the minimum position:
/// an occupant asleep or worse sees nothing aimed at the room. Only the room
/// targets apply that filter, matching the C switch.
/// </para>
/// <para>
/// Supported tokens: <c>$n</c> and <c>$N</c> (names of the actor and the
/// victim), <c>$e</c>/<c>$E</c> (he, she, it), <c>$m</c>/<c>$M</c> (him, her,
/// it), <c>$s</c>/<c>$S</c> (his, her, its), and <c>$$</c> for a literal dollar
/// sign. An unrecognised token emits <c>" &lt;@@@&gt; "</c> exactly as the C
/// code does, so a malformed area string is visible instead of swallowed.
/// </para>
/// <para>
/// Three port choices. Messages are written as they are scanned instead of being
/// concatenated into a buffer first, which keeps the hot path allocation free.
/// <c>$t</c>, <c>$T</c>, and <c>$d</c> all read the sentence the caller passes in, because
/// the C keeps every one of them in the same argument slot and the token decides how it is
/// read: <c>$d</c> is the keyword of the door a verb is acting on. Recipients who cannot see
/// the actor are skipped rather than shown as "someone".
/// </para>
/// </remarks>
public static class Act
{
    private static readonly string[] HeShe = ["it", "he", "she"];
    private static readonly string[] HimHer = ["it", "him", "her"];
    private static readonly string[] HisHer = ["its", "his", "her"];

    // One staged message per recipient; anything longer flushes in pieces.
    private const int ActBufferLength = 1024;

    /// <summary>Expands an <c>act()</c> format for every recipient the target selects.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="format">Format with ROT brace colour tokens and <c>$</c> substitutions.</param>
    /// <param name="target">Who receives the message.</param>
    /// <param name="victim">
    /// Second party: the character for <c>$N</c>, and the object for <c>$P</c> when the
    /// source passed a container or the thing being touched.
    /// </param>
    /// <param name="obj">Primary object, used for <c>$p</c>.</param>
    /// <param name="victimObject">Second object, used for <c>$P</c>.</param>
    /// <param name="text">
    /// The spoken line, used for <c>$t</c> and <c>$T</c>. The source keeps it in the same
    /// slot as a character and the token decides how it is read; the port names it so a
    /// channel can pass both a victim and a sentence.
    /// </param>
    public static void Write(
        in CommandContext context,
        ReadOnlySpan<char> format,
        ActTarget target,
        Character? victim = null,
        GameObject? obj = null,
        GameObject? victimObject = null,
        ReadOnlySpan<char> text = default)
    {
        Character actor = context.Character;

        switch (target)
        {
            case ActTarget.ToChar:
                WriteFormatted(context, actor, format, actor, victim, obj, victimObject, text);
                return;

            case ActTarget.ToVictim:
                if (victim is not null && !ReferenceEquals(victim, actor))
                {
                    WriteFormatted(context, victim, format, actor, victim, obj, victimObject, text);
                }

                return;

            case ActTarget.ToAll:
                // The room walk always skips the actor, so TO_ALL writes to them first and
                // then lets the walk reach everybody else, victim included.
                WriteFormatted(context, actor, format, actor, victim, obj, victimObject, text);

                if (actor.InRoom is Room own)
                {
                    WriteToRoom(context, own, format, ActTarget.ToAll, victim, obj, victimObject, text);
                }

                return;

            default:
                break;
        }

        if (actor.InRoom is not Room room)
        {
            return;
        }

        WriteToRoom(context, room, format, target, victim, obj, victimObject, text);
    }

    /// <summary>
    /// Expands an <c>act()</c> format for the occupants of a room that is not the actor's
    /// own, which is what a flee needs: the character has already moved when the departure
    /// line is owed to the room that was left.
    /// </summary>
    /// <param name="context">Command context.</param>
    /// <param name="room">Room whose occupants receive the message.</param>
    /// <param name="format">Format with ROT brace colour tokens and <c>$</c> substitutions.</param>
    /// <param name="target">Who in the room receives it.</param>
    /// <param name="victim">Second party, as for <see cref="Write"/>.</param>
    /// <param name="obj">Primary object, as for <see cref="Write"/>.</param>
    /// <param name="victimObject">Second object, as for <see cref="Write"/>.</param>
    /// <param name="text">Spoken line, as for <see cref="Write"/>.</param>
    public static void WriteToRoom(
        in CommandContext context,
        Room room,
        ReadOnlySpan<char> format,
        ActTarget target,
        Character? victim = null,
        GameObject? obj = null,
        GameObject? victimObject = null,
        ReadOnlySpan<char> text = default)
    {
        ArgumentNullException.ThrowIfNull(room);

        Character actor = context.Character;

        for (Character? other = room.People; other is not null; other = other.NextInRoom)
        {
            if (ReferenceEquals(other, actor) || other.Position < Positions.Resting)
            {
                continue;
            }

            if (target == ActTarget.ToNotVictim && ReferenceEquals(other, victim))
            {
                continue;
            }

            if (!Visibility.CanSee(other, actor, context.World))
            {
                continue;
            }

            WriteFormatted(context, other, format, actor, victim, obj, victimObject, text);
        }
    }

    private static void WriteFormatted(
        in CommandContext context,
        Character recipient,
        ReadOnlySpan<char> format,
        Character actor,
        Character? victim,
        GameObject? obj,
        GameObject? victimObject,
        ReadOnlySpan<char> text)
    {
        // An empty format is the port's stand-in for a NULL message: the source
        // wrote '$' and the C code had nothing to send, not a blank line.
        if (format.IsEmpty)
        {
            return;
        }

        Span<char> buffer = stackalloc char[ActBufferLength];
        int length = 0;
        int literalStart = 0;
        bool capitalized = false;

        for (int index = 0; index < format.Length; index++)
        {
            if (format[index] != '$')
            {
                continue;
            }

            int next = index + 1;

            if (next == format.Length)
            {
                // A trailing '$' is literal text, as it is in the C scan.
                break;
            }

            length = Append(context, recipient, ref capitalized, format[literalStart..index], buffer, length);

            switch (format[next])
            {
                case '$':
                    length = Append(context, recipient, ref capitalized, "$", buffer, length);
                    break;

                case 'n':
                    length = Append(context, recipient, ref capitalized, SendToCharacter.Pers(actor), buffer, length);
                    break;

                case 'N':
                    if (victim is not null)
                    {
                        length = Append(context, recipient, ref capitalized, SendToCharacter.Pers(victim), buffer, length);
                    }

                    break;

                case 'e':
                    length = Append(context, recipient, ref capitalized, Pronoun(HeShe, actor.Sex), buffer, length);
                    break;

                case 'E':
                    length = Append(context, recipient, ref capitalized, Pronoun(HeShe, victim?.Sex ?? 0), buffer, length);
                    break;

                case 'm':
                    length = Append(context, recipient, ref capitalized, Pronoun(HimHer, actor.Sex), buffer, length);
                    break;

                case 'M':
                    length = Append(context, recipient, ref capitalized, Pronoun(HimHer, victim?.Sex ?? 0), buffer, length);
                    break;

                case 's':
                    length = Append(context, recipient, ref capitalized, Pronoun(HisHer, actor.Sex), buffer, length);
                    break;

                case 'S':
                    length = Append(context, recipient, ref capitalized, Pronoun(HisHer, victim?.Sex ?? 0), buffer, length);
                    break;

                case 't':
                case 'T':
                case 'd':
                    length = Append(context, recipient, ref capitalized, text, buffer, length);
                    break;

                case 'p':
                    length = Append(context, recipient, ref capitalized, ObjectDescription(obj, recipient, actor), buffer, length);
                    break;

                case 'P':
                    length = Append(
                        context,
                        recipient,
                        ref capitalized,
                        ObjectDescription(victimObject, recipient, actor),
                        buffer,
                        length);
                    break;

                case 'G':
                    // The deity a room's refusal is attributed to, which depends on the
                    // speaker's alignment rather than on who is reading.
                    length = Append(context, recipient, ref capitalized, actor.Alignment < 0 ? "Belan" : "Thoth", buffer, length);
                    break;

                default:
                    length = Append(context, recipient, ref capitalized, " <@@@> ", buffer, length);
                    break;
            }

            index = next;
            literalStart = next + 1;
        }

        length = Append(context, recipient, ref capitalized, format[literalStart..], buffer, length);

        // act_new terminates every message itself, so callers pass the bare
        // sentence and never add a line break of their own.
        length = Append(context, recipient, ref capitalized, "\n\r", buffer, length);

        if (length > 0)
        {
            // A mobile has no descriptor, so the source's write_to_buffer branch is skipped and
            // the line goes to the act trigger instead, unless something has cleared the switch.
            if (recipient.IsNpc && MobTriggerGuard.Enabled(context.World))
            {
                Triggers.ActLine(context, recipient, actor, victim, obj, victimObject, buffer[..length]);
            }

            context.Sink.Send(recipient, buffer[..length]);
        }
    }

    /// <summary>
    /// Appends one piece to the recipient's staged message, flushing when the
    /// stack buffer fills so a long social never forces a heap allocation.
    /// </summary>
    private static int Append(
        in CommandContext context,
        Character recipient,
        ref bool capitalized,
        ReadOnlySpan<char> text,
        Span<char> buffer,
        int length)
    {
        if (!capitalized && !text.IsEmpty)
        {
            // act_new uppercases the first byte of the expanded buffer, so a message that
            // starts with $p reads like a sentence. A leading colour token is left alone
            // because it is not a letter.
            buffer[length++] = char.ToUpperInvariant(text[0]);
            text = text[1..];
            capitalized = true;
        }

        if (text.IsEmpty)
        {
            return length;
        }

        if (length + text.Length > buffer.Length)
        {
            context.Sink.Send(recipient, buffer[..length]);
            length = 0;

            if (text.Length > buffer.Length)
            {
                context.Sink.Send(recipient, text);
                return 0;
            }
        }

        text.CopyTo(buffer[length..]);

        return length + text.Length;
    }

    /// <summary>
    /// How an object is named to a recipient, the <c>$p</c> and <c>$P</c> form of
    /// <c>act_new</c>: the short description, or "something" when the recipient cannot see
    /// it.
    /// </summary>
    /// <param name="obj">Object to describe.</param>
    /// <param name="recipient">Character about to read the sentence.</param>
    /// <param name="actor">Character acting, who is always considered able to see it.</param>
    /// <returns>The description.</returns>
    private static ReadOnlySpan<char> ObjectDescription(GameObject? obj, Character recipient, Character actor)
    {
        if (obj is null)
        {
            return "";
        }

        // The actor is always treated as able to see what they are holding or touching.
        if (!ReferenceEquals(recipient, actor) && !Visibility.CanSeeObject(recipient, obj))
        {
            return "something";
        }

        return obj.ShortDescription;
    }

    private static ReadOnlySpan<char> Pronoun(string[] table, int sex) =>
        (uint)sex < (uint)table.Length ? table[sex] : table[0];
}
