// Ported from RoT 1.4 (rot14-src/src/healer.c, rot14-src/src/repent.c,
// rot14-src/src/curse.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Combat;
using RotMud.Commands.Comm;
using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.Spells;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Money;
using CommState = RotMud.Commands.Comm.Comm;
using SpellRoutines = RotMud.Commands.Spells.Spells;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The three paid service commands: <c>heal</c> from <c>healer.c</c>, and
/// <c>repent</c> and <c>curse</c> from <c>repent.c</c> and <c>curse.c</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// All three are the same shape: find the shopkeeper in the room, print a price
/// list when the player asks for nothing, match the first word of the argument
/// against a table, refuse when the purse cannot cover the price, charge a round
/// of lag, take the coins, have the shopkeeper utter the words, and then hand
/// the spell to the shopkeeper at its own level, so the priest's power does the
/// work rather than the buyer's.
/// </para>
/// <para>
/// The voodoo service is the odd one out: the priest looks for a doll naming the buyer, which
/// anybody may be carrying, and marks each one for decay. Finding one costs the full price and
/// earns the line about the curses being destroyed soon; finding none costs a fifth and says so.
/// The purse test uses the full price either way, because the source checks before it decides.
/// </para>
/// </remarks>
public static class ServiceCommands
{
    /// <summary>Refusal from all three when the shopkeeper is not in the room.</summary>
    public const string NoShopkeeperLine = "You can't do that here.";

    /// <summary>Refusal when the purse cannot cover the price.</summary>
    public const string NotEnoughGoldLine =
        "$N says '{aYou do not have enough gold for my services.{x'";

    /// <summary>Refusal for a prayer offered to the wicked.</summary>
    public const string GoodOnlyLine = "$N says '{aThoth does not protect the evil at heart!{x'";

    /// <summary>Refusal for a dark blessing offered to the pure.</summary>
    public const string EvilOnlyLine =
        "$N says '{aBelan does not protect the pure of heart!{x'";

    /// <summary>Alignment one <c>align</c> purchase moves, in either direction.</summary>
    public const int AlignmentStep = 200;

    private const string HealPromptLine = "$N says '{aI offer the following spells:{x'";

    private const string PriestPromptLine = "$N says '{aI offer the following services:{x'";

    private const string UtterLine = "$n utters the words '{a$T{x'.";

    private const string NoDollsLine =
        "$n tells you '{aI couldn't find any voodoo dolls with your name.{x'";

    private const string DollsFoundLine =
        "$n tells you '{aThe voodoo curses on you will soon be destroyed.{x'";

    private static readonly string[] HealPrices =
    [
        "  light: cure light wounds      10 gold",
        "  serious: cure serious wounds  15 gold",
        "  critic: cure critical wounds  25 gold",
        "  heal: healing spell           50 gold",
        "  blind: cure blindness         20 gold",
        "  disease: cure disease         15 gold",
        "  poison:  cure poison          25 gold",
        "  uncurse: remove curse         50 gold",
        "  refresh: restore movement      5 gold",
        "  mana:  restore mana           10 gold",
        " Type heal <type> to be healed.",
    ];

    private static readonly string[] RepentPrices =
    [
        "  align: Thoth's forgiveness     20 gold",
        "  bless: Thoth's blessing        20 gold",
        "  sanctuary: Thoth's protection  35 gold",
        "  voodoo: Remove voodoo curses    1 platinum",
        " Type repent <type> to be forgiven.",
    ];

    private static readonly string[] CursePrices =
    [
        "  align: Belan's favor          20 gold",
        "  sanctuary: Belan's protection 35 gold",
        "  voodoo: Remove voodoo curses   1 platinum",
        " Type curse <type> to be cursed.",
    ];

    /// <summary>Runs <c>heal</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Service word, or empty for the price list.</param>
    public static void Heal(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;

        if (FindShopkeeper(context, ActFlags.IsHealer) is not Character healer)
        {
            SendToCharacter.WriteLine(context, NoShopkeeperLine);
            return;
        }

        ReadOnlySpan<char> word = ArgumentReader.Word(argument, out _);

        if (word.IsEmpty)
        {
            Act.Write(context, HealPromptLine, ActTarget.ToChar, healer);
            WriteLines(context, HealPrices);
            return;
        }

        Service? service = null;

        if (Starts(word, "light"))
        {
            service = Spell("cure light", "judicandus dies", 1000, SpellRoutines.CureLight);
        }
        else if (Starts(word, "serious"))
        {
            service = Spell("cure serious", "judicandus gzfuajg", 1600, SpellRoutines.CureSerious);
        }
        else if (Starts(word, "critical"))
        {
            service = Spell(
                "cure critical",
                "judicandus qfuhuqar",
                2500,
                SpellRoutines.CureCritical);
        }
        else if (Starts(word, "heal"))
        {
            service = Spell("heal", "pzar", 5000, SpellRoutines.Heal);
        }
        else if (Starts(word, "blindness"))
        {
            service = Spell(
                "cure blindness",
                "judicandus noselacri",
                2000,
                SpellRoutines.CureBlindness);
        }
        else if (Starts(word, "disease"))
        {
            service = Spell(
                "cure disease",
                "judicandus eugzagz",
                1500,
                SpellRoutines.CureDisease);
        }
        else if (Starts(word, "poison"))
        {
            service = Spell("cure poison", "judicandus sausabru", 2500, SpellRoutines.CurePoison);
        }
        else if (Starts(word, "uncurse") || Starts(word, "curse"))
        {
            service = Spell(
                "remove curse",
                "candussido judifgz",
                5000,
                SpellRoutines.RemoveCurse);
        }
        else if (Starts(word, "mana") || Starts(word, "energize"))
        {
            service = new Service(-1, "energizer", 1000, null, ServiceOutcome.Mana);
        }
        else if (Starts(word, "refresh") || Starts(word, "moves"))
        {
            service = Spell("refresh", "candusima", 500, SpellRoutines.Refresh);
        }

        if (service is not Service chosen)
        {
            Act.Write(
                context,
                "$N says '{aType 'heal' for a list of spells.{x'",
                ActTarget.ToChar,
                healer);
            return;
        }

        Buy(context, actor, healer, chosen, countsPlatinum: true);
    }

