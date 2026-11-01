using RotMud.Core.Dice;
using RotMud.Core.Flags;

namespace RotMud.Core.Domain;

/// <summary>
/// MOB_INDEX_DATA: a mobile prototype. Fields mirror the <c>#MOBILES</c> and
/// <c>#MOBOLD</c> columns; runtime counters, the shop link, and graph pointers
/// are not part of the record.
/// </summary>
/// <remarks>
/// Every column a builder writes is settable, because <c>medit</c> edits the index in place and
/// the area writer serialises the same object back out. <see cref="Vnum"/> is the identity and
/// stays fixed: the C editor cannot renumber a mobile, and neither can this one. The two MobProg
/// fields and the say and death phrases belong to the loader and to <c>mpedit</c>, and
/// <see cref="Killed"/> is runtime state, so all of them stay as the loader left them.
/// </remarks>
public sealed record MobileData
{
    /// <summary>Armor class slots: pierce, bash, slash, and exotic.</summary>
    public const int ArmorClassCount = 4;

    /// <summary>Mobile vnum.</summary>
    public required int Vnum { get; init; }

    /// <summary>Space-delimited keyword phrase used by <c>is_name</c>.</summary>
    public required string PlayerName { get; set; }

    /// <summary>Short description used in inventory and combat lines.</summary>
    public required string ShortDescription { get; set; }

    /// <summary>Long description shown when the mobile is in a room.</summary>
    public required string LongDescription { get; set; }

    /// <summary>Description shown by <c>look</c> at the mobile.</summary>
    public required string Description { get; set; }

    /// <summary>Race number from <c>race_lookup</c>.</summary>
    public int Race { get; set; }

    /// <summary><c>ACT_*</c> bits, including <c>ACT_IS_NPC</c> and race bits.</summary>
    public ActFlags Act { get; set; }

    /// <summary><c>AFF_*</c> bits plus race bits.</summary>
    public AffectedBy AffectedBy { get; set; }

    /// <summary><c>SHD_*</c> bits plus race bits; ROT-only vector.</summary>
    public ShieldFlags ShieldedBy { get; set; }

    /// <summary>Alignment, -1000 to 1000.</summary>
    public int Alignment { get; set; }

    /// <summary>Group number, 0 when ungrouped.</summary>
    public int Group { get; set; }

    /// <summary>Level.</summary>
    public int Level { get; set; }

    /// <summary>Hit roll bonus.</summary>
    public int HitRoll { get; set; }

    /// <summary>Hit point dice. <c>Roll()</c> already adds the bonus.</summary>
    public DiceRoll Hit { get; set; }

    /// <summary>Mana dice.</summary>
    public DiceRoll Mana { get; set; }

    /// <summary>Damage dice.</summary>
    public DiceRoll Damage { get; set; }

    /// <summary>Attack type from <c>attack_lookup</c>.</summary>
    public int DamageType { get; set; }

    /// <summary>
    /// Armor class in pierce, bash, slash, and exotic order. The loader stores
    /// each file value multiplied by 10.
    /// </summary>
    public int[] ArmorClass { get; set; } = new int[ArmorClassCount];

    /// <summary><c>OFF_*</c> and <c>ASSIST_*</c> bits plus race bits.</summary>
    public OffenseFlags Offense { get; set; }

    /// <summary><c>IMM_*</c> bits plus race bits.</summary>
    public ImmunityFlags Immunity { get; set; }

    /// <summary><c>RES_*</c> bits plus race bits.</summary>
    public ResistanceFlags Resistance { get; set; }

    /// <summary><c>VULN_*</c> bits plus race bits.</summary>
    public VulnerabilityFlags Vulnerability { get; set; }

    /// <summary>Start position from <c>position_lookup</c>.</summary>
    public int StartPosition { get; set; }

    /// <summary>Default position from <c>position_lookup</c>.</summary>
    public int DefaultPosition { get; set; }

    /// <summary>Sex from <c>sex_lookup</c>.</summary>
    public int Sex { get; set; }

    /// <summary>Carried wealth in silver.</summary>
    public long Wealth { get; set; }

    /// <summary><c>FORM_*</c> bits plus race bits.</summary>
    public FormFlags Form { get; set; }

    /// <summary><c>PART_*</c> bits plus race bits.</summary>
    public PartFlags Parts { get; set; }

    /// <summary>Size from <c>size_lookup</c>.</summary>
    public int Size { get; set; }

    /// <summary>Material word; legacy records use <c>none</c>.</summary>
    public string Material { get; set; } = "none";

    /// <summary>Aggregate of the triggers bound to this mobile.</summary>
    public MobProgTrigger MobProgFlags { get; set; }

    /// <summary>MobProg bindings from <c>M</c> blocks.</summary>
    public List<MobProgBinding> MobProgs { get; set; } = [];

    /// <summary>Death cry from a <c>D</c> block.</summary>
    public string DeathDescription { get; set; } = "";

    /// <summary>Say phrase from a <c>T</c> block.</summary>
    public string SayDescription { get; set; } = "";

    /// <summary>
    /// True for <c>#MOBILES</c> records and false for <c>#MOBOLD</c>. Legacy
    /// mobiles are already converted at load time; this flag records the source
    /// format only.
    /// </summary>
    public bool NewFormat { get; set; }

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
