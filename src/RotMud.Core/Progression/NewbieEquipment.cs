using RotMud.Core.Domain;

namespace RotMud.Core.Progression;

/// <summary>
/// The survival pack, the map objects, and the school room that <c>nanny</c> gives a
/// brand new character (<c>comm.c:2595-2620</c>, with the contents built by
/// <c>do_pack</c> at <c>act_wiz.c:5774</c>).
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// Every object is resolved through the world's prototype index, so a world that does
/// not carry the area file with that vnum simply gets nothing instead of a crash. The
/// pack contents are the same vnums in the same quantities as the C loop.
/// </para>
/// <para>
/// The pack and its supplies are stamped with <see cref="SupplyLevel"/>, which is what the
/// C loop does before each <c>obj_to_obj</c>. Everything the character carries is written to
/// the save document, so the pack survives a relog and is rebuilt from the object index.
/// </para>
/// </remarks>
public static class NewbieEquipment
{
    /// <summary><c>ROOM_VNUM_SCHOOL</c>: where a new character starts.</summary>
    public const int SchoolRoomVnum = 3700;

    /// <summary><c>OBJ_VNUM_SURVIVAL_PACK</c>.</summary>
    public const int SurvivalPackVnum = 1203;

    /// <summary>Level <c>do_pack</c> stamps on the pack and every supply in it.</summary>
    public const int SupplyLevel = 5;

    // The do_pack contents list: vnum and how many of each, in the source's order.
    private static readonly (int Vnum, int Count)[] SurvivalContents =
    [
        (1304, 7), // OBJ_VNUM_SURVIVAL_A
        (1507, 2), // B
        (3023, 1), // C
        (3072, 1), // D
        (3076, 1), // E
        (3077, 1), // F
        (3097, 1), // G
        (3111, 1), // H
        (3112, 1), // I
        (3113, 1), // J
        (3162, 1), // K
        (3351, 1), // L
        (3357, 1), // M
        (3362, 1), // N
        (3504, 2), // O
        (5232, 1), // P
        (5318, 1), // Q
        (6601, 2), // R
        (7800, 1), // S
        (7801, 1), // T
        (7802, 2), // U
        (7803, 2), // V
        (9222, 1), // W
        (9224, 1), // X
    ];

    /// <summary>The three map objects handed out beside the pack.</summary>
    public static ReadOnlySpan<int> MapVnums => [3162, 3163, 3169];

    /// <summary>
    /// Whether a character may receive a pack, the <c>can_pack</c> test. Above hero
    /// level there is no limit, and a character without a pack may always receive one.
    /// </summary>
    /// <param name="character">Character to test.</param>
    /// <returns>Whether the pack can be given.</returns>
    public static bool CanPack(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);

        if (character.Level > Levels.Hero)
        {
            return true;
        }

        for (GameObject? item = character.Carrying; item is not null; item = item.NextContent)
        {
            if (item.Vnum == SurvivalPackVnum)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Gives a character the survival pack and its contents.
    /// </summary>
    /// <param name="world">World owning the prototypes and the object list.</param>
    /// <param name="character">Character receiving the pack.</param>
    /// <returns>The pack, or null when the world has no pack prototype.</returns>
    public static GameObject? GiveSurvivalPack(MudWorld world, Character character)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(character);

        if (world.GetObjectPrototype(SurvivalPackVnum) is not ObjectData packPrototype)
        {
            return null;
        }

        GameObject pack = Spawn(world, packPrototype);
        pack.Level = SupplyLevel;

        foreach ((int vnum, int count) in SurvivalContents)
        {
            if (world.GetObjectPrototype(vnum) is not ObjectData prototype)
            {
                continue;
            }

            for (int index = 0; index < count; index++)
            {
                GameObject supply = Spawn(world, prototype);
                supply.Level = SupplyLevel;
                pack.AddContent(supply);
            }
        }

        character.AddCarried(pack);
        return pack;
    }

    /// <summary>Gives a character the three map objects.</summary>
    /// <param name="world">World owning the prototypes.</param>
    /// <param name="character">Character receiving the maps.</param>
    public static void GiveMaps(MudWorld world, Character character)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(character);

        foreach (int vnum in MapVnums)
        {
            if (world.GetObjectPrototype(vnum) is ObjectData prototype)
            {
                character.AddCarried(Spawn(world, prototype));
            }
        }
    }

    /// <summary>
    /// Gives a new character everything <c>nanny</c> hands out before the first look.
    /// </summary>
    /// <param name="world">World owning the prototypes.</param>
    /// <param name="character">Character entering play for the first time.</param>
    /// <returns>The pack, or null when the world has no pack prototype or the character already carries one.</returns>
    public static GameObject? GiveStartingEquipment(MudWorld world, Character character)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(character);

        GameObject? pack = CanPack(character) ? GiveSurvivalPack(world, character) : null;
        GiveMaps(world, character);

        return pack;
    }

    private static GameObject Spawn(MudWorld world, ObjectData prototype)
    {
        GameObject item = GameObject.FromPrototype(prototype);
        world.AddGameObject(item);
        return item;
    }
}
