using System.Globalization;
using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The <c>do_look</c> port from <c>act_info.c:1219</c>.
/// </summary>
/// <remarks>
/// <para>
/// Covered: the position and blindness guards, the pitch-black branch, the
/// <c>auto</c> room description with the immortal room-vnum tag, the automatic
/// exit line, room contents, and the characters standing in the room, plus
/// <c>look &lt;direction&gt;</c>, <c>look &lt;character&gt;</c>, and
/// <c>look &lt;object&gt;</c> including the extra descriptions a keyword selects.
/// </para>
/// <para>
/// Deferred: the <c>look in &lt;container&gt;</c> item bodies, equipment lists and peek in
/// <c>show_char_to_char_1</c>, and the status affixes that <c>show_char_to_char_0</c>
/// prepends.
/// </para>
/// </remarks>
public static class LookCommand
{
    /// <summary>
    /// The line the drifting chain adds to whichever room it is hanging over, from
    /// <c>act_info.c:1285</c>.
    /// </summary>
    private const string ChainLine =
        "A huge black iron chain as thick as a tree trunk is drifting above the ground\n\rhere.\n\r";

    /// <summary>Runs <c>look</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Everything after the command word.</param>
    public static void Execute(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character character = context.Character;

        if (character.InRoom is not Room room)
        {
            return;
        }

        if (character.Position < Positions.Sleeping)
        {
            SendToCharacter.WriteLine(context, "You can't see anything but stars!");
            return;
        }

        if (character.Position == Positions.Sleeping)
        {
            SendToCharacter.WriteLine(context, "You can't see anything, you're sleeping!");
            return;
        }

        if (!CheckBlind(context))
        {
            return;
        }

        bool holylight = HasPlayerFlag(character, PlayerFlags.HolyLight);

        if (!holylight && Visibility.RoomIsDark(room, context.World))
        {
            SendToCharacter.WriteLine(context, "It is pitch black ... ");
            ShowCharacters(context, room);
            return;
        }

        ReadOnlySpan<char> first = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);
        ReadOnlySpan<char> second = ArgumentReader.Word(rest, out _);
        int number = ArgumentReader.NumberArgument(first, out ReadOnlySpan<char> name);

        if (first.IsEmpty || first.Equals("auto", StringComparison.OrdinalIgnoreCase))
        {
            DescribeRoom(context, room, bare: first.IsEmpty, holylight);
            return;
        }

        if (first.Equals("i", StringComparison.OrdinalIgnoreCase)
            || first.Equals("on", StringComparison.OrdinalIgnoreCase))
        {
            SendToCharacter.WriteLine(
                context,
                second.IsEmpty ? "Look in what?" : "You do not see that here.");
            return;
        }

        if (first.Equals("in", StringComparison.OrdinalIgnoreCase))
        {
            ShowContainer(context, character, second);
            return;
        }

        Character? victim = RoomSearch.FindCharacter(context, room, first);
        if (victim is not null)
        {
            ShowCharacter(context, victim, holylight);
            return;
        }

        int count = 0;
        if (ShowObject(context, character.Carrying, name, number, ref count))
        {
            return;
        }

        if (ShowObject(context, room.Contents, name, number, ref count))
        {
            return;
        }

        if (ShowExtraDescription(context, room.Prototype.ExtraDescriptions, name, number, ref count))
        {
            return;
        }

        if (count > 0 && count != number)
        {
            WriteOnlySeeMessage(context, name, count);
            return;
        }

        int door = DirectionOf(first);

        if (door < 0)
        {
            SendToCharacter.WriteLine(context, "You do not see that here.");
            return;
        }

        if (character.Alignment < 0
            && door + 6 < room.Exits.Length
            && room.Exits[door + 6] is not null)
        {
            door += 6;
        }

        Exit? way = room.Exits[door];

        if (way is null)
        {
            SendToCharacter.WriteLine(context, "Nothing special there.");
            return;
        }

        if (way.Prototype.Description.Length > 0)
        {
            SendToCharacter.Write(context, way.Prototype.Description);
        }
        else
        {
            SendToCharacter.WriteLine(context, "Nothing special there.");
        }

        string keywords = way.Prototype.Keywords;

