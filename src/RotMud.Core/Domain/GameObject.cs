using RotMud.Core.Flags;

namespace RotMud.Core.Domain;

/// <summary>
/// A live object instance: the runtime half of <c>obj_data</c> in
/// <c>rot14-src/src/merc.h</c>. Prototype data stays on
/// <see cref="Prototype"/>; the mutable <c>value[]</c> array and the container
/// links live here.
/// </summary>
/// <remarks>
/// <c>create_object</c> copies the prototype's <c>value[]</c> into the instance,
/// so doors, liquids, and containers can change without touching the prototype.
/// <see cref="NextContent"/> is overloaded exactly as in C: it walks room
/// contents, a character's carried list, or another object's contents depending
/// on <see cref="InRoom"/>, <see cref="CarriedBy"/>, or <see cref="InObject"/>.
/// </remarks>
public sealed class GameObject
{
    /// <summary>Wear slot value meaning "not worn", from <c>WEAR_NONE</c>.</summary>
    public const int WearNone = -1;

    /// <summary>Creates an object from its prototype, copying <c>value[]</c>.</summary>
    /// <param name="prototype">Object prototype to wrap.</param>
    /// <exception cref="ArgumentNullException"><paramref name="prototype"/> is null.</exception>
    public GameObject(ObjectData prototype)
    {
        ArgumentNullException.ThrowIfNull(prototype);

        Prototype = prototype;
        _value = new ObjectValueSet(prototype.Value);

        // create_object gives a jukebox a queue of nothing: all five values start at minus one,
        // so value[0] says the first song has not started and value[1] says nothing is
        // playing. Without this a box would read as playing song zero, line zero.
        if (prototype.ItemType == ItemTypes.Jukebox)
        {
            Value.AsSpan().Fill(-1);
        }
        Level = prototype.Level;
        Cost = prototype.Cost;
        Weight = prototype.Weight;
        ExtraFlags = prototype.ExtraFlags;
        WearFlags = prototype.WearFlags;
        Clan = prototype.Clan;
        Class = prototype.Class;
        ItemType = prototype.ItemType;
        Keywords = prototype.Name;
        ShortDescription = prototype.ShortDescription;
        Description = prototype.Description;
        WearLoc = WearNone;
    }

    /// <summary>Object prototype data from the area file.</summary>
    public ObjectData Prototype { get; }

    /// <summary>Object vnum.</summary>
    public int Vnum => Prototype.Vnum;

    /// <summary>
    /// Item type of this instance, matching <c>obj-&gt;item_type</c> and always copied from the
    /// prototype at creation.
    /// </summary>
    /// <remarks>
    /// Per instance because one case changes it: a death cry that cuts a food item from a body
    /// which is not edible reclassifies the part as trash before it hits the floor, which is
    /// what <c>death_cry</c> does with <c>FORM_EDIBLE</c>. Nothing else writes it, and the save
    /// document does not carry it yet, which is harmless while only ground objects are ever
    /// reclassified.
    /// </remarks>
    public int ItemType { get; set; }

    /// <summary>
    /// Keyword list used for target matching, matching <c>obj-&gt;name</c>.
    /// </summary>
    /// <remarks>
    /// Per instance because a corpse and a severed head are renamed after the character
    /// they came from, which is what makes <c>get head</c> work on the right body.
    /// </remarks>
    public string Keywords { get; set; }

    /// <summary>Short description shown in room and inventory lists, matching <c>obj-&gt;short_descr</c>.</summary>
    public string ShortDescription { get; set; }

    /// <summary>Long description shown when the room is described, matching <c>obj-&gt;description</c>.</summary>
    public string Description { get; set; }

    /// <summary>Weight in pounds, matching <c>obj-&gt;weight</c>. A pile of coins weighs what it holds.</summary>
    public int Weight { get; set; }

    /// <summary>
    /// Extra flags of this instance, matching <c>obj-&gt;extra_flags</c>.
    /// </summary>
    /// <remarks>
    /// Starts as a copy of the prototype's bits, so clearing one, as the death path does for
    /// <see cref="ExtraFlags.RotDeath"/> and <see cref="ExtraFlags.VisDeath"/>, never changes
    /// the prototype.
    /// </remarks>
    public ExtraFlags ExtraFlags { get; set; }

    /// <summary>
    /// Name of the player who owned this object when it became a corpse, or an empty string.
    /// </summary>
    /// <remarks>
    /// The loot rules compare this against a character's name, which is why it is stored as
    /// text rather than as a reference: the owner may not be online when the corpse is
    /// looted.
    /// </remarks>
    public string Owner { get; set; } = "";

