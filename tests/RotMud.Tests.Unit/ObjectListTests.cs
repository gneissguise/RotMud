// Ported from RoT 1.4 (rot14-src/src/act_info.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Interp;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests.Unit;

/// <summary>
/// The object list printer behind <c>inventory</c>: the decorations of
/// <c>format_obj_to_char</c> (<c>act_info.c:129</c>) and the coalescing of
/// <c>show_list_to_char</c> (<c>act_info.c:184</c>).
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class ObjectListTests
{
    /// <summary>The compact object bracket with every slot still on its dot.</summary>
    private static readonly string EmptyBracket = "{x[{y.{R.{B.{M.{Y.{W.{G.{x]";

    [Fact]
    public void Inventory_ListsACarriedObjectPlainly()
    {
        Fixture f = Setup();
        f.Carry("sword");

        string text = f.Run();

        Assert.Contains("You are carrying:\na sword\n", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Inventory_MarksAGlowingObject()
    {
        Fixture f = Setup();
        f.Carry("sword", ExtraFlags.Glow);

        string text = f.Run();

        Assert.Contains(Bracket(17, 'G') + " a sword", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Inventory_SpellsTheMarkersOutForALongComm()
    {
        Fixture f = Setup();
        f.Viewer.Comm |= CommFlags.Long;
        f.Carry("sword", ExtraFlags.Glow | ExtraFlags.Hum);

        string text = f.Run();

        Assert.Contains("({YGlowing{x)({yHumming{x) a sword", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Inventory_HidesAnEvilAuraFromAViewerWithoutDetection()
    {
        Fixture f = Setup();
        f.Viewer.Comm |= CommFlags.Long;
        f.Carry("sword", ExtraFlags.Evil);

        string without = f.Run();

        f.Viewer.AffectedBy |= AffectedBy.DetectEvil;
        string with = f.Run();

        Assert.DoesNotContain("Red Aura", without, StringComparison.Ordinal);
        Assert.Contains("({RRed Aura{x) a sword", with, StringComparison.Ordinal);
    }

    [Fact]
    public void Inventory_SaysNothingWhenTheListIsEmpty()
    {
        Fixture f = Setup();

        Assert.Contains("You are carrying:\nNothing.\n", f.Run(), StringComparison.Ordinal);
    }

    [Fact]
    public void Inventory_MergesIdenticalObjectsForACombiningViewer()
    {
        Fixture f = Setup();
        f.Viewer.Comm |= CommFlags.Combine;
        f.Carry("sword");
        f.Carry("sword");

        string text = f.Run();

        Assert.Contains("( 2) a sword", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Inventory_RepeatsIdenticalObjectsWithoutCombining()
    {
        Fixture f = Setup();
        f.Carry("sword");
        f.Carry("sword");

        string text = f.Run();

        Assert.Equal(2, CountOf(text, "a sword"));
        Assert.DoesNotContain("( 2)", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Inventory_LeavesWornObjectsOut()
    {
        Fixture f = Setup();
        GameObject vest = f.Carry("vest leather", ExtraFlags.None, WearFlags.Take | WearFlags.WearBody);

        Assert.True(f.Viewer.Wear(vest, WearSlots.Body));

        Assert.DoesNotContain("a vest leather", f.Run(), StringComparison.Ordinal);
    }

    [Fact]
    public void Inventory_LeavesInvisibleObjectsOut()
    {
        Fixture f = Setup();
        f.Carry("sword", ExtraFlags.Invis);

        string hidden = f.Run();

        f.Viewer.AffectedBy |= AffectedBy.DetectInvis;
        string seen = f.Run();

        Assert.DoesNotContain("a sword", hidden, StringComparison.Ordinal);
        Assert.Contains("a sword", seen, StringComparison.Ordinal);
    }

    [Fact]
    public void Inventory_LeavesObjectsWithoutADescriptionOut()
    {
        Fixture f = Setup();
        f.Carry("sword", described: false);

        // format_obj_to_char rejects an object with no long description even when it is only
        // asked for the short one, so the line never appears.
        Assert.Contains("Nothing.", f.Run(), StringComparison.Ordinal);
    }

    private static Fixture Setup()
    {
        MudWorld world = CommandFixtures.CreateWorld(
            CommandFixtures.CreateRoomData(3001, "The Square", "A wide square.\n\r"));

        Room room = world.GetRoom(3001)!;
        Character viewer = CommandFixtures.CreatePlayer(world, "Tester", room);

        return new Fixture(world, viewer);
    }

    private static int CountOf(string text, string needle)
    {
        int count = 0;
        int index = 0;

        while ((index = text.IndexOf(needle, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += needle.Length;
        }

        return count;
    }

    private static string Bracket(int index, char letter)
    {
        char[] bracket = EmptyBracket.ToCharArray();
        bracket[index] = letter;
        return new string(bracket);
    }

    private sealed class Fixture(MudWorld world, Character viewer)
    {
        private int _nextVnum = 5900;

        public MudWorld World { get; } = world;

        public Character Viewer { get; } = viewer;

        public RecordingSink Sink { get; } = new();

        public string Run()
        {
            CommandContext context = new(Viewer, World, Sink);
            new Interpreter().Execute(context, "inventory");
            return Sink.Text;
        }

        /// <summary>Registers and spawns an object, then hands it to the viewer.</summary>
        public GameObject Carry(
            string name,
            ExtraFlags extra = ExtraFlags.None,
            WearFlags wear = WearFlags.Take,
            bool described = true)
        {
            ObjectData prototype = new()
            {
                Vnum = _nextVnum++,
                Name = name,
                ShortDescription = "a " + name,
                Description = described ? "A " + name + " lies here." : "",
                ItemType = ItemTypes.Clothing,
                WearFlags = wear,
                ExtraFlags = extra,
                Value = new int[ObjectData.ValueCount],
            };

            World.AddObjectPrototype(prototype);

            GameObject item = GameObject.FromPrototype(prototype);

            World.AddGameObject(item);
            Viewer.AddCarried(item);

            return item;
        }
    }
}