    /// <summary>Runs <c>repent</c>, the good-aligned priest's services.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Service word, or empty for the price list.</param>
    public static void Repent(in CommandContext context, ReadOnlySpan<char> argument) =>
        ServeAligning(context, argument, ActFlags.IsPriest, RepentPrices, good: true);

    /// <summary>Runs <c>curse</c>, the evil-aligned priest's services.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Service word, or empty for the price list.</param>
    public static void Curse(in CommandContext context, ReadOnlySpan<char> argument) =>
        ServeAligning(context, argument, ActFlags.IsSatan, CursePrices, good: false);

    private static void ServeAligning(
        in CommandContext context,
        ReadOnlySpan<char> argument,
        ActFlags shopkeeperFlag,
        string[] prices,
        bool good)
    {
        Character actor = context.Character;

        if (FindShopkeeper(context, shopkeeperFlag) is not Character priest)
        {
            SendToCharacter.WriteLine(context, NoShopkeeperLine);
            return;
        }

        ReadOnlySpan<char> word = ArgumentReader.Word(argument, out _);

        if (word.IsEmpty)
        {
            Act.Write(context, PriestPromptLine, ActTarget.ToChar, priest);
            WriteLines(context, prices);
            return;
        }

        Service service;

        if (good && Starts(word, "bless"))
        {
            service = Spell("bless", "judicandus amin", 2000, SpellRoutines.Bless);
        }
        else if (Starts(word, "sanctuary"))
        {
            service = Spell("sanctuary", "judicandus unam", 3500, SpellRoutines.Sanctuary);
        }
        else if (Starts(word, "align"))
        {
            service = new Service(
                -1,
                good ? "judicandus thoth" : "judicandus belan",
                2000,
                null,
                good ? ServiceOutcome.Good : ServiceOutcome.Evil);
        }
        else if (Starts(word, "voodoo"))
        {
            service = new Service(-1, "judicandus mojo", 10000, null, ServiceOutcome.Voodoo);
        }
        else
        {
            Act.Write(
                context,
                good
                    ? "$N says '{aType 'repent' for a list of spells.{x'"
                    : "$N says '{aType 'curse' for a list of spells.{x'",
                ActTarget.ToChar,
                priest);
            return;
        }

        // A prayer is refused to the wrong alignment, but the alignment word itself is
        // exempt, which is the source's `spell != NULL` test.
        if (service.Outcome == ServiceOutcome.Spell)
        {
            bool refused = good ? actor.Alignment < 0 : actor.Alignment >= 0;

            if (refused)
            {
                Act.Write(context, good ? GoodOnlyLine : EvilOnlyLine, ActTarget.ToChar, priest);
                return;
            }
        }

        if (service.Outcome == ServiceOutcome.Voodoo)
        {
            BuyVoodoo(context, actor, priest, service, countsPlatinum: good);
            return;
        }

        Buy(context, actor, priest, service, countsPlatinum: good);
    }

