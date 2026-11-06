// Ported from RoT 1.4 (ROT1_4Src/src/mob_prog.c, cmd_eval and its helpers).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Core.Combat;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.MobCmds;

/// <summary>
/// The five <c>cmd_eval</c> argument shapes, mirrored from
/// <c>RotMud.Scripting.MobProg.MobProgCheckShape</c>.
/// </summary>
/// <remarks>
/// The two tables are the same numbering by construction: the transpiler writes the value as a
/// property of the check, and this layer reads the value the transpiler wrote. A test in
/// <c>RotMud.Tests</c> walks both assemblies and fails if a row ever drifts, which is the only
/// thing keeping the mirror honest.
/// </remarks>
internal enum ProgCheckShape : byte
{
    /// <summary>Keyword and value: <c>rand 30</c>.</summary>
    Value = 0,

    /// <summary>Keyword, comparison and value: <c>people &gt; 4</c>.</summary>
    Comparison = 1,

    /// <summary>Keyword and actor: <c>ispc $n</c>.</summary>
    Actor = 2,

    /// <summary>Keyword, actor and value: <c>carries $n sword</c>.</summary>
    ActorValue = 3,

    /// <summary>Keyword, actor, comparison and value: <c>level $n &lt; 10</c>.</summary>
    ActorComparison = 4,
}

/// <summary>
/// The <c>fn_keyword</c> table, mirrored from <c>RotMud.Scripting.MobProg.MobProgCheck</c>.
/// </summary>
internal enum ProgCheck : byte
{
    Rand = 0,
    MobHere = 1,
    ObjHere = 2,
    MobExists = 3,
    ObjExists = 4,
    People = 5,
    Players = 6,
    Mobs = 7,
    Clones = 8,
    Order = 9,
    Hour = 10,
    IsPc = 11,
    IsNpc = 12,
    IsGood = 13,
    IsEvil = 14,
    IsNeutral = 15,
    IsImmortal = 16,
    IsCharm = 17,
    IsFollow = 18,
    IsActive = 19,
    IsDelay = 20,
    IsVisible = 21,
    HasTarget = 22,
    IsTarget = 23,
    Exists = 24,
    Affected = 25,
    Act = 26,
    Off = 27,
    Imm = 28,
    Carries = 29,
    Wears = 30,
    Has = 31,
    Uses = 32,
    Name = 33,
    Position = 34,
    Clan = 35,
    Race = 36,
    Class = 37,
    ObjType = 38,
    Vnum = 39,
    HpPercent = 40,
    Room = 41,
    Sex = 42,
    Level = 43,
    Alignment = 44,
    Money = 45,
    ObjValue0 = 46,
    ObjValue1 = 47,
    ObjValue2 = 48,
    ObjValue3 = 49,
    ObjValue4 = 50,
    GroupSize = 51,
}

/// <summary>The <c>$</c> codes a test reads, mirrored from <c>MobProgActor</c>.</summary>
internal enum ProgActor : byte
{
    None = 0,
    Mob = 1,
    Actor = 2,
    Victim = 3,
    Random = 4,
    Object = 5,
    OtherObject = 6,
    Target = 7,
}

/// <summary>The <c>fn_evals</c> table, mirrored from <c>MobProgComparison</c>.</summary>
internal enum ProgComparison : byte
{
    None = 0,
    Equal = 1,
    AtLeast = 2,
    AtMost = 3,
    Greater = 4,
    Less = 5,
    NotEqual = 6,
}

/// <summary>
/// What a compiled MobProg calls to test the world and act in it, the <c>cmd_eval</c>,
/// <c>interpret</c>, and <c>mob_interpret</c> ports behind <see cref="IProgRuntime"/>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// One instance belongs to one invocation: it holds the command context a trigger built and
/// re-anchors it on whichever character the program is speaking as, because an
/// <c>mob call</c> re-enters with the same mobile but a different argument. It holds no state of
/// its own except the <c>mpcall</c> depth, which the source keeps in a <c>static</c> and the port
/// keeps here so a second world cannot inherit it.
/// </para>
/// <para>
/// The check, actor, and comparison arrive as <see cref="int"/> because the enums that name them
/// live in <c>RotMud.Scripting</c>, which this assembly cannot reference. The mirror enums above
/// restate them with the same numbering.
/// </para>
/// </remarks>
public sealed class MobProgRuntime : IProgRuntime
{
    /// <summary>The source's <c>MAX_CALL_LEVEL</c>.</summary>
    public const int MaxCallLevel = 5;

