namespace RotMud.Core.Domain;

/// <summary>
/// <c>TRIG_*</c> bits for MobProg triggers. Area files name the trigger with a
/// word such as <c>speech</c>; the loader resolves it to one of these bits.
/// </summary>
[Flags]
public enum MobProgTrigger : ulong
{
    None = 0,
    Act = 1UL << 0,
    Bribe = 1UL << 1,
    Death = 1UL << 2,
    Entry = 1UL << 3,
    Fight = 1UL << 4,
    Give = 1UL << 5,
    Greet = 1UL << 6,
    Grall = 1UL << 7,
    Kill = 1UL << 8,
    Hpcnt = 1UL << 9,
    Random = 1UL << 10,
    Speech = 1UL << 11,
    Exit = 1UL << 12,
    Exall = 1UL << 13,
    Delay = 1UL << 14,
    Surr = 1UL << 15,
}

/// <summary>
/// The trigger names of <c>mprog_type_to_name</c>, in the order the C switch lists them.
/// </summary>
public static class MobProgTriggers
{
    private static readonly (MobProgTrigger Trigger, string Name)[] Rows =
    [
        (MobProgTrigger.Act, "act"),
        (MobProgTrigger.Bribe, "bribe"),
        (MobProgTrigger.Death, "death"),
        (MobProgTrigger.Entry, "entry"),
        (MobProgTrigger.Fight, "fight"),
        (MobProgTrigger.Give, "give"),
        (MobProgTrigger.Greet, "greet"),
        (MobProgTrigger.Grall, "grall"),
        (MobProgTrigger.Kill, "kill"),
        (MobProgTrigger.Hpcnt, "hpcnt"),
        (MobProgTrigger.Random, "random"),
        (MobProgTrigger.Speech, "speech"),
        (MobProgTrigger.Exit, "exit"),
        (MobProgTrigger.Exall, "exall"),
        (MobProgTrigger.Delay, "delay"),
        (MobProgTrigger.Surr, "surr"),
    ];

    /// <summary>The word a binding's trigger prints as.</summary>
    /// <param name="trigger">Trigger bit.</param>
    /// <returns>The name, or an empty span for <see cref="MobProgTrigger.None"/>.</returns>
    public static ReadOnlySpan<char> NameOf(MobProgTrigger trigger)
    {
        foreach ((MobProgTrigger candidate, string name) in Rows)
        {
            if (candidate == trigger)
            {
                return name;
            }
        }

        return default;
    }
}

/// <summary>
/// MPROG_CODE: one <c>#MOBPROGS</c> record.
/// </summary>
public sealed record MobProgData
{
    /// <summary>Program vnum referenced by mobile bindings.</summary>
    public required int Vnum { get; init; }

    /// <summary>Program source with line breaks preserved.</summary>
    public required string Source { get; init; }
}

/// <summary>
/// MPROG_LIST: one trigger bound to a mobile. <see cref="Code"/> is filled when
/// the loader resolves program vnums after every area file is read.
/// </summary>
public sealed record MobProgBinding
{
    /// <summary>Single trigger bit.</summary>
    public required MobProgTrigger Trigger { get; init; }

    /// <summary>Program vnum in the <c>#MOBPROGS</c> section.</summary>
    public required int Vnum { get; init; }

    /// <summary>Trigger argument: substring, percentage, or minimum amount.</summary>
    public required string Phrase { get; init; }

    /// <summary>Resolved program, or null until the loader binds vnums.</summary>
    public MobProgData? Code { get; init; }
}