    /// <summary>Name of the player who made the kill, used by the loot rules.</summary>
    public string Killer { get; set; } = "";

    /// <summary>Instance copy of the prototype's five value slots.</summary>
    /// <remarks>
    /// The slots live in the object itself as an <see cref="ObjectValueSet"/>. The ref return
    /// keeps the existing <c>item.Value[2] = ...</c> writes allocation free and source compatible.
    /// </remarks>
    public ref ObjectValueSet Value => ref _value;

    private ObjectValueSet _value;

    /// <summary>
    /// Level of this instance, matching <c>obj-&gt;level</c>.
    /// </summary>
    /// <remarks>
    /// Starts at the prototype's level, and a script or a grant can raise it, which is what
    /// <c>do_pack</c> does when it hands out level-5 supplies. Item type and the wear slots
    /// live on the prototype; this is the only per-instance number a wear check reads.
    /// </remarks>
    public int Level { get; set; }

    /// <summary>
    /// Value of this instance in silver, matching <c>obj-&gt;cost</c>.
    /// </summary>
    /// <remarks>
    /// A reset drops it to zero so a spawned object is worth nothing until a shop prices
    /// it, and the scavenger mobile judges its loot by this number.
    /// </remarks>
    public int Cost { get; set; }

    /// <summary>Remaining timer for decaying or forced objects, or 0.</summary>
    public int Timer { get; set; }

    /// <summary>
    /// Wear slots the object accepts, matching <c>obj-&gt;wear_flags</c>.
    /// </summary>
    /// <remarks>
    /// Per instance because the flag editor writes <c>obj-&gt;wear_flags</c> on the object in
    /// hand rather than on the prototype it came from.
    /// </remarks>
    public WearFlags WearFlags { get; set; }

    /// <summary>
    /// Clan that may use the object, matching <c>obj-&gt;clan</c>.
    /// </summary>
    /// <remarks>
    /// Per instance because <c>set obj clan</c> edits the object in hand, the way the source
    /// writes <c>obj-&gt;clan</c> rather than the prototype it came from.
    /// </remarks>
    public int Clan { get; set; }

    /// <summary>
    /// Guild that may use the object, matching <c>obj-&gt;class</c>.
    /// </summary>
    public int Class { get; set; }

    /// <summary>Wear slot, or <see cref="WearNone"/> when the object is not worn.</summary>
    public int WearLoc { get; set; }

    /// <summary>Whether the object has been enchanted.</summary>
    public bool Enchanted { get; set; }

    /// <summary>Per-instance extra descriptions, the <c>obj-&gt;extra_descr</c> list.</summary>
    /// <remarks>
    /// A prototype's extra descriptions live on <see cref="Prototype"/>; this list carries the
    /// ones an instance picked up while it was in play, which is the only way a sign written
    /// inside the game can hold text the area file never had.
    /// </remarks>
    public List<ExtraDescription> ExtraDescriptions { get; } = [];

    /// <summary>
    /// Affects laid on this instance by a spell, matching <c>obj-&gt;affected</c>.
    /// </summary>
    /// <remarks>
    /// A prototype's <see cref="ObjectData.Affects"/> are shared by every copy of the
    /// object; these belong to one sword. A bless or a curse lands here, which is why
    /// <see cref="Enchanted"/> exists as the switch that stops the prototype's list being
    /// applied twice on an object that has been enchanted.
    /// </remarks>
    public List<Affect> Affects { get; } = [];

    /// <summary>Head of the contained object list, linked through <see cref="NextContent"/> and <see cref="PrevContent"/>.</summary>
    public GameObject? Contains { get; set; }

    /// <summary>Next object in the containing list: room, character, or container.</summary>
    public GameObject? NextContent { get; set; }

    /// <summary>Previous object in the containing list: room, character, or container.</summary>
    public GameObject? PrevContent { get; set; }

    /// <summary>Next object in the world's live-object list.</summary>
    public GameObject? NextLive { get; set; }

    /// <summary>Previous object in the world's live-object list.</summary>
    public GameObject? PrevLive { get; set; }

    /// <summary>The live list that owns this object, or null when it is not tracked.</summary>
    internal LiveObjectList? LiveOwner { get; set; }

    /// <summary>Container this object sits inside, if any.</summary>
    public GameObject? InObject { get; set; }

