using RotMud.Core.Flags;

namespace RotMud.Core.Domain;

/// <summary>
/// A live room: the runtime half of <c>room_index_data</c> in
/// <c>rot14-src/src/merc.h</c>. Prototype data stays on
/// <see cref="Prototype"/>; occupancy and exit targets live here.
/// </summary>
/// <remarks>
/// <see cref="Flags"/> is a mutable copy of the prototype flags because
/// <c>fix_exits</c> (<c>db.c:1524</c>) adds <c>ROOM_NO_MOB</c> to rooms with no
/// usable exits, and later phases toggle light and law bits at runtime.
/// </remarks>
public sealed class Room
{
    /// <summary>Creates a room from its prototype.</summary>
    /// <param name="prototype">Room prototype to wrap.</param>
    /// <exception cref="ArgumentNullException"><paramref name="prototype"/> is null.</exception>
    public Room(RoomData prototype)
    {
        ArgumentNullException.ThrowIfNull(prototype);

        Prototype = prototype;
        Flags = prototype.Flags;
    }

    /// <summary>Room prototype data from the area file.</summary>
    public RoomData Prototype { get; }

    /// <summary>Room vnum.</summary>
    public int Vnum => Prototype.Vnum;

    /// <summary>Room name, from the prototype.</summary>
    public string Name => Prototype.Name;

    /// <summary>Area that owns this room. Set by world assembly.</summary>
    public Area? Area { get; set; }

    /// <summary>Mutable room flags, seeded from the prototype.</summary>
    public RoomFlags Flags { get; set; }

    /// <summary>
    /// Runtime light count, matching <c>room_index_data.light</c>. Anything above
    /// zero keeps the room lit regardless of sector and time of day. Nothing
    /// writes it until the lighting and weather phase.
    /// </summary>
    public int Light { get; set; }

    /// <summary>Head of the character list, linked through <see cref="Character.NextInRoom"/> and <see cref="Character.PrevInRoom"/>.</summary>
    public Character? People { get; set; }

    /// <summary>Head of the object list, linked through <see cref="GameObject.NextContent"/> and <see cref="GameObject.PrevContent"/>.</summary>
    public GameObject? Contents { get; set; }

    /// <summary>Number of characters linked into the room.</summary>
    /// <remarks>Walks the linked list; it is a snapshot helper, not a cached count.</remarks>
    public int CharacterCount
    {
        get
        {
            int count = 0;

            for (Character? current = People; current is not null; current = current.NextInRoom)
            {
                count++;
            }

            return count;
        }
    }

    /// <summary>Copies the room's character list into a caller-supplied buffer.</summary>
    /// <remarks>Preserves the <see cref="People"/> list order and stops at the buffer's length.</remarks>
    /// <param name="destination">Destination buffer, sized by <see cref="CharacterCount"/>.</param>
    /// <returns>Number of characters copied.</returns>
    public int CopyCharacters(Span<Character> destination)
    {
        int count = 0;

        for (Character? current = People;
            current is not null && count < destination.Length;
            current = current.NextInRoom)
        {
            destination[count++] = current;
        }

        return count;
    }

    /// <summary>
    /// Resolved exits, indexed by direction from 0 to 11. Entries stay null where
    /// the area file declares no exit, and <see cref="Exit.ToRoom"/> is null when
    /// the target vnum does not resolve.
    /// </summary>
    /// <remarks>
    /// The slots live in the room itself as an <see cref="ExitSet"/>. The ref return keeps the
    /// world assembler and the OLC able to replace one direction without copying the room.
    /// </remarks>
    public ref ExitSet Exits => ref _exits;

    private ExitSet _exits;

    /// <summary>Adds a character at the head of the room list, mirroring <c>char_to_room</c>.</summary>
    /// <param name="character">Detached character.</param>
    /// <exception cref="ArgumentNullException"><paramref name="character"/> is null.</exception>
    public void AddCharacter(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);

        if (ReferenceEquals(character.InRoom, this))
        {
            return;
        }

        character.InRoom?.RemoveCharacter(character);
        Character? head = People;
        character.NextInRoom = head;
        character.PrevInRoom = null;

        if (head is not null)
        {
            head.PrevInRoom = character;
        }

        People = character;
        character.InRoom = this;
        character.Zone = Area;

        // char_to_room counts the light the character carries in. Without this, a torch lit
        // in one room and carried west leaves that room's count behind and the new room dark.
        if (HasLitLight(character))
        {
            Light++;
        }

        // char_to_room counts players per area and wakes the area up; area_update reads
        // both numbers to decide when a reset is safe.
        if (!character.IsNpc && Area is not null)
        {
            Area.PlayerCount++;
            Area.IsEmpty = false;
        }
    }

    /// <summary>Removes a character from the room list, mirroring <c>char_from_room</c>.</summary>
    /// <param name="character">Character currently in this room.</param>
    /// <exception cref="ArgumentNullException"><paramref name="character"/> is null.</exception>
    public void RemoveCharacter(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);

        if (!ReferenceEquals(character.InRoom, this))
        {
            return;
        }

        // char_from_room hands back the light the character was carrying.
        if (HasLitLight(character) && Light > 0)
        {
            Light--;
        }

        if (character.PrevInRoom is Character previous)
        {
            previous.NextInRoom = character.NextInRoom;
        }
        else
        {
            People = character.NextInRoom;
        }

        if (character.NextInRoom is Character next)
        {
            next.PrevInRoom = character.PrevInRoom;
        }

        character.WasInRoom = this;
        character.NextInRoom = null;
        character.PrevInRoom = null;
        character.InRoom = null;

        if (!character.IsNpc && Area is not null && Area.PlayerCount > 0)
        {
            Area.PlayerCount--;
        }
    }

    /// <summary>Whether the character has a burning light in the light slot.</summary>
    /// <param name="character">Character to test.</param>
    /// <returns>True when the equipped light is lit.</returns>
    private static bool HasLitLight(Character character) =>
        character.GetEquipment(WearSlots.Light) is { ItemType: ItemTypes.Light } light
        && light.Value[2] != 0;

    /// <summary>Adds an object at the head of the room list, mirroring <c>obj_to_room</c>.</summary>
    /// <param name="item">Detached object.</param>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is null.</exception>
    public void AddObject(GameObject item)
    {
        ArgumentNullException.ThrowIfNull(item);

        item.Detach();
        GameObject? head = Contents;
        item.NextContent = head;
        item.PrevContent = null;

        if (head is not null)
        {
            head.PrevContent = item;
        }

        Contents = item;
        item.InRoom = this;
    }

    /// <summary>Removes an object from the room list.</summary>
    /// <param name="item">Object currently in this room.</param>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is null.</exception>
    public void RemoveObject(GameObject item)
    {
        ArgumentNullException.ThrowIfNull(item);

        if (!ReferenceEquals(item.InRoom, this))
        {
            return;
        }

        if (item.PrevContent is GameObject previous)
        {
            previous.NextContent = item.NextContent;
        }
        else
        {
            Contents = item.NextContent;
        }

        if (item.NextContent is GameObject next)
        {
            next.PrevContent = item.PrevContent;
        }

        item.NextContent = null;
        item.PrevContent = null;
        item.InRoom = null;
    }
}