    private static void Buy(
        in CommandContext context,
        Character actor,
        Character shopkeeper,
        Service service,
        bool countsPlatinum)
    {
        if (Spendable(actor, countsPlatinum) < service.Cost)
        {
            Act.Write(context, NotEnoughGoldLine, ActTarget.ToChar, shopkeeper);
            return;
        }

        CommState.WaitState(actor, PulseConstants.PulseViolence);

        actor.Currency = actor.Currency.Subtract(Currency.FromSilver(service.Cost));

        Act.Write(context.For(shopkeeper), UtterLine, ActTarget.ToRoom, text: service.Words);

        switch (service.Outcome)
        {
            case ServiceOutcome.Mana:
                actor.Vitals.Mana = (short)Math.Min(
                    actor.Vitals.MaxMana,
                    actor.Vitals.Mana + Roll.Range(context.Generator, 2, 8) + shopkeeper.Level / 3);
                SendToCharacter.WriteLine(context, "A warm {Yglow{x passes through you.");
                return;

            case ServiceOutcome.Good:
            case ServiceOutcome.Evil:
                bool good = service.Outcome == ServiceOutcome.Good;
                int moved = actor.Alignment + (good ? AlignmentStep : -AlignmentStep);

                actor.Alignment = good ? Math.Min(1000, moved) : Math.Max(-1000, moved);

                if (actor.Pet is Character pet)
                {
                    pet.Alignment = actor.Alignment;
                }

                SendToCharacter.WriteLine(
                    context,
                    good
                        ? "You feel Belan's anger toward your actions!"
                        : "You feel Thoth's anger toward your actions!");
                return;

            default:
                break;
        }

        SpellContext spellContext = new(
            context.World,
            context.Sink,
            context.Generator,
            new Fight(context.World, context.Sink, context.Generator));

        service.Cast!(spellContext, service.Skill, shopkeeper.Level, shopkeeper, actor, null);
    }

    private static void BuyVoodoo(
        in CommandContext context,
        Character actor,
        Character priest,
        Service service,
        bool countsPlatinum)
    {
        // The purse test uses the full price even when the priest ends up charging a fifth,
        // which is the source's order: the check sits above the branch that discounts.
        if (Spendable(actor, countsPlatinum) < service.Cost)
        {
            Act.Write(context, NotEnoughGoldLine, ActTarget.ToChar, priest);
            return;
        }

        CommState.WaitState(actor, PulseConstants.PulseViolence);

        bool found = VoodooCommands.RemoveDolls(context.World, actor);

        actor.Currency = actor.Currency.Subtract(
            Currency.FromSilver(found ? service.Cost : service.Cost / 5));

        // The priest is the speaker here, not the buyer: the line names the priest and the
        // buyer is the one who hears it.
        Act.Write(context.For(priest), UtterLine, ActTarget.ToRoom, text: service.Words);
        Act.Write(
            context.For(priest),
            found ? DollsFoundLine : NoDollsLine,
            ActTarget.ToVictim,
            actor);
    }

    /// <summary>
    /// What the shopkeeper will count toward the price. Heal and repent take the
    /// whole purse; the source's curse checks gold and silver only, so platinum
    /// buys nothing from Belan.
    /// </summary>
    /// <param name="actor">Character paying.</param>
    /// <param name="countsPlatinum">Whether platinum counts.</param>
    /// <returns>The spendable total in silver.</returns>
    private static long Spendable(Character actor, bool countsPlatinum) =>
        countsPlatinum
            ? actor.Currency.TotalSilver
            : (actor.Currency.Gold * 100) + actor.Currency.Silver;

    private static Service Spell(
        string skillName,
        string words,
        int cost,
        SpellRoutine cast) =>
        new(SkillTable.Lookup(skillName), words, cost, cast, ServiceOutcome.Spell);

    private static Character? FindShopkeeper(in CommandContext context, ActFlags flag)
    {
        Character actor = context.Character;

        if (actor.InRoom is not Room room)
        {
            return null;
        }

        for (Character? person = room.People; person is not null; person = person.NextInRoom)
        {
            if (person.IsNpc
                && (person.Act & flag) != 0
                && Visibility.CanSee(actor, person, context.World))
            {
                return person;
            }
        }

        return null;
    }

    /// <summary>The source's <c>!str_prefix</c>: the input must be a prefix of a keyword.</summary>
    private static bool Starts(ReadOnlySpan<char> word, ReadOnlySpan<char> candidate) =>
        word.Length <= candidate.Length
        && candidate[..word.Length].Equals(word, StringComparison.OrdinalIgnoreCase);

    private static void WriteLines(in CommandContext context, string[] lines)
    {
        foreach (string line in lines)
        {
            SendToCharacter.WriteLine(context, line);
        }
    }

    /// <summary>What a service does once it has been paid for.</summary>
    private enum ServiceOutcome
    {
        /// <summary>Hand a spell to the shopkeeper at its level.</summary>
        Spell,

        /// <summary>Restore mana instead of casting, the healer's energizer.</summary>
        Mana,

        /// <summary>Push alignment toward good.</summary>
        Good,

        /// <summary>Push alignment toward evil.</summary>
        Evil,

        /// <summary>Strip voodoo curses, which cannot exist yet.</summary>
        Voodoo,
    }

    /// <summary>One purchasable service.</summary>
    /// <param name="Skill">Skill slot handed to the spell, or -1 for a non-spell outcome.</param>
    /// <param name="Words">What the shopkeeper utters.</param>
    /// <param name="Cost">Price in silver.</param>
    /// <param name="Cast">Spell routine, or null for a non-spell outcome.</param>
    /// <param name="Outcome">What happens once the coins are taken.</param>
    private readonly record struct Service(
        int Skill,
        string Words,
        int Cost,
        SpellRoutine? Cast,
        ServiceOutcome Outcome);
}