        if (keywords.Length > 0 && keywords[0] != ' ')
        {
            SendToCharacter.Write(context, "The ");
            SendToCharacter.Write(context, keywords);

            if ((way.Flags & ExitFlags.Closed) != 0)
            {
                SendToCharacter.WriteLine(context, " is closed.");
            }
            else if ((way.Flags & ExitFlags.IsDoor) != 0)
            {
                SendToCharacter.WriteLine(context, " is open.");
            }
        }
    }

    /// <summary>
    /// Maps a typed direction to its slot, using exact matches as
    /// <c>do_look</c> does rather than prefixes.
    /// </summary>
    private static int DirectionOf(ReadOnlySpan<char> word)
    {
        if (IsDirection(word, "n", "north"))
        {
            return 0;
        }

        if (IsDirection(word, "e", "east"))
        {
            return 1;
        }

        if (IsDirection(word, "s", "south"))
        {
            return 2;
        }

        if (IsDirection(word, "w", "west"))
        {
            return 3;
        }

        if (IsDirection(word, "u", "up"))
        {
            return 4;
        }

        return IsDirection(word, "d", "down") ? 5 : -1;
    }

    private static bool IsDirection(ReadOnlySpan<char> word, string shortName, string longName) =>
        word.Equals(shortName, StringComparison.OrdinalIgnoreCase)
        || word.Equals(longName, StringComparison.OrdinalIgnoreCase);

    /// <summary>The <c>check_blind</c> port from <c>act_info.c:696</c>.</summary>
    internal static bool CheckBlind(in CommandContext context)
    {
        Character character = context.Character;

        if (!character.IsNpc && HasPlayerFlag(character, PlayerFlags.HolyLight))
        {
            return true;
        }

        if ((character.AffectedBy & AffectedBy.Blind) != 0)
        {
            SendToCharacter.WriteLine(context, "You can't see a thing!");
            return false;
        }

        return true;
    }

    /// <summary>Writes the room name, description, exits, contents, and occupants.</summary>
    private static void DescribeRoom(in CommandContext context, Room room, bool bare, bool holylight)
    {
        Character character = context.Character;

        SendToCharacter.Write(context, "{e");
        SendToCharacter.Write(context, room.Name);
        SendToCharacter.Write(context, "{x");

        if (Visibility.IsImmortal(character) && holylight)
        {
            Span<char> buffer = stackalloc char[24];
            int written = 0;
            buffer[written++] = ' ';
            buffer[written++] = '[';
            "Room ".AsSpan().CopyTo(buffer[written..]);
            written += 5;
            room.Vnum.TryFormat(buffer[written..], out int digits, default, CultureInfo.InvariantCulture);
            written += digits;
            buffer[written++] = ']';
            SendToCharacter.Write(context, buffer[..written]);
        }

        SendToCharacter.WriteBreak(context);

        if (bare || (!character.IsNpc && (character.Comm & CommFlags.Brief) == 0))
        {
            SendToCharacter.Write(context, "  ");
            SendToCharacter.Write(context, room.Prototype.Description);

            // The drifting chain writes its own line on top of whatever room it is hanging over.
            if (context.World.ChainRoom == room.Vnum)
            {
                SendToCharacter.Write(context, ChainLine);
            }
        }

        if (!character.IsNpc && HasPlayerFlag(character, PlayerFlags.AutoExit))
        {
            RoomInfoCommands.Exits(context, "auto");
        }

        ShowObjects(context, room.Contents);
        ShowCharacters(context, room);
    }

    /// <summary>Lists visible objects, one short description per line.</summary>
    private static void ShowObjects(in CommandContext context, GameObject? list)
    {
        for (GameObject? item = list; item is not null; item = item.NextContent)
        {
            if (Visibility.CanSeeObject(context.Character, item, context.World))
            {
                SendToCharacter.WriteLine(context, item.ShortDescription);
            }
        }
    }

    /// <summary>
    /// The <c>look in &lt;container&gt;</c> branch of <c>do_look</c>: list what a container
    /// holds, refusing a shut lid and anything that is not a container.
    /// </summary>
    /// <param name="context">Command context.</param>
    /// <param name="character">Character looking.</param>
    /// <param name="name">Container keyword.</param>
    private static void ShowContainer(in CommandContext context, Character character, ReadOnlySpan<char> name)
    {
        if (name.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Look in what?");
            return;
        }

        GameObject? container = ObjectSearch.FindHere(character, name);

        if (container is null)
        {
            SendToCharacter.WriteLine(context, "You do not see that here.");
            return;
        }

        if (!ItemTypes.IsContainer(container.Prototype.ItemType))
        {
            SendToCharacter.WriteLine(context, "That's not a container.");
            return;
        }

        if (ObjectSearch.IsClosed(container))
        {
            SendToCharacter.WriteLine(context, "The " + container.Keywords + " is closed.");
            return;
        }

        ObjectList.Write(context, container.Contains);
    }

    private static bool ShowObject(
        in CommandContext context,
        GameObject? list,
        ReadOnlySpan<char> name,
        int number,
        ref int count)
    {
        for (GameObject? item = list; item is not null; item = item.NextContent)
        {
            if (!Visibility.CanSeeObject(context.Character, item, context.World))
            {
                continue;
            }

            // do_look tests the instance's extra descriptions, then the prototype's, and only
            // then the object's own keywords. A hit on either description consumes the object,
            // so its description is never printed for the same word.
            if (ShowExtraDescription(context, item.ExtraDescriptions, name, number, ref count)
                || ShowExtraDescription(context, item.Prototype.ExtraDescriptions, name, number, ref count))
            {
                return true;
            }

            if (!KeywordResolver.IsName(name, item.Keywords))
            {
                continue;
            }

            if (++count == number)
            {
                SendToCharacter.Write(context, item.Description);
                SendToCharacter.WriteBreak(context);
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Writes the extra description a keyword selects, the <c>get_extra_descr</c> half of
    /// <c>do_look</c>.
    /// </summary>
    /// <param name="context">Command context.</param>
    /// <param name="extras">Descriptions to search.</param>
    /// <param name="name">Keyword typed by the player.</param>
    /// <param name="number">Occurrence asked for.</param>
    /// <param name="count">Running total of matches.</param>
    /// <returns>Whether the requested occurrence was printed.</returns>
    private static bool ShowExtraDescription(
        in CommandContext context,
        List<ExtraDescription> extras,
        ReadOnlySpan<char> name,
        int number,
        ref int count)
    {
        foreach (ExtraDescription extra in extras)
        {
            if (!KeywordResolver.IsName(name, extra.Keywords))
            {
                continue;
            }

            if (++count == number)
            {
                SendToCharacter.Write(context, extra.Description);
                return true;
            }

            return false;
        }

        return false;
    }

    /// <summary>Writes the <c>You only see ...</c> message for an ambiguous object match.</summary>
    private static void WriteOnlySeeMessage(in CommandContext context, ReadOnlySpan<char> name, int count)
    {
        if (count == 1)
        {
            SendToCharacter.Write(context, "You only see one ");
            SendToCharacter.Write(context, name);
            SendToCharacter.WriteLine(context, " here.");
            return;
        }

        Span<char> buffer = stackalloc char[12];
        count.TryFormat(buffer, out int written, default, CultureInfo.InvariantCulture);
        SendToCharacter.Write(context, "You only see ");
        SendToCharacter.Write(context, buffer[..written]);
        SendToCharacter.WriteLine(context, " of those here.");
    }

    /// <summary>The <c>show_char_to_char</c> port: occupants of the room, minus the viewer.</summary>
    private static void ShowCharacters(in CommandContext context, Room room)
    {
        Character character = context.Character;
        int trust = TrustResolver.Resolve(character);

        for (Character? other = room.People; other is not null; other = other.NextInRoom)
        {
            if (ReferenceEquals(other, character) || trust < other.InvisLevel)
            {
                continue;
            }

            if (Visibility.CanSee(character, other, context.World))
            {
                WriteCharacterLine(context, other);
            }
        }
    }

    /// <summary>
    /// One occupant line, following <c>show_char_to_char_0</c>
    /// (<c>act_info.c:293</c>). Status affixes are not ported yet.
    /// </summary>
    private static void WriteCharacterLine(in CommandContext context, Character victim)
    {
        if (victim.Prototype is not null
            && victim.Position == victim.Prototype.StartPosition
            && victim.LongDescription.Length > 0)
        {
            SendToCharacter.Write(context, victim.LongDescription);
            return;
        }

        WritePersonName(context, victim);

        switch (victim.Position)
        {
            case Positions.Dead:
                SendToCharacter.WriteLine(context, " is DEAD!!");
                break;
            case Positions.Mortal:
                SendToCharacter.WriteLine(context, " is mortally wounded.");
                break;
            case Positions.Incap:
                SendToCharacter.WriteLine(context, " is incapacitated.");
                break;
            case Positions.Stunned:
                SendToCharacter.WriteLine(context, " is lying here stunned.");
                break;
            case Positions.Sleeping:
                SendToCharacter.WriteLine(context, " is sleeping here.");
                break;
            case Positions.Resting:
                SendToCharacter.WriteLine(context, " is resting here.");
                break;
            case Positions.Sitting:
                SendToCharacter.WriteLine(context, " is sitting here.");
                break;
            case Positions.Fighting:
                WriteFightingLine(context, victim);
                break;
            default:
                SendToCharacter.WriteLine(context, " is here.");
                break;
        }
    }

    private static void WriteFightingLine(in CommandContext context, Character victim)
    {
        Character character = context.Character;
        Character? opponent = victim.Fighting;

        SendToCharacter.Write(context, " is here, fighting ");

        if (opponent is null)
        {
            SendToCharacter.WriteLine(context, "thin air??");
        }
        else if (ReferenceEquals(opponent, character))
        {
            SendToCharacter.WriteLine(context, "YOU!");
        }
        else if (ReferenceEquals(victim.InRoom, opponent.InRoom))
        {
            SendToCharacter.Write(context, SendToCharacter.Pers(opponent));
            SendToCharacter.WriteLine(context, ".");
        }
        else
        {
            SendToCharacter.WriteLine(context, "someone who left??");
        }
    }

    /// <summary>
    /// The <c>show_char_to_char_1</c> subset: description or the stock sentence,
    /// then the condition line.
    /// </summary>
    private static void ShowCharacter(in CommandContext context, Character victim, bool holylight)
    {
        if (ReferenceEquals(victim, context.Character))
        {
            if (victim.InRoom is Room own)
            {
                DescribeRoom(context, own, bare: true, holylight);
            }

            return;
        }

        // The target is told they are being looked at, unless the looker is a ghost they cannot
        // perceive. The self case above returns first, so the source's "looks at $mself" arm
        // belongs to the bare look, not here.
        Character looker = context.Character;

        if (Visibility.CanSee(victim, looker, context.World)
            && TrustResolver.Resolve(victim) >= looker.GhostLevel)
        {
            Act.Write(context.For(victim), "$n looks at you.", ActTarget.ToChar);
            Act.Write(context, "$n looks at $N.", ActTarget.ToNotVictim, victim);
        }

        if (victim.Description.Length > 0)
        {
            SendToCharacter.Write(context, "{C");
            SendToCharacter.Write(context, victim.Description);
            SendToCharacter.Write(context, "{x");
        }
        else
        {
            SendToCharacter.Write(context, "{CYou see nothing special about ");
            SendToCharacter.Write(context, victim.Name);
            SendToCharacter.WriteLine(context, "{x");
        }

        WritePersonName(context, victim);

        int maxHit = victim.Vitals.MaxHit;
        int percent = maxHit > 0 ? (100 * victim.Vitals.Hit) / maxHit : -1;

        if (percent >= 100)
        {
            SendToCharacter.WriteLine(context, " {fis in excellent condition.{x");
        }
        else if (percent >= 90)
        {
            SendToCharacter.WriteLine(context, " {fhas a few scratches.{x");
        }
        else if (percent >= 75)
        {
            SendToCharacter.WriteLine(context, " {fhas some small wounds and bruises.{x");
        }
        else if (percent >= 50)
        {
            SendToCharacter.WriteLine(context, " {fhas quite a few wounds.{x");
        }
        else if (percent >= 30)
        {
            SendToCharacter.WriteLine(context, " {fhas some big nasty wounds and scratches.{x");
        }
        else if (percent >= 15)
        {
            SendToCharacter.WriteLine(context, " {flooks pretty hurt.{x");
        }
        else if (percent >= 0)
        {
            SendToCharacter.WriteLine(context, " {fis in awful condition.{x");
        }
        else
        {
            SendToCharacter.WriteLine(context, " {fis bleeding to death.{x");
        }
    }

    /// <summary>Writes <c>PERS</c> with its first character upper-cased, as the C code does.</summary>
    private static void WritePersonName(in CommandContext context, Character target)
    {
        string name = SendToCharacter.Pers(target);

        if (name.Length == 0)
        {
            return;
        }

        Span<char> first = stackalloc char[1];
        first[0] = name[0] is >= 'a' and <= 'z' ? (char)(name[0] - 32) : name[0];
        SendToCharacter.Write(context, first);
        SendToCharacter.Write(context, name.AsSpan(1));
    }

    /// <summary>The <c>get_char_room</c> subset: keyword match over visible occupants.</summary>
    private static Character? FindCharacter(in CommandContext context, Room room, ReadOnlySpan<char> name) =>
        RoomSearch.FindCharacter(context, room, name);

    private static bool HasPlayerFlag(Character character, PlayerFlags flag) =>
        ((ulong)character.Act & (ulong)flag) != 0;
}