    private readonly CommandContext _template;
    private int _callLevel;

    /// <summary>Creates a runtime over the context that fired the trigger.</summary>
    /// <param name="template">Context the trigger built, addressed at the mobile.</param>
    public MobProgRuntime(in CommandContext template) => _template = template;

    /// <summary>
    /// How <c>mob call</c> finds another program's delegate, or null when the host has none.
    /// </summary>
    /// <remarks>
    /// The program set lives in <c>RotMud.Scripting</c>, which the command layer may not
    /// reference, so the host hands its lookup in. A runtime with no resolver runs every other
    /// statement and treats <c>mob call</c> as the source's invalid-program case.
    /// </remarks>
    public Func<int, Action<ProgContext>?>? Programs { get; init; }

    /// <summary>Evaluates one if-check, the <c>cmd_eval</c> port.</summary>
    /// <param name="context">The invocation the program is running under.</param>
    /// <param name="check">A <c>MobProgCheck</c> value.</param>
    /// <param name="actor">A <c>MobProgActor</c> value.</param>
    /// <param name="operand">The word after the actor, or the whole argument of a test with none.</param>
    /// <param name="comparison">A <c>MobProgComparison</c> value.</param>
    /// <param name="value">The right-hand number of a comparison.</param>
    /// <returns>Whether the check holds.</returns>
    public bool Test(
        ProgContext context,
        int check,
        int actor,
        string operand,
        int comparison,
        int value)
    {
        ArgumentNullException.ThrowIfNull(context);

        Character mob = context.Character;

        // cmd_eval adopts the triggering character as the program's remembered target before it
        // evaluates anything, which is what lets a program use $q without remember.
        mob.ProgTarget ??= context.Victim;

        ProgCheck kind = (ProgCheck)check;
        ProgCheckShape shape = ShapeOf(kind);

        if (shape == ProgCheckShape.Value)
        {
            return EvaluateValue(context, kind, operand, value);
        }

        if (shape == ProgCheckShape.Comparison)
        {
            return Compare(LeftValue(context, kind), (ProgComparison)comparison, value);
        }

        if (!TryResolveActor(context, (ProgActor)actor, out Character? subject, out GameObject? item))
        {
            return false;
        }

        return shape switch
        {
            ProgCheckShape.Actor => EvaluateActor(context, kind, (ProgActor)actor, subject, item),
            ProgCheckShape.ActorValue => EvaluateActorValue(context, kind, subject, item, operand),
            _ => EvaluateActorComparison(
                context,
                kind,
                subject,
                item,
                (ProgComparison)comparison,
                value),
        };
    }

    /// <summary>Runs one game command as the mobile, the <c>interpret</c> call.</summary>
    /// <param name="context">The invocation the program is running under.</param>
    /// <param name="line">The line as written, with its <c>$</c> tokens.</param>
    public void Command(ProgContext context, string line)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(line);

        using ExpandedLine expanded = MobProgramText.Expand(context, _template.World, line);