    /// <summary>Furniture this object sits on, if any.</summary>
    public GameObject? On { get; set; }

    /// <summary>Character carrying this object, if any.</summary>
    public Character? CarriedBy { get; set; }

    /// <summary>Room containing this object, if any.</summary>
    public Room? InRoom { get; set; }

    /// <summary>Whether the object can be picked up, from <c>ITEM_TAKE</c>.</summary>
    public bool IsTakeable => (WearFlags & WearFlags.Take) != 0;

    /// <summary>How many objects sit directly inside this one as a container.</summary>
    /// <remarks>
    /// A count of the immediate contents only, which is the number <c>inventory</c> shows
    /// beside a container. Nested contents are not included.
    /// </remarks>
    public int ContentsCount
    {
        get
        {
            int count = 0;

            for (GameObject? item = Contains; item is not null; item = item.NextContent)
            {
                count++;
            }

            return count;
        }
    }

    /// <summary>Instances an object from its prototype.</summary>
    /// <param name="prototype">Object prototype to copy.</param>
    public static GameObject FromPrototype(ObjectData prototype) => new(prototype);

    /// <summary>
    /// Instances an object from its prototype at a requested level, the level half of
    /// <c>create_object</c> (<c>db.c:2317</c>).
    /// </summary>
    /// <param name="prototype">Object prototype to copy.</param>
    /// <param name="level">Level the caller asked for, which only an old-format record uses.</param>
    /// <returns>The new instance.</returns>
    /// <remarks>
    /// <para>
    /// <c>create_object</c> takes the level and uses it only when the prototype is old format:
    /// <c>pObjIndex-&gt;new_format</c> keeps its own level and the argument is ignored
    /// (<c>db.c:2335-2338</c>). Every record in a shipped area file is new format, so the only
    /// old-format prototypes are the ones OLC creates, which is why a builder's
    /// <c>load obj &lt;vnum&gt; &lt;level&gt;</c> lands where a copied record's would not.
    /// </para>
    /// <para>
    /// The rest of that function's old-format branch stays unported: the fuzzy cost
    /// (<c>db.c:2357-2361</c>) and the per-type value rolls for weapons, armor, scrolls,
    /// wands, staves, potions, pills, money, and containers (<c>db.c:2388-2452</c>). An
    /// OLC-created prototype is the only record that reaches them, and rolling its values at
    /// load would overwrite what the builder typed.
    /// </para>
    /// </remarks>
    public static GameObject Create(ObjectData prototype, int level)
    {
        GameObject item = new(prototype);

        if (!prototype.NewFormat)
        {
            item.Level = Math.Max(0, level);
        }

        return item;
    }

