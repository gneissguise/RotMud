using RotMud.Core.Dice;
using RotMud.Core.Flags;
using RotMud.Core.Money;

namespace RotMud.Core.Domain;

/// <summary>
/// A live character: either a player avatar or an instanced mobile. Mirrors the
/// runtime half of <c>char_data</c> in <c>ROT1_4Src/src/merc.h</c>.
/// </summary>
/// <remarks>
/// <para>
/// Characters form cyclic object graphs on purpose. <see cref="Fighting"/> points
/// back at the opponent, <see cref="InRoom"/> pairs with <see cref="Room.People"/>
/// through <see cref="NextInRoom"/>, and <see cref="Leader"/> pairs with followers
/// found by scanning the character list, because ROT has no <c>follower</c> field.
/// The managed garbage collector reclaims these cycles, which is why the engine
/// does not need arena indexing or reference counting.
/// </para>
/// <para>
/// Only the pulse thread mutates a character. Nothing here is thread safe.
/// </para>
/// </remarks>
public sealed class Character
{
    private Vitals _vitals;

    /// <summary>Creates an empty character shell.</summary>
    /// <param name="id">Unique runtime identifier.</param>
    /// <param name="name">Keyword list used for target matching.</param>
    public Character(long id, string name)
    {
        Id = id;
        Name = name;
        _vitals = Vitals.CreateDefault();
    }

    /// <summary>Unique runtime identifier.</summary>
    public long Id { get; }

    /// <summary>Keyword list used for target matching, from <c>char_data.name</c>.</summary>
    public string Name { get; set; }

    /// <summary>Short description shown in room lists.</summary>
    public string ShortDescription { get; set; } = "";

    /// <summary>Long description shown when the room is described.</summary>
    public string LongDescription { get; set; } = "";

    /// <summary>Description shown by <c>look &lt;character&gt;</c>.</summary>
    public string Description { get; set; } = "";

    /// <summary>Current level.</summary>
    public int Level { get; set; }

    /// <summary>Administrative trust level, separate from <see cref="Level"/>.</summary>
    public int Trust { get; set; }

    /// <summary>Sex, using the numeric table from <c>AreaLookups</c>.</summary>
    public int Sex { get; set; }

    /// <summary>Class index, from 0 to <c>MAX_CLASS - 1</c>.</summary>
    public int Class { get; set; }

    /// <summary>Race index.</summary>
    public int Race { get; set; }

    /// <summary>Position, from <c>POS_DEAD</c> (0) to <c>POS_STANDING</c> (8).</summary>
    public int Position { get; set; }

    /// <summary>
    /// The shared <c>act</c> bitfield. NPCs read <see cref="ActFlags"/> bits and
    /// players read <c>PLR_*</c> bits from the same word, selected by
    /// <see cref="IsNpc"/>.
    /// </summary>
    public ActFlags Act { get; set; }

    /// <summary>The <c>affected_by</c> vector.</summary>
    public AffectedBy AffectedBy { get; set; }

    /// <summary>The <c>shielded_by</c> vector, including sanctuary.</summary>
    public ShieldFlags ShieldedBy { get; set; }

    /// <summary>Purse carried by the character.</summary>
    public Currency Currency { get; set; }

    /// <summary>The <c>comm</c> bitfield, which gates prompt, compact, and colour behaviour.</summary>
    public CommFlags Comm { get; set; }

    /// <summary>
    /// The player's configured prompt template. Empty selects the default
    /// <c>&lt;%hhp %mm %vmv&gt; </c> form.
    /// </summary>
    public string Prompt { get; set; } = "";

    /// <summary>Text appended after every prompt, matching <c>ch-&gt;prefix</c>.</summary>
    public string Prefix { get; set; } = "";

    /// <summary>Experience points, matching <c>ch-&gt;exp</c>.</summary>
    public long Experience { get; set; }

    /// <summary>Stored colour selection, where 0 leaves the terminal default.</summary>
    public byte Color { get; set; }

    /// <summary>Hit, mana, move, and the stun counter.</summary>
    /// <remarks>
    /// Returned by reference so the pulse loop can adjust a vital without copying
    /// the struct out and back, matching the way the C engine writes through
    /// <c>ch-&gt;hit</c>.
    /// </remarks>
    public ref Vitals Vitals => ref _vitals;

    /// <summary>Alignment, from -1000 (evil) to 1000 (good).</summary>
    public int Alignment { get; set; }

    /// <summary>Accuracy modifier applied to each attack roll.</summary>
    public int HitRoll { get; set; }

