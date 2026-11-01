using RotMud.Core.Dice;
using RotMud.Core.Flags;

namespace RotMud.Core.Domain;

/// <summary>
/// MOB_INDEX_DATA: a mobile prototype. Fields mirror the <c>#MOBILES</c> and
/// <c>#MOBOLD</c> columns; runtime counters, the shop link, and graph pointers
/// are not part of the record.
/// </summary>
public sealed record MobileData
{
    /// <summary>Armor class slots: pierce, bash, slash, and exotic.</summary>
    public const int ArmorClassCount = 4;

    /// <summary>Mobile vnum.</summary>
    public required int Vnum { get; init; }

    /// <summary>Space-delimited keyword phrase used by <c>is_name</c>.</summary>
    public required string PlayerName { get; init; }

    /// <summary>Short description used in inventory and combat lines.</summary>
    public required string ShortDescription { get; init; }

    /// <summary>Long description shown when the mobile is in a room.</summary>
    public required string LongDescription { get; init; }

    /// <summary>Description shown by <c>look</c> at the mobile.</summary>
    public required string Description { get; init; }

    /// <summary>Race number from <c>race_lookup</c>.</summary>
    public int Race { get; init; }

    /// <summary><c>ACT_*</c> bits, including <c>ACT_IS_NPC</c> and race bits.</summary>
    public ActFlags Act { get; init; }

    /// <summary><c>AFF_*</c> bits plus race bits.</summary>
    public AffectedBy AffectedBy { get; init; }

    /// <summary><c>SHD_*</c> bits plus race bits; ROT-only vector.</summary>
    public ShieldFlags ShieldedBy { get; init; }

    /// <summary>Alignment, -1000 to 1000.</summary>
    public int Alignment { get; init; }

    /// <summary>Group number, 0 when ungrouped.</summary>
    public int Group { get; init; }

    /// <summary>Level.</summary>
    public int Level { get; init; }

    /// <summary>Hit roll bonus.</summary>
    public int HitRoll { get; init; }

    /// <summary>Hit point dice. <c>Roll()</c> already adds the bonus.</summary>
    public DiceRoll Hit { get; init; }

    /// <summary>Mana dice.</summary>
    public DiceRoll Mana { get; init; }

    /// <summary>Damage dice.</summary>
    public DiceRoll Damage { get; init; }

    /// <summary>Attack type from <c>attack_lookup</c>.</summary>
    public int DamageType { get; init; }

    /// <summary>
    /// Armor class in pierce, bash, slash, and exotic order. The loader stores
    /// each file value multiplied by 10.
    /// </summary>
    public int[] ArmorClass { get; init; } = new int[ArmorClassCount];

    /// <summary><c>OFF_*</c> and <c>ASSIST_*</c> bits plus race bits.</summary>
    public OffenseFlags Offense { get; init; }

    /// <summary><c>IMM_*</c> bits plus race bits.</summary>
    public ImmunityFlags Immunity { get; init; }

    /// <summary><c>RES_*</c> bits plus race bits.</summary>
    public ResistanceFlags Resistance { get; init; }

    /// <summary><c>VULN_*</c> bits plus race bits.</summary>
    public VulnerabilityFlags Vulnerability { get; init; }

    /// <summary>Start position from <c>position_lookup</c>.</summary>
    public int StartPosition { get; init; }

    /// <summary>Default position from <c>position_lookup</c>.</summary>
    public int DefaultPosition { get; init; }

    /// <summary>Sex from <c>sex_lookup</c>.</summary>
    public int Sex { get; init; }

    /// <summary>Carried wealth in silver.</summary>
    public long Wealth { get; init; }

    /// <summary><c>FORM_*</c> bits plus race bits.</summary>
    public FormFlags Form { get; init; }

    /// <summary><c>PART_*</c> bits plus race bits.</summary>
    public PartFlags Parts { get; init; }

    /// <summary>Size from <c>size_lookup</c>.</summary>
    public int Size { get; init; }

    /// <summary>Material word; legacy records use <c>none</c>.</summary>
    public string Material { get; init; } = "none";

    /// <summary>Aggregate of the triggers bound to this mobile.</summary>
    public MobProgTrigger MobProgFlags { get; init; }

    /// <summary>MobProg bindings from <c>M</c> blocks.</summary>
    public List<MobProgBinding> MobProgs { get; init; } = [];

    /// <summary>Death cry from a <c>D</c> block.</summary>
    public string DeathDescription { get; init; } = "";

    /// <summary>Say phrase from a <c>T</c> block.</summary>
    public string SayDescription { get; init; } = "";

    /// <summary>
    /// True for <c>#MOBILES</c> records and false for <c>#MOBOLD</c>. Legacy
    /// mobiles are already converted at load time; this flag records the source
    /// format only.
    /// </summary>
    public bool NewFormat { get; init; }

    /// <summary>
    /// Special procedure bound by the area's <c>#SPECIALS</c> block, the source's
    /// <c>pIndexData-&gt;spec_fun</c>.
    /// </summary>
    /// <remarks>
    /// The block names the routine and <see cref="SpecFuns.TryLookup"/> resolves it, so a
    /// prototype carries an identity rather than a delegate and stays a plain record. The
    /// behaviour lives in the command layer's <c>SpecProcs</c>. Settable because
    /// <c>string char &lt;mob&gt; spec &lt;name&gt;</c> rebinds a live prototype at runtime, which
    /// is what <c>spec_lookup</c> in the C editor does.
    /// </remarks>
    public SpecFun SpecFun { get; set; }

    /// <summary>
    /// How many instances of this prototype have been killed since the world loaded, the
    /// source's <c>pIndexData-&gt;killed</c>.
    /// </summary>
    /// <remarks>
    /// Runtime state rather than part of the prototype: `raw_kill` bumps it for a mobile and
    /// <c>mstat</c> reports it beside the live count. Nothing writes it to an area file, so a
    /// restart starts every prototype back at zero, exactly as the C does.
    /// </remarks>
    public int Killed { get; set; }
}
