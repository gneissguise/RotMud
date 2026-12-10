using System.Globalization;
using RotMud.Commands.Combat;
using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.Progression;
using RotMud.Core.Combat;
using RotMud.Core.Dice;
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
/// exit line, room contents, and the characters standing in the room with their status
/// affixes, title, and furniture clause, plus
/// <c>look &lt;direction&gt;</c>, <c>look &lt;character&gt;</c>, and
/// <c>look &lt;object&gt;</c> including the extra descriptions a keyword selects.
/// </para>
/// <para>
/// The character view carries the elemental shield lines, the worn-equipment sheet, and the
/// automatic peek an observer with the skill is entitled to.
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

    /// <summary><c>check_improve</c> multiplier the automatic peek uses.</summary>
    private const int PeekImprovementMultiplier = 4;

    /// <summary>
    /// The eyes an unseen occupant shows in the dark, from the tail of <c>show_char_to_char</c>
    /// (<c>act_info.c:627</c>).
    /// </summary>
    private const string EyesLine = "You see {Rglowing red{x eyes watching YOU!";

    /// <summary><c>gsn_peek</c>.</summary>
    private static readonly int GsnPeek = SkillTable.Lookup("peek");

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
            || first.Equals("in", StringComparison.OrdinalIgnoreCase)
            || first.Equals("on", StringComparison.OrdinalIgnoreCase))
        {
            ShowContainer(context, character, second);
            return;
        }

        Character? victim = RoomSearch.FindCharacter(context, room, first, includeSelf: true);
        if (victim is not null)
        {
            ShowCharacter(context, victim);
            return;
        }

        int count = 0;
        if (ShowObject(context, character.Carrying, name, number, ref count, oneCountPerObject: true))
        {
            return;
        }

        if (ShowObject(context, room.Contents, name, number, ref count, oneCountPerObject: false))
        {
            return;
        }

        string? roomExtra = FindExtraDescription(room.Prototype.ExtraDescriptions, name);

        if (roomExtra is not null && ++count == number)
        {
            SendToCharacter.Write(context, roomExtra);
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

    /// <summary>Lists visible objects, one long description per line, the source's room branch.</summary>
    private static void ShowObjects(in CommandContext context, GameObject? list)
    {
        for (GameObject? item = list; item is not null; item = item.NextContent)
        {
            if (!Visibility.CanSeeObject(context.Character, item, context.World))
            {
                continue;
            }

            string text = ObjectList.Format(context.Character, item, shortForm: false);

            if (text.Length > 0)
            {
                SendToCharacter.WriteLine(context, text);
            }
        }
    }

    /// <summary>
    /// The <c>look in &lt;container&gt;</c> branch of <c>do_look</c>: a drink container reports how
    /// full it is, a container lists what it holds, and anything else is refused.
    /// </summary>
    /// <param name="context">Command context.</param>
    /// <param name="character">Character looking.</param>
    /// <param name="name">Container keyword.</param>
    /// <remarks>
    /// Two wordings differ from the source on purpose and are pinned by tests that predate this
    /// branch: its <c>It is closed.</c> is <c>The &lt;keywords&gt; is closed.</c> here, and its
    /// <c>That is not a container.</c> is <c>That's not a container.</c>.
    /// </remarks>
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

        // A drink container is the source's own case, tested ahead of the container kinds
        // because ItemTypes.IsContainer leaves it out: a flask is looked into, not through.
        if (container.ItemType == ItemTypes.DrinkContainer)
        {
            DescribeLiquid(context, container);
            return;
        }

        if (!ItemTypes.IsContainer(container.ItemType))
        {
            SendToCharacter.WriteLine(context, "That's not a container.");
            return;
        }

        if (ObjectSearch.IsClosed(container))
        {
            SendToCharacter.WriteLine(context, "The " + container.Keywords + " is closed.");
            return;
        }

        Act.Write(context, "$p holds:", ActTarget.ToChar, item: container);
        ObjectList.Write(context, container.Contains);
    }

    /// <summary>
    /// How full a drink container is, the <c>ITEM_DRINK_CON</c> case of <c>do_look</c>
    /// (<c>act_info.c:1323</c>).
    /// </summary>
    /// <param name="context">Command context.</param>
    /// <param name="container">Drink container being looked into.</param>
    /// <remarks>
    /// The three labels say "half" while the thresholds are quarters, which is the source's own
    /// arithmetic, and its sentence carries a double space after "with". Both are kept, because
    /// the sentence is what a player reads.
    /// </remarks>
    private static void DescribeLiquid(in CommandContext context, GameObject container)
    {
        int capacity = container.Value[0];
        int held = container.Value[1];

        if (held <= 0)
        {
            SendToCharacter.WriteLine(context, "It is empty.");
            return;
        }

        ReadOnlySpan<char> label = held < capacity / 4
            ? "less than half-"
            : held < 3 * capacity / 4
                ? "about half-"
                : "more than half-";

        SendToCharacter.Write(context, "It's ");
        SendToCharacter.Write(context, label);
        SendToCharacter.Write(context, "filled with  a ");
        SendToCharacter.Write(context, Liquids.ColourOf(container.Value[2]));
        SendToCharacter.WriteLine(context, " liquid.");
    }

    private static bool ShowObject(
        in CommandContext context,
        GameObject? list,
        ReadOnlySpan<char> name,
        int number,
        ref int count,
        bool oneCountPerObject)
    {
        for (GameObject? item = list; item is not null; item = item.NextContent)
        {
            if (!Visibility.CanSeeObject(context.Character, item, context.World))
            {
                continue;
            }

            // do_look checks the instance's extra descriptions, then the prototype's, then the
            // object's own keywords. The carrying loop credits one match per object and moves
            // on; the room loop keeps counting the same object, which is the source's own
            // asymmetry (act_info.c:1358 against act_info.c:1398).
            string? instance = FindExtraDescription(item.ExtraDescriptions, name);

            if (instance is not null)
            {
                if (++count == number)
                {
                    SendToCharacter.Write(context, instance);
                    return true;
                }

                if (oneCountPerObject)
                {
                    continue;
                }
            }

            string? prototype = FindExtraDescription(item.Prototype.ExtraDescriptions, name);

            if (prototype is not null)
            {
                if (++count == number)
                {
                    SendToCharacter.Write(context, prototype);
                    return true;
                }

                if (oneCountPerObject)
                {
                    continue;
                }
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
    /// The first extra description whose keywords match, the <c>get_extra_descr</c> half of
    /// <c>do_look</c>. Only the first match is returned, as the source returns the first record.
    /// </summary>
    /// <param name="extras">Descriptions to search.</param>
    /// <param name="name">Keyword typed by the player.</param>
    /// <returns>The matching description, or <see langword="null"/>.</returns>
    private static string? FindExtraDescription(List<ExtraDescription> extras, ReadOnlySpan<char> name)
    {
        foreach (ExtraDescription extra in extras)
        {
            if (KeywordResolver.IsName(name, extra.Keywords))
            {
                return extra.Description;
            }
        }

        return null;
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
    /// <remarks>
    /// The source's last branch is the only warning a hidden watcher gives in the dark: an
    /// occupant the viewer cannot see still shows a pair of eyes when the room needs a light
    /// source and that occupant can see in the dark.
    /// </remarks>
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
                continue;
            }

            if (Visibility.RoomIsDark(room, context.World)
                && (other.AffectedBy & AffectedBy.Infrared) != 0)
            {
                SendToCharacter.WriteLine(context, EyesLine);
            }
        }
    }

    /// <summary>
    /// One occupant line, following <c>show_char_to_char_0</c> (<c>act_info.c:293</c>):
    /// the status affixes, then either the long description alone or the name, the title, and
    /// the position clause.
    /// </summary>
    private static void WriteCharacterLine(in CommandContext context, Character victim)
    {
        Character viewer = context.Character;
        string status = CharacterAffixes.Status(viewer, victim);

        // A mobile standing where it starts reads through its long description, and the
        // source returns there before the name, the title, and the position clause.
        if (victim.Prototype is not null
            && victim.Position == victim.Prototype.StartPosition
            && victim.LongDescription.Length > 0)
        {
            SendToCharacter.Write(context, status);
            SendToCharacter.Write(context, victim.LongDescription);
            return;
        }

        SendToCharacter.Write(context, status);
        WritePersonName(context, victim);

        // The title belongs to a standing player, and the viewer loses it while they are
        // sitting on something, because the furniture clause needs the room.
        if (!victim.IsNpc
            && (viewer.Comm & CommFlags.Brief) == 0
            && victim.Position == Positions.Standing
            && viewer.On is null)
        {
            SendToCharacter.Write(context, victim.Title);
        }

        WritePositionClause(context, victim);
    }

    private static void WritePositionClause(in CommandContext context, Character victim)
    {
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
                WriteFurnitureClause(context, victim, " is sleeping", " is sleeping here.", FurnitureFlags.SleepAt, FurnitureFlags.SleepOn);
                break;
            case Positions.Resting:
                WriteFurnitureClause(context, victim, " is resting", " is resting here.", FurnitureFlags.RestAt, FurnitureFlags.RestOn);
                break;
            case Positions.Sitting:
                WriteFurnitureClause(context, victim, " is sitting", " is sitting here.", FurnitureFlags.SitAt, FurnitureFlags.SitOn);
                break;
            case Positions.Fighting:
                WriteFightingLine(context, victim);
                break;
            default:
                // A standing character says nothing about standing, which is the source's
                // shorter fallback.
                WriteFurnitureClause(context, victim, " is standing", " is here.", FurnitureFlags.StandAt, FurnitureFlags.StandOn);
                break;
        }
    }

    /// <summary>
    /// The furniture half of a position clause: at, on, or in the piece the victim occupies,
    /// or a bare <c>here</c> when they are on the floor.
    /// </summary>
    private static void WriteFurnitureClause(
        in CommandContext context,
        Character victim,
        string verb,
        string bare,
        int atFlag,
        int onFlag)
    {
        if (victim.On is not GameObject furniture)
        {
            SendToCharacter.WriteLine(context, bare);
            return;
        }

        int flags = furniture.Value[2];
        ReadOnlySpan<char> preposition =
            (flags & atFlag) != 0 ? " at "
            : (flags & onFlag) != 0 ? " on "
            : " in ";

        SendToCharacter.Write(context, verb);
        SendToCharacter.Write(context, preposition);
        SendToCharacter.Write(context, furniture.ShortDescription);
        SendToCharacter.WriteLine(context, ".");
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
    /// The <c>show_char_to_char_1</c> port (<c>act_info.c:487</c>): description or the stock
    /// sentence, the condition line, the elemental shields, the worn sheet, and the automatic
    /// peek.
    /// </summary>
    private static void ShowCharacter(in CommandContext context, Character victim)
    {
        // The target is told they are being looked at, unless the looker is a ghost they cannot
        // perceive. Looking at yourself is the source's own arm: the room sees the self line and
        // the sheet below is your own.
        Character looker = context.Character;

        if (Visibility.CanSee(victim, looker, context.World)
            && TrustResolver.Resolve(victim) >= looker.GhostLevel)
        {
            if (ReferenceEquals(victim, looker))
            {
                Act.Write(context, "$n looks at $mself.", ActTarget.ToRoom);
            }
            else
            {
                Act.Write(context, "$n looks at you.", ActTarget.ToVictim, victim);
                Act.Write(context, "$n looks at $N.", ActTarget.ToNotVictim, victim);
            }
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

        // The source colours the ice shield cyan, fire red, and shock blue, and names the
        // victim before each one.
        if ((victim.ShieldedBy & ShieldFlags.Ice) != 0)
        {
            WritePersonName(context, victim);
            SendToCharacter.WriteLine(context, " is surrounded by an {Cicy{x shield.");
        }

        if ((victim.ShieldedBy & ShieldFlags.Fire) != 0)
        {
            WritePersonName(context, victim);
            SendToCharacter.WriteLine(context, " is surrounded by a {Rfiery{x shield.");
        }

        if ((victim.ShieldedBy & ShieldFlags.Shock) != 0)
        {
            WritePersonName(context, victim);
            SendToCharacter.WriteLine(context, " is surrounded by a {Bcrackling{x shield.");
        }

        WriteWornSheet(context, victim);
        WriteAutomaticPeek(context, victim);
    }

    /// <summary>
    /// The <c>is using:</c> block: one line per worn object in <c>where_order</c>, introduced by
    /// a blank line and a coloured header, and shown only if the viewer can see something.
    /// </summary>
    private static void WriteWornSheet(in CommandContext context, Character victim)
    {
        Character viewer = context.Character;
        bool started = false;

        foreach (int slot in WearSlots.Order)
        {
            if (victim.GetEquipment(slot) is not GameObject item
                || !Visibility.CanSeeObject(viewer, item))
            {
                continue;
            }

            if (!started)
            {
                started = true;
                SendToCharacter.WriteLine(context, "");
                SendToCharacter.Write(context, "{G");
                WritePersonName(context, victim);
                SendToCharacter.WriteLine(context, " is using:{x");
            }

            SendToCharacter.Write(context, WearSlots.NameOf(slot));
            SendToCharacter.WriteLine(context, ObjectList.Format(viewer, item, shortForm: true));
        }
    }

    /// <summary>
    /// The free peek: an observer who set <c>autopeek</c> and makes the skill roll sees the
    /// target's inventory without spending a command. The successful roll trains the skill,
    /// which is the only way this half of <c>peek</c> ever improves.
    /// </summary>
    private static void WriteAutomaticPeek(in CommandContext context, Character victim)
    {
        Character viewer = context.Character;

        if (ReferenceEquals(viewer, victim)
            || viewer.IsNpc
            || ((ulong)viewer.Act & (ulong)PlayerFlags.AutoPeek) == 0
            || Roll.Percent(context.Generator) >= CombatMath.SkillPercent(viewer, GsnPeek))
        {
            return;
        }

        SendToCharacter.WriteLine(context, "");
        SendToCharacter.WriteLine(context, "{GYou peek at the inventory:{x");
        SkillImprove.Check(context, viewer, GsnPeek, true, PeekImprovementMultiplier);
        ObjectList.Write(context, victim.Carrying);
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