    /// <summary>Damage modifier applied to each successful hit.</summary>
    public int DamRoll { get; set; }

    /// <summary>Damage dice rolled for each successful hit.</summary>
    public DiceRoll Damage { get; set; }

    /// <summary>Attack type index, from the <c>AreaLookups</c> attack table.</summary>
    public int DamageType { get; set; }

    /// <summary>Four armour class slots, copied from the prototype.</summary>
    public int[] ArmorClass { get; set; } = new int[MobileData.ArmorClassCount];

    /// <summary>Offensive skill flags, copied from the prototype.</summary>
    public OffenseFlags Offense { get; set; }

    /// <summary>Immunity flags, copied from the prototype.</summary>
    public ImmunityFlags Immunity { get; set; }

    /// <summary>Resistance flags, copied from the prototype.</summary>
    public ResistanceFlags Resistance { get; set; }

    /// <summary>Vulnerability flags, copied from the prototype.</summary>
    public VulnerabilityFlags Vulnerability { get; set; }

    /// <summary>Body form flags, copied from the prototype.</summary>
    public FormFlags Form { get; set; }

    /// <summary>Body part flags, copied from the prototype.</summary>
    public PartFlags Parts { get; set; }

    /// <summary>Size index, copied from the prototype.</summary>
    public int Size { get; set; }

    /// <summary>Material name, copied from the prototype.</summary>
    public string Material { get; set; } = "none";

    /// <summary>Group index used by group combat accounting.</summary>
    public int Group { get; set; }

    /// <summary>Position restored when the character stops fighting.</summary>
    public int DefaultPosition { get; set; } = Positions.Standing;

    /// <summary>Prototype this instance was created from, or null for a player.</summary>
    public MobileData? Prototype { get; init; }

    /// <summary>Current opponent, or null when not fighting.</summary>
    public Character? Fighting { get; set; }

    /// <summary>Charm or summon master.</summary>
    public Character? Master { get; set; }

    /// <summary>The character this one follows, if any.</summary>
    public Character? Leader { get; set; }

    /// <summary>Charmed pet, if any.</summary>
    public Character? Pet { get; set; }

    /// <summary>Last character this one replied to with <c>reply</c>.</summary>
    public Character? Reply { get; set; }

    /// <summary>Next character in the containing room's <see cref="Room.People"/> list.</summary>
    public Character? NextInRoom { get; set; }

    /// <summary>Room currently occupied, or null when nowhere or inside an object.</summary>
    public Room? InRoom { get; set; }

    /// <summary>Room occupied before the last move, used by recall and teleport.</summary>
    public Room? WasInRoom { get; set; }

    /// <summary>Head of the carried object list, linked through <see cref="GameObject.NextContent"/>.</summary>
    public GameObject? Carrying { get; set; }

    /// <summary>Furniture currently occupied.</summary>
    public GameObject? On { get; set; }

    /// <summary>Area that contains the current room.</summary>
    public Area? Zone { get; set; }

    /// <summary>Whether the shared <c>act</c> word selects NPC semantics.</summary>
    public bool IsNpc => (Act & ActFlags.IsNpc) != 0;

    /// <summary>
    /// Instances a mobile from its prototype, following the new-format branch of
    /// <c>create_mobile</c> (<c>db.c:2033</c>). Hit and mana maxima are rolled
    /// from the prototype dice and current values start full; movement stays at
    /// the <c>new_char</c> default of 100 because mobiles carry no move dice.
    /// </summary>
    /// <param name="prototype">Mobile prototype to copy.</param>
    /// <param name="id">Unique runtime identifier for the new instance.</param>
    /// <param name="random">Generator used for the hit and mana rolls, seeded in tests.</param>
    /// <returns>A character that is not yet placed in a room.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="prototype"/> is null.</exception>
    public static Character FromPrototype(MobileData prototype, long id, Random? random = null)
    {
        ArgumentNullException.ThrowIfNull(prototype);
        random ??= Random.Shared;

        short maxHit = RollVital(prototype.Hit, random);
        short maxMana = RollVital(prototype.Mana, random);

        Vitals vitals = Vitals.CreateDefault();
        vitals.MaxHit = maxHit;
        vitals.Hit = maxHit;
        vitals.MaxMana = maxMana;
        vitals.Mana = maxMana;

        Character character = new(id, prototype.PlayerName)
        {
            Prototype = prototype,
            ShortDescription = prototype.ShortDescription,
            LongDescription = prototype.LongDescription,
            Description = prototype.Description,
            Level = prototype.Level,
            Sex = prototype.Sex == 3 ? random.Next(1, 3) : prototype.Sex,
            Race = prototype.Race,
            Group = prototype.Group,
            Position = prototype.StartPosition,
            DefaultPosition = prototype.DefaultPosition,
            Act = prototype.Act,
            AffectedBy = prototype.AffectedBy,
            ShieldedBy = prototype.ShieldedBy,
            Alignment = prototype.Alignment,
            HitRoll = prototype.HitRoll,
            DamRoll = prototype.Damage.Bonus,
            Damage = prototype.Damage,
            DamageType = prototype.DamageType == 0 ? RollDamageType(random) : prototype.DamageType,
            ArmorClass = (int[])prototype.ArmorClass.Clone(),
            Offense = prototype.Offense,
            Immunity = prototype.Immunity,
            Resistance = prototype.Resistance,
            Vulnerability = prototype.Vulnerability,
            Form = prototype.Form,
            Parts = prototype.Parts,
            Size = prototype.Size,
            Material = prototype.Material,
            Currency = Currency.Zero,
        };

        character.Vitals = vitals;
        return character;
    }

