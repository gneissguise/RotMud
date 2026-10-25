using RotMud.Core.Flags;

namespace RotMud.Core.Domain;

/// <summary>
/// A live object instance: the runtime half of <c>obj_data</c> in
/// <c>ROT1_4Src/src/merc.h</c>. Prototype data stays on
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
        Value = (int[])prototype.Value.Clone();
        WearLoc = WearNone;
    }

    /// <summary>Object prototype data from the area file.</summary>
    public ObjectData Prototype { get; }

    /// <summary>Object vnum.</summary>
    public int Vnum => Prototype.Vnum;

    /// <summary>Short description shown in room and inventory lists.</summary>
    public string ShortDescription => Prototype.ShortDescription;

    /// <summary>Instance copy of the prototype's five value slots.</summary>
    public int[] Value { get; }

    /// <summary>Remaining timer for decaying or forced objects, or 0.</summary>
    public int Timer { get; set; }

    /// <summary>Wear slot, or <see cref="WearNone"/> when the object is not worn.</summary>
    public int WearLoc { get; set; }

    /// <summary>Whether the object has been enchanted.</summary>
    public bool Enchanted { get; set; }

    /// <summary>Head of the contained object list, linked through <see cref="NextContent"/>.</summary>
    public GameObject? Contains { get; set; }

    /// <summary>Next object in the containing list: room, character, or container.</summary>
    public GameObject? NextContent { get; set; }

    /// <summary>Container this object sits inside, if any.</summary>
    public GameObject? InObject { get; set; }

    /// <summary>Furniture this object sits on, if any.</summary>
    public GameObject? On { get; set; }

    /// <summary>Character carrying this object, if any.</summary>
    public Character? CarriedBy { get; set; }

    /// <summary>Room containing this object, if any.</summary>
    public Room? InRoom { get; set; }

    /// <summary>Whether the object can be picked up, from <c>ITEM_TAKE</c>.</summary>
    public bool IsTakeable => (Prototype.WearFlags & WearFlags.Take) != 0;

    /// <summary>Instances an object from its prototype.</summary>
    /// <param name="prototype">Object prototype to copy.</param>
    public static GameObject FromPrototype(ObjectData prototype) => new(prototype);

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
    /// <exception cref="ArgumentNullException"><paramref name="container"/> is null.</exception>
    public void MoveInto(GameObject container)
    {
        ArgumentNullException.ThrowIfNull(container);

        container.AddContent(this);
    }

    /// <summary>Adds a contained object at the head of the contents list.</summary>
    /// <param name="item">Detached object.</param>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is null.</exception>
    public void AddContent(GameObject item)
    {
        ArgumentNullException.ThrowIfNull(item);

        item.Detach();
        item.NextContent = Contains;
        Contains = item;
        item.InObject = this;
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

        if (ReferenceEquals(Contains, item))
        {
            Contains = item.NextContent;
        }
        else
        {
            GameObject? previous = Contains;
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
        item.InObject = null;
    }
}