        new Interpreter().Execute(_template.For(context.Character), expanded.Text);
    }

    /// <summary>Runs one mob-only command as the mobile, the <c>mob_interpret</c> call.</summary>
    /// <param name="context">The invocation the program is running under.</param>
    /// <param name="line">The line with its <c>mob</c> prefix already removed.</param>
    public void MobCommand(ProgContext context, string line)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(line);

        using ExpandedLine expanded = MobProgramText.Expand(context, _template.World, line);

        MobInterpreter.Interpret(_template.For(context.Character), expanded.Text, this);
    }

    /// <summary>
    /// Re-enters another program, the <c>mob call</c> statement and the <c>program_flow</c>
    /// recursion.
    /// </summary>
    /// <param name="context">The invocation the calling program is running under.</param>
    /// <param name="vnum">Program vnum to run.</param>
    /// <param name="subject">The <c>ch</c> the called program acts on, or null.</param>
    /// <param name="primary">Its first object argument, or null.</param>
    /// <param name="secondary">Its second object argument, or null.</param>
    /// <returns><see langword="true"/> when a program ran.</returns>
    /// <remarks>
    /// The C keeps <c>call_level</c> in a <c>static</c> that no early return decrements, so a
    /// program that runs <c>mob call</c> five times in one pass is refused the sixth even when
    /// the calls do not nest. The port counts nesting rather than calls and refuses past five
    /// levels, which is what the constant is named for and the only way the depth can be
    /// released on every path.
    /// </remarks>
    public bool Call(
        ProgContext context,
        int vnum,
        Character? subject,
        GameObject? primary,
        GameObject? secondary)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (Programs?.Invoke(vnum) is not Action<ProgContext> program)
        {
            return false;
        }

        if (_callLevel >= MaxCallLevel)
        {
            return false;
        }

        _callLevel++;

        try
        {
            program(context with
            {
                Victim = subject,
                PrimaryObject = primary,
                SecondaryObject = secondary,
                Runtime = this,
            });
        }
        finally
        {
            _callLevel--;
        }

        return true;
    }

    /// <summary>Which of the five shapes a check takes, mirroring <c>MobProgChecks.ShapeOf</c>.</summary>
    internal static ProgCheckShape ShapeOf(ProgCheck check) => check switch
    {
        ProgCheck.Rand
            or ProgCheck.MobHere
            or ProgCheck.ObjHere
            or ProgCheck.MobExists
            or ProgCheck.ObjExists => ProgCheckShape.Value,

        ProgCheck.People
            or ProgCheck.Players
            or ProgCheck.Mobs
            or ProgCheck.Clones
            or ProgCheck.Order
            or ProgCheck.Hour => ProgCheckShape.Comparison,

        ProgCheck.IsPc
            or ProgCheck.IsNpc
            or ProgCheck.IsGood
            or ProgCheck.IsEvil
            or ProgCheck.IsNeutral
            or ProgCheck.IsImmortal
            or ProgCheck.IsCharm
            or ProgCheck.IsFollow
            or ProgCheck.IsActive
            or ProgCheck.IsDelay
            or ProgCheck.IsVisible
            or ProgCheck.HasTarget
            or ProgCheck.IsTarget => ProgCheckShape.Actor,

        ProgCheck.Affected
            or ProgCheck.Act
            or ProgCheck.Off
            or ProgCheck.Imm
            or ProgCheck.Carries
            or ProgCheck.Wears
            or ProgCheck.Has
            or ProgCheck.Uses
            or ProgCheck.Name
            or ProgCheck.Position
            or ProgCheck.Clan
            or ProgCheck.Race
            or ProgCheck.ObjType => ProgCheckShape.ActorValue,

        _ => ProgCheckShape.ActorComparison,
    };

    /// <summary>The value shape: <c>rand 30</c>, <c>mobhere fido</c>.</summary>
    private bool EvaluateValue(ProgContext context, ProgCheck check, string operand, int value)
    {
        Character mob = context.Character;

        switch (check)
        {
            case ProgCheck.Rand:
                // atoi(buf) < number_percent(), so rand 30 fires about seventy times in a hundred.
                return value < Roll.Percent(context.Generator);

            case ProgCheck.MobHere:
                return IsNumber(operand)
                    ? MobVnumInRoom(mob, (int)ParseNumber(operand))
                    : RoomSearch.FindCharacter(ContextFor(context), mob.InRoom, operand) is not null;

            case ProgCheck.ObjHere:
                return IsNumber(operand)
                    ? ObjectVnumInRoom(mob, (int)ParseNumber(operand))
                    : ObjectSearch.FindHere(mob, operand) is not null;

            case ProgCheck.MobExists:
                return WorldSearch.FindCharacter(ContextFor(context), operand) is not null;

            default:
                return WorldSearch.FindObject(ContextFor(context), operand) is not null;
        }
    }

    /// <summary>The comparison shape: the left side is a count rather than an actor.</summary>
    private int LeftValue(ProgContext context, ProgCheck check)
    {
        Character mob = context.Character;
        MudWorld world = _template.World;

        return check switch
        {
            ProgCheck.People => CountPeopleRoom(ContextFor(context), mob, 0),
            ProgCheck.Players => CountPeopleRoom(ContextFor(context), mob, 1),
            ProgCheck.Mobs => CountPeopleRoom(ContextFor(context), mob, 2),
            ProgCheck.Clones => CountPeopleRoom(ContextFor(context), mob, 3),
            ProgCheck.Order => GetOrder(mob),
            _ => world.Time.Hour,
        };
    }

    /// <summary>The actor shape: <c>ispc $n</c> and the rest of the predicates.</summary>
    private bool EvaluateActor(
        ProgContext context,
        ProgCheck check,
        ProgActor actor,
        Character? subject,
        GameObject? item)
    {
        Character mob = context.Character;

        switch (check)
        {
            case ProgCheck.IsPc:
                return subject is not null && !subject.IsNpc;

            case ProgCheck.IsNpc:
                return subject is not null && subject.IsNpc;

            case ProgCheck.IsGood:
                return subject is not null && subject.Alignment >= 350;

            case ProgCheck.IsEvil:
                return subject is not null && subject.Alignment <= -350;

            case ProgCheck.IsNeutral:
                return subject is not null && subject.Alignment > -350 && subject.Alignment < 350;

            case ProgCheck.IsImmortal:
                return subject is not null && subject.IsImmortal;

            case ProgCheck.IsCharm:
                return subject is not null && (subject.AffectedBy & AffectedBy.Charm) != 0;

            case ProgCheck.IsFollow:
                return subject?.Master is Character master
                    && ReferenceEquals(master.InRoom, subject.InRoom);

            case ProgCheck.IsActive:
                return subject is not null && subject.Position > Positions.Sleeping;

            case ProgCheck.IsDelay:
                return subject is not null && subject.ProgDelay > 0;

            case ProgCheck.IsVisible:
                return actor is ProgActor.Object or ProgActor.OtherObject
                    ? item is not null && Visibility.CanSeeObject(mob, item, _template.World)
                    : subject is not null && Visibility.CanSee(mob, subject, _template.World);

            case ProgCheck.HasTarget:
                return subject?.ProgTarget is Character target
                    && ReferenceEquals(subject.InRoom, target.InRoom);

            default:
                return subject is not null && ReferenceEquals(mob.ProgTarget, subject);
        }
    }

    /// <summary>The actor-and-value shape: <c>carries $n sword</c>.</summary>
    private bool EvaluateActorValue(
        ProgContext context,
        ProgCheck check,
        Character? subject,
        GameObject? item,
        string operand)
    {
        switch (check)
        {
            case ProgCheck.Affected:
                return subject is not null && HasFlag((ulong)subject.AffectedBy, FlagTable.Affect, operand);

            case ProgCheck.Act:
                return subject is not null && HasFlag((ulong)subject.Act, FlagTable.Act, operand);

            case ProgCheck.Imm:
                return subject is not null && HasFlag((ulong)subject.Immunity, FlagTable.Immunity, operand);

            case ProgCheck.Off:
                return subject is not null && HasFlag((ulong)subject.Offense, FlagTable.Offense, operand);

            case ProgCheck.Carries:
                if (subject is null)
                {
                    return false;
                }

                return IsNumber(operand)
                    ? HasItem(subject, (int)ParseNumber(operand), -1, false)
                    : ObjectSearch.FindCarriedUnworn(subject, operand) is not null;

            case ProgCheck.Wears:
                if (subject is null)
                {
                    return false;
                }

                return IsNumber(operand)
                    ? HasItem(subject, (int)ParseNumber(operand), -1, true)
                    : ObjectSearch.FindWorn(subject, operand) is not null;

            case ProgCheck.Has:
                return subject is not null
                    && ItemTypeOf(operand) is int carriedType
                    && HasItem(subject, -1, carriedType, false);

            case ProgCheck.Uses:
                return subject is not null
                    && ItemTypeOf(operand) is int wornType
                    && HasItem(subject, -1, wornType, true);

            case ProgCheck.Name:
                return item is not null
                    ? KeywordResolver.IsName(operand, item.Keywords)
                    : subject is not null && KeywordResolver.IsName(operand, subject.Name);

            case ProgCheck.Position:
                return subject is not null
                    && FlagTables.TryGetBit(FlagTable.Position, operand, out ulong position)
                    && subject.Position == (int)position;

            case ProgCheck.Clan:
                return subject is not null && subject.Clan == ClanTable.Lookup(operand);

            case ProgCheck.Race:
                return subject is not null && subject.Race == Races.Lookup(operand);

            case ProgCheck.ObjType:
                return item is not null
                    && ItemTypeOf(operand) is int objectType
                    && item.ItemType == objectType;

            default:
                return false;
        }
    }

    /// <summary>The actor-and-comparison shape: <c>level $n &lt; 10</c>.</summary>
    private bool EvaluateActorComparison(
        ProgContext context,
        ProgCheck check,
        Character? subject,
        GameObject? item,
        ProgComparison comparison,
        int value)
    {
        int left;

        switch (check)
        {
            case ProgCheck.Vnum:
                left = item is not null
                    ? item.Vnum
                    : subject is not null && subject.IsNpc ? subject.Prototype?.Vnum ?? 0 : 0;
                break;

            case ProgCheck.HpPercent:
                left = subject is null
                    ? 0
                    : (subject.Vitals.Hit * 100) / Math.Max(1, (int)subject.Vitals.MaxHit);
                break;

            case ProgCheck.Room:
                left = subject?.InRoom?.Vnum ?? 0;
                break;

            case ProgCheck.Sex:
                left = subject?.Sex ?? -1;
                break;

            case ProgCheck.Level:
                left = subject?.Level ?? 0;
                break;

            case ProgCheck.Alignment:
                left = subject?.Alignment ?? 0;
                break;

            case ProgCheck.Money:
                // The source converts to silver with gold added straight, which is the rate
                // backwards; a program that tests money sees the same figure either way. The
                // comparison is an int, so a holding past the int range is clamped rather than
                // left to wrap negative and flip the test.
                left = subject is null
                    ? 0
                    : (int)Math.Clamp(
                        subject.Currency.Gold + (subject.Currency.Silver * 100),
                        int.MinValue,
                        int.MaxValue);
                break;

            case ProgCheck.ObjValue0:
            case ProgCheck.ObjValue1:
            case ProgCheck.ObjValue2:
            case ProgCheck.ObjValue3:
            case ProgCheck.ObjValue4:
                left = item is null ? 0 : item.Value[(int)check - (int)ProgCheck.ObjValue0];
                break;

            case ProgCheck.GroupSize:
                left = subject is null ? 0 : CountPeopleRoom(ContextFor(context), subject, 4);
                break;

            default:
                return false;
        }

        return Compare(left, comparison, value);
    }

    /// <summary>Resolves the <c>$</c> code a test reads, the actor switch of <c>cmd_eval</c>.</summary>
    private bool TryResolveActor(
        ProgContext context,
        ProgActor actor,
        out Character? subject,
        out GameObject? item)
    {
        subject = null;
        item = null;

        switch (actor)
        {
            case ProgActor.Mob:
                subject = context.Character;
                return true;

            case ProgActor.Actor:
                subject = context.Victim;
                return true;

            case ProgActor.Victim:
                subject = context.SecondaryCharacter;
                return true;

            case ProgActor.Random:
                subject = RandomCharacter(context);
                return true;

            case ProgActor.Object:
                item = context.PrimaryObject;
                return true;

            case ProgActor.OtherObject:
                item = context.SecondaryObject;
                return true;

            case ProgActor.Target:
                subject = context.Character.ProgTarget;
                return true;

            default:
                return false;
        }
    }

    /// <summary>The source's <c>num_eval</c>.</summary>
    private static bool Compare(int left, ProgComparison comparison, int right) => comparison switch
    {
        ProgComparison.Equal => left == right,
        ProgComparison.AtLeast => left >= right,
        ProgComparison.AtMost => left <= right,
        ProgComparison.Greater => left > right,
        ProgComparison.Less => left < right,
        ProgComparison.NotEqual => left != right,
        _ => false,
    };

    /// <summary>Whether a flag vector holds the bit a word names, the <c>IS_SET</c> tests.</summary>
    private static bool HasFlag(ulong vector, FlagTable table, string word) =>
        FlagTables.TryMatch(table, word, out ulong bit) && (vector & bit) == bit;

    /// <summary>Whether an operator or a word selects an item type, the <c>item_lookup</c> port.</summary>
    private static int? ItemTypeOf(string word) =>
        FlagTables.TryGetBit(FlagTable.ItemType, word, out ulong bit) ? (int)bit : null;

    /// <summary>
    /// Whether a character carries an object matching a vnum or an item type, the
    /// <c>has_item</c> helper.
    /// </summary>
    /// <param name="character">Character whose carried list is walked.</param>
    /// <param name="vnum">Object vnum to match, or a negative number to ignore it.</param>
    /// <param name="itemType">Item type to match, or a negative number to ignore it.</param>
    /// <param name="worn">Whether the object must be worn.</param>
    /// <returns>Whether one object matched every test.</returns>
    internal static bool HasItem(Character character, int vnum, int itemType, bool worn)
    {
        for (GameObject? item = character.Carrying; item is not null; item = item.NextContent)
        {
            if (vnum >= 0 && item.Vnum != vnum)
            {
                continue;
            }

            if (itemType >= 0 && item.ItemType != itemType)
            {
                continue;
            }

            if (worn && item.WearLoc == WearSlots.None)
            {
                continue;
            }

            return true;
        }

        return false;
    }

    /// <summary>
    /// How many other occupants a room holds, the <c>count_people_room</c> helper.
    /// </summary>
    /// <param name="context">Command context supplying the visibility test.</param>
    /// <param name="subject">Character whose room is counted.</param>
    /// <param name="flag">0 all, 1 players, 2 mobiles, 3 clones, 4 the same group.</param>
    /// <returns>The count.</returns>
    internal static int CountPeopleRoom(in CommandContext context, Character subject, int flag)
    {
        Character mob = context.Character;
        int count = 0;

        for (Character? occupant = subject.InRoom?.People; occupant is not null; occupant = occupant.NextInRoom)
        {
            bool matches = flag switch
            {
                0 => true,
                1 => !occupant.IsNpc,
                2 => occupant.IsNpc,
                3 => subject.IsNpc && occupant.IsNpc
                    && subject.Prototype?.Vnum == occupant.Prototype?.Vnum,
                4 => CombatMath.IsSameGroup(subject, occupant),
                _ => false,
            };

            if (!ReferenceEquals(subject, occupant)
                && matches
                && Visibility.CanSee(mob, occupant, context.World))
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>The <c>get_order</c> helper: which of the room's clones of this mobile it is.</summary>
    /// <param name="subject">Mobile asking.</param>
    /// <returns>Its index among the room's mobiles of the same vnum, or zero.</returns>
    internal static int GetOrder(Character subject)
    {
        if (!subject.IsNpc)
        {
            return 0;
        }

        int order = 0;

        for (Character? occupant = subject.InRoom?.People; occupant is not null; occupant = occupant.NextInRoom)
        {
            if (ReferenceEquals(occupant, subject))
            {
                return order;
            }

            if (occupant.IsNpc && occupant.Prototype?.Vnum == subject.Prototype?.Vnum)
            {
                order++;
            }
        }

        return 0;
    }

    /// <summary>Whether a room holds a mobile of a given vnum, the <c>get_mob_vnum_room</c> helper.</summary>
    internal static bool MobVnumInRoom(Character subject, int vnum)
    {
        for (Character? occupant = subject.InRoom?.People; occupant is not null; occupant = occupant.NextInRoom)
        {
            if (occupant.IsNpc && occupant.Prototype?.Vnum == vnum)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether a room holds an object of a given vnum, the <c>get_obj_vnum_room</c> helper.</summary>
    internal static bool ObjectVnumInRoom(Character subject, int vnum)
    {
        for (GameObject? item = subject.InRoom?.Contents; item is not null; item = item.NextContent)
        {
            if (item.Vnum == vnum)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The source's <c>get_random_char</c>: a visible player in the room, by roll.</summary>
    private Character? RandomCharacter(ProgContext context)
    {
        Character mob = context.Character;
        Character? picked = null;
        int highest = 0;

        for (Character? occupant = mob.InRoom?.People; occupant is not null; occupant = occupant.NextInRoom)
        {
            if (ReferenceEquals(occupant, mob)
                || occupant.IsNpc
                || !Visibility.CanSee(mob, occupant, _template.World))
            {
                continue;
            }

            int roll = Roll.Percent(context.Generator);

            if (roll > highest)
            {
                picked = occupant;
                highest = roll;
            }
        }

        return picked;
    }

    /// <summary>The context re-anchored on the program's own mobile.</summary>
    private CommandContext ContextFor(ProgContext context) => _template.For(context.Character);

    /// <summary><c>is_number</c>: an optional sign followed by digits.</summary>
    internal static bool IsNumber(ReadOnlySpan<char> word)
    {
        if (word.IsEmpty)
        {
            return false;
        }

        int start = word[0] is '-' or '+' ? 1 : 0;

        if (start == word.Length)
        {
            return false;
        }

        for (int index = start; index < word.Length; index++)
        {
            if (!char.IsAsciiDigit(word[index]))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary><c>atoi</c> over a span, stopping at the first character that is not a digit.</summary>
    internal static long ParseNumber(ReadOnlySpan<char> word)
    {
        int start = 0;
        bool negative = false;

        if (!word.IsEmpty && word[0] is '-' or '+')
        {
            negative = word[0] == '-';
            start = 1;
        }

        long value = 0;

        for (int index = start; index < word.Length && char.IsAsciiDigit(word[index]); index++)
        {
            value = (value * 10) + (word[index] - '0');
        }

        return negative ? -value : value;
    }
}