    /// <summary>Links a carried object, mirroring <c>obj_to_char</c>.</summary>
    /// <param name="item">Detached object to carry.</param>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is null.</exception>
    public void AddCarried(GameObject item)
    {
        ArgumentNullException.ThrowIfNull(item);

        item.NextContent = Carrying;
        Carrying = item;
        item.CarriedBy = this;
    }

    /// <summary>Unlinks a carried object.</summary>
    /// <param name="item">Object currently carried by this character.</param>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is null.</exception>
    public void RemoveCarried(GameObject item)
    {
        ArgumentNullException.ThrowIfNull(item);

        if (!ReferenceEquals(item.CarriedBy, this))
        {
            return;
        }

        if (ReferenceEquals(Carrying, item))
        {
            Carrying = item.NextContent;
        }
        else
        {
            GameObject? previous = Carrying;
            while (previous is not null && !ReferenceEquals(previous.NextContent, item))
            {
                previous = previous.NextContent;
            }

            if (previous is not null)
            {
                previous.NextContent = item.NextContent;
            }
        }

        item.NextContent = null;
        item.CarriedBy = null;
    }

    /// <summary>Moves the character into a room, mirroring <c>char_to_room</c>.</summary>
    /// <param name="room">Destination room.</param>
    /// <exception cref="ArgumentNullException"><paramref name="room"/> is null.</exception>
    public void MoveToRoom(Room room)
    {
        ArgumentNullException.ThrowIfNull(room);

        room.AddCharacter(this);
    }

    /// <summary>Removes the character from its room, mirroring <c>char_from_room</c>.</summary>
    public void LeaveRoom() => InRoom?.RemoveCharacter(this);

    /// <summary>
    /// Starts a fight, mirroring <c>set_fighting</c> (<c>fight.c:2332</c>): refuse
    /// when already fighting, take the fighting position, and clear the stun
    /// counter.
    /// </summary>
    /// <param name="victim">Opponent.</param>
    /// <returns><see langword="false"/> when this character was already fighting.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="victim"/> is null.</exception>
    public bool StartFighting(Character victim)
    {
        ArgumentNullException.ThrowIfNull(victim);

        if (Fighting is not null)
        {
            return false;
        }

        Fighting = victim;
        Position = Positions.Fighting;
        Vitals.Stun = 0;
        return true;
    }

    /// <summary>
    /// Stops fighting from this side, following the per-character half of
    /// <c>stop_fighting</c> (<c>fight.c:2350</c>): clear the opponent, restore the
    /// default position, and clear the stun counter. Clearing the opponent's
    /// back-reference is the combat handler's job in a later phase.
    /// </summary>
    public void StopFighting()
    {
        Fighting = null;
        Position = IsNpc ? DefaultPosition : Positions.Standing;
        Vitals.Stun = 0;
    }

    private static short RollVital(DiceRoll dice, Random random)
    {
        int rolled = dice.Roll(random);
        return (short)Math.Clamp(rolled, Vitals.MinValue, Vitals.MaxValue);
    }

    /// <summary>
    /// Picks the attack type used when a prototype declares none, from the
    /// <c>number_range(1,3)</c> switch in <c>create_mobile</c>: slash, pound, or
    /// pierce.
    /// </summary>
    private static int RollDamageType(Random random) => random.Next(1, 4) switch
    {
        1 => 3,
        2 => 7,
        _ => 11,
    };
}