    /// <summary>
    /// How many characters are occupying this object as furniture, the
    /// <c>count_users</c> port (<c>handler.c:104</c>).
    /// </summary>    /// <returns>The number of characters in the room whose <see cref="Character.On"/> is this object.</returns>
    /// <remarks>
    /// Only characters in the object's own room are counted, and an object that is not on a
    /// floor counts nobody, which is the C guard: a chair carried in a pack has no occupants.
    /// </remarks>
    public int CountUsers()
    {
        if (InRoom is not Room room)
        {
            return 0;
        }

        int count = 0;

        for (Character? occupant = room.People; occupant is not null; occupant = occupant.NextInRoom)
        {
            if (ReferenceEquals(occupant.On, this))
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>
    /// Weight of this object including its contents, the <c>get_obj_weight</c> port.
    /// </summary>
    /// <remarks>
    /// A container's contents count at its <c>value[4]</c> percentage, which is how ROT
    /// models a weight-reducing pack; anything else counts contents in full.
    /// </remarks>
    public int TotalWeight
    {
        get
        {
            int weight = Weight;
            int multiplier = ItemType == ItemTypes.Container && Value.Length > 4 ? Value[4] : 100;

            for (GameObject? item = Contains; item is not null; item = item.NextContent)
            {
                weight += item.TotalWeight * multiplier / 100;
            }

            return weight;
        }
    }

    /// <summary>
    /// Weight of this object including everything it holds at full weight, the
    /// <c>get_true_weight</c> port (<c>handler.c:2668</c>).
    /// </summary>
    /// <remarks>
    /// This differs from <see cref="TotalWeight"/> in one place: a container's own weight
    /// multiplier is not applied to what it holds, so a weight-reducing pack still reports how
    /// heavy its contents really are. The <c>put</c> and <c>get</c> fit checks need that number
    /// rather than the discounted one.
    /// </remarks>
    public int TrueWeight
    {
        get
        {
            int weight = Weight;

            for (GameObject? item = Contains; item is not null; item = item.NextContent)
            {
                weight += item.TotalWeight;
            }

            return weight;
        }
    }

    /// <summary>
    /// How many inventory slots this object occupies, the <c>get_obj_number</c> port.
    /// </summary>
    /// <remarks>
    /// Containers, money, gems, jewellery, and pits cost nothing themselves, so a pack and
    /// its contents only count the items that are not containers.
    /// </remarks>
    public int TotalNumber
    {
        get
        {
            int number = ItemType is ItemTypes.Container
                or ItemTypes.Money
                or ItemTypes.Gem
                or ItemTypes.Jewelry
                or ItemTypes.Pit
                ? 0
                : 1;

            for (GameObject? item = Contains; item is not null; item = item.NextContent)
            {
                number += item.TotalNumber;
            }

            return number;
        }
    }

    /// <summary>Unlinks the object from whatever contains it.</summary>
    public void Detach()
    {
        InRoom?.RemoveObject(this);
        CarriedBy?.RemoveCarried(this);
        InObject?.RemoveContent(this);
    }

    /// <summary>Moves the object into a room, mirroring <c>obj_to_room</c>.</summary>
    /// <param name="room">Destination room.</param>
    /// <exception cref="ArgumentNullException"><paramref name="room"/> is null.</exception>
    public void MoveToRoom(Room room)
    {
        ArgumentNullException.ThrowIfNull(room);

        room.AddObject(this);
    }

    /// <summary>Moves the object into a character's inventory, mirroring <c>obj_to_char</c>.</summary>
    /// <param name="owner">Character that will carry the object.</param>
    /// <exception cref="ArgumentNullException"><paramref name="owner"/> is null.</exception>
    public void MoveToCharacter(Character owner)
    {
        ArgumentNullException.ThrowIfNull(owner);

        owner.AddCarried(this);
    }

    /// <summary>Moves the object into a container, mirroring <c>obj_to_obj</c>.</summary>
    /// <param name="container">Object that will contain it.</param>
    /// <returns>Whether the object moved; false when the move would create a cycle.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="container"/> is null.</exception>
    public bool MoveInto(GameObject container)
    {
        ArgumentNullException.ThrowIfNull(container);

        return container.AddContent(this);
    }

    /// <summary>Adds a contained object at the head of the contents list.</summary>
    /// <param name="item">Detached object.</param>
    /// <returns>Whether the object moved; false when the move would create a cycle.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is null.</exception>
    /// <remarks>
    /// A container may not be put inside itself or inside one of its own descendants. The source
    /// has no such guard, so a cycle reachable through a script or a builder reset would make
    /// <see cref="TotalWeight"/>, <see cref="TrueWeight"/>, and <see cref="TotalNumber"/> recurse until
    /// the stack ends the process.
    /// </remarks>
    public bool AddContent(GameObject item)
    {
        ArgumentNullException.ThrowIfNull(item);

        if (ReferenceEquals(item, this) || IsAncestor(item))
        {
            return false;
        }

        item.Detach();
        GameObject? head = Contains;
        item.NextContent = head;
        item.PrevContent = null;

        if (head is not null)
        {
            head.PrevContent = item;
        }

        Contains = item;
        item.InObject = this;
        return true;
    }

    /// <summary>Whether <paramref name="item"/> contains this object, directly or indirectly.</summary>
    /// <param name="item">Candidate container.</param>
    /// <returns>Whether walking outwards from this object reaches <paramref name="item"/>.</returns>
    private bool IsAncestor(GameObject item)
    {
        for (GameObject? parent = InObject; parent is not null; parent = parent.InObject)
        {
            if (ReferenceEquals(parent, item))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Removes a contained object.</summary>
    /// <param name="item">Object currently inside this container.</param>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is null.</exception>
    public void RemoveContent(GameObject item)
    {
        ArgumentNullException.ThrowIfNull(item);

        if (!ReferenceEquals(item.InObject, this))
        {
            return;
        }

        if (item.PrevContent is GameObject previous)
        {
            previous.NextContent = item.NextContent;
        }
        else
        {
            Contains = item.NextContent;
        }

        if (item.NextContent is GameObject next)
        {
            next.PrevContent = item.PrevContent;
        }

        item.NextContent = null;
        item.PrevContent = null;
        item.InObject = null;
    }
}
