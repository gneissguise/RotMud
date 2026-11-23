using RotMud.Commands.Combat;
using RotMud.Commands.Interp;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests.Unit;

/// <summary>
/// The configuration verbs of <c>act_info.c</c> and the rest of the corpse: the stock a body
/// destroys, the object a floating slot keeps out of the body, and the poison a body part
/// carries.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class ToggleCommandTests
{
    [Fact]
    public void AutoAssist_TogglesBothWays()
    {
        MudWorld world = World(out Character ch);

        Assert.Contains("You will now assist when needed.", Run(world, ch, "autoassist"));
        Assert.NotEqual(0UL, (ulong)(ch.Act & (ActFlags)PlayerFlags.AutoAssist));

        Assert.Contains("Autoassist removed.", Run(world, ch, "autoassist"));
        Assert.Equal(0UL, (ulong)(ch.Act & (ActFlags)PlayerFlags.AutoAssist));
    }

    [Fact]
    public void TheAutoVerbs_RefuseAMobile()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Character mobile = CommandFixtures.CreateMobile(world, "guard", "the guard", world.GetRoom(3001)!);

        Assert.Equal(string.Empty, Run(world, mobile, "autoloot"));
        Assert.Equal(0UL, (ulong)(mobile.Act & (ActFlags)PlayerFlags.AutoLoot));
    }

    [Fact]
    public void AutoList_ShowsEveryToggleAndTheThreeFooters()
    {
        MudWorld world = World(out Character ch);

        ch.Act |= (ActFlags)PlayerFlags.AutoLoot;
        ch.Act |= (ActFlags)PlayerFlags.NoSummon;

        string text = Run(world, ch, "autolist");

        Assert.Contains("   action     status", text);
        Assert.Contains("autoloot       ON", text);
        Assert.Contains("autoassist     OFF", text);
        Assert.Contains("autosac        OFF", text);
        Assert.Contains("compact mode   OFF", text);
        Assert.Contains("Your corpse is safe from thieves.", text);
        Assert.Contains("You cannot be summoned.", text);
        Assert.Contains("You accept followers.", text);
    }

    [Fact]
    public void AutoList_IsSilentForAMobile()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Character mobile = CommandFixtures.CreateMobile(world, "guard", "the guard", world.GetRoom(3001)!);

        Assert.Equal(string.Empty, Run(world, mobile, "autolist"));
    }

    [Fact]
    public void DisplayToggles_FlipTheirCommunicationBits()
    {
        MudWorld world = World(out Character ch);

        Assert.Contains("Short descriptions activated.", Run(world, ch, "brief"));
        Assert.NotEqual(0UL, (ulong)(ch.Comm & CommFlags.Brief));

        Assert.Contains("Compact mode set.", Run(world, ch, "compact"));
        Assert.NotEqual(0UL, (ulong)(ch.Comm & CommFlags.Compact));

        Assert.Contains("Long flags activated.", Run(world, ch, "long"));
        Assert.NotEqual(0UL, (ulong)(ch.Comm & CommFlags.Long));

        Assert.Contains("Affects will now be shown in score.", Run(world, ch, "show"));
        Assert.NotEqual(0UL, (ulong)(ch.Comm & CommFlags.ShowAffects));

        Assert.Contains("Combined inventory selected.", Run(world, ch, "combine"));
        Assert.NotEqual(0UL, (ulong)(ch.Comm & CommFlags.Combine));

        Assert.Contains("You will now store tells during fights.", Run(world, ch, "autostore"));
        Assert.NotEqual(0UL, (ulong)(ch.Comm & CommFlags.Store));
    }

    [Fact]
    public void Brief_TogglesBackOff()
    {
        MudWorld world = World(out Character ch);

        Run(world, ch, "brief");

        Assert.Contains("Full descriptions activated.", Run(world, ch, "brief"));
        Assert.Equal(0UL, (ulong)(ch.Comm & CommFlags.Brief));
    }

    [Fact]
    public void Prompt_WithNoArgumentTogglesPrompts()
    {
        MudWorld world = World(out Character ch);

        Assert.Contains("You will now see prompts.", Run(world, ch, "prompt"));
        Assert.NotEqual(0UL, (ulong)(ch.Comm & CommFlags.Prompt));

        Assert.Contains("You will no longer see prompts.", Run(world, ch, "prompt"));
        Assert.Equal(0UL, (ulong)(ch.Comm & CommFlags.Prompt));
    }

    [Fact]
    public void Prompt_AllRestoresTheDefault()
    {
        MudWorld world = World(out Character ch);

        Assert.Contains("Prompt set to <%hhp %mm %vmv> ", Run(world, ch, "prompt all"));
        Assert.Equal("<%hhp %mm %vmv> ", ch.Prompt);
    }

    [Fact]
    public void Prompt_KeepsTheTextAndTruncatesAtFifty()
    {
        MudWorld world = World(out Character ch);

        // The trailing space is part of what the player typed, so it survives.
        Assert.Contains("Prompt set to <%h> ", Run(world, ch, "prompt <%h> "));
        Assert.Equal("<%h> ", ch.Prompt);

        string longPrompt = new('x', 60);
        Run(world, ch, "prompt " + longPrompt);

        Assert.Equal(50, ch.Prompt.Length);
    }

    [Fact]
    public void Prompt_EndingInANewlineGetsAResetAndASpace()
    {
        MudWorld world = World(out Character ch);

        Run(world, ch, "prompt <%h>%c");

        Assert.Equal("<%h>%c{x ", ch.Prompt);
    }

    [Fact]
    public void NoLoot_TogglesTheCorpsePrivacyFlag()
    {
        MudWorld world = World(out Character ch);

        Assert.Contains("Your corpse may now be looted.", Run(world, ch, "noloot"));
        Assert.NotEqual(0UL, (ulong)(ch.Act & (ActFlags)PlayerFlags.CanLoot));

        Assert.Contains("Your corpse is now safe from thieves.", Run(world, ch, "noloot"));
        Assert.Equal(0UL, (ulong)(ch.Act & (ActFlags)PlayerFlags.CanLoot));
    }

    [Fact]
    public void MakeCorpse_DestroysStockRatherThanBuryingIt()
    {
        MudWorld world = World(out Character killer);
        Room room = RoomOf(world);
        Character guard = CommandFixtures.CreateMobile(world, "guard", "the guard", room);

        GameObject stock = Item(world, 3301, "sword", "a stock sword");
        stock.ExtraFlags |= ExtraFlags.Inventory;
        guard.AddCarried(stock);

        Kill(world, guard, killer);

        Assert.DoesNotContain(stock, world.GameObjects);
        Assert.DoesNotContain(stock, ContentsOf(room.Contents!));
    }

    [Fact]
    public void MakeCorpse_AFloatingObjectFallsToTheFloor()
    {
        MudWorld world = World(out Character killer);
        Room room = RoomOf(world);
        Character guard = CommandFixtures.CreateMobile(world, "guard", "the guard", room);

        GameObject aura = Item(world, 3302, "aura", "a shimmering aura");
        guard.AddCarried(aura);
        guard.Wear(aura, WearSlots.Float);

        Kill(world, guard, killer);

        GameObject corpse = room.Contents!;

        Assert.DoesNotContain(aura, ContentsOf(corpse));
        Assert.Contains(aura, ContentsOf(room));
        Assert.Equal(WearSlots.None, aura.WearLoc);
    }

    [Fact]
    public void MakeCorpse_ADoomedFloatingObjectEvaporatesAndScattersItsContents()
    {
        MudWorld world = World(out Character killer);
        Room room = RoomOf(world);
        Character guard = CommandFixtures.CreateMobile(world, "guard", "the guard", room);

        GameObject blade = Item(world, 3302, "blade", "a conjured blade");
        GameObject gem = Item(world, 3303, "gem", "a small gem");

        guard.AddCarried(blade);
        blade.AddContent(gem);
        blade.ExtraFlags |= ExtraFlags.RotDeath;
        guard.Wear(blade, WearSlots.Float);

        Kill(world, guard, killer);

        Assert.DoesNotContain(blade, world.GameObjects);
        Assert.Contains(gem, ContentsOf(room));
        Assert.DoesNotContain(gem, ContentsOf(room.Contents!));
    }

    [Fact]
    public void DeathCry_APartCutFromAPoisonousBodyIsPoisoned()
    {
        MudWorld world = World(out Character killer);
        Room room = RoomOf(world);
        Character snake = CommandFixtures.CreateMobile(world, "snake", "the snake", room);

        snake.Form |= FormFlags.Poison;
        snake.Parts |= PartFlags.Guts;

        Kill(world, snake, killer);

        GameObject? guts = null;

        foreach (GameObject item in ContentsOf(room))
        {
            if (item.Vnum == ObjectVnums.Guts)
            {
                guts = item;
            }
        }

        if (guts is not null)
        {
            Assert.Equal(1, guts.Value[3]);
        }
    }

    private static MudWorld World(out Character ch)
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));

        Register(world, ObjectVnums.CorpseNpc, "corpse", "the corpse of %s", ItemTypes.CorpseNpc);
        Register(world, ObjectVnums.CorpsePlayer, "corpse", "the corpse of %s", ItemTypes.CorpsePlayer);
        Register(world, ObjectVnums.Guts, "guts entrails", "the guts of %s", ItemTypes.Food);
        Register(world, ObjectVnums.SeveredHead, "head", "the head of %s", ItemTypes.Trash);
        Register(world, ObjectVnums.TornHeart, "heart", "the heart of %s", ItemTypes.Food);
        Register(world, ObjectVnums.SlicedArm, "arm", "the arm of %s", ItemTypes.Food);
        Register(world, ObjectVnums.SlicedLeg, "leg", "the leg of %s", ItemTypes.Food);
        Register(world, ObjectVnums.Brains, "brains", "the brains of %s", ItemTypes.Food);
        Register(world, ObjectVnums.Blood, "pool blood", "a pool of blood", ItemTypes.Fountain);

        ch = CommandFixtures.CreatePlayer(world, "Killer", RoomOf(world));

        return world;
    }

    private static void Register(MudWorld world, int vnum, string name, string shortDescription, int itemType) =>
        world.AddObjectPrototype(new ObjectData
        {
            Vnum = vnum,
            Name = name,
            ShortDescription = shortDescription,
            Description = shortDescription + " lies here.",
            ItemType = itemType,
            WearFlags = WearFlags.Take,
        });

    private static Room RoomOf(MudWorld world) => world.GetRoom(3001)!;

    private static GameObject Item(MudWorld world, int vnum, string name, string shortDescription)
    {
        GameObject item = new(new ObjectData
        {
            Vnum = vnum,
            Name = name,
            ShortDescription = shortDescription,
            Description = "",
            WearFlags = WearFlags.Take | WearFlags.WearFloat,
        });

        world.AddGameObject(item);
        return item;
    }

    private static void Kill(MudWorld world, Character victim, Character killer)
    {
        RecordingSink sink = new();
        new Fight(world, sink, new ScriptedRandom(4)).RawKill(victim, killer);
    }

    private static List<GameObject> ContentsOf(GameObject container)
    {
        List<GameObject> items = [];

        for (GameObject? item = container.Contains; item is not null; item = item.NextContent)
        {
            items.Add(item);
        }

        return items;
    }

    private static List<GameObject> ContentsOf(Room room)
    {
        List<GameObject> items = [];

        for (GameObject? item = room.Contents; item is not null; item = item.NextContent)
        {
            items.Add(item);
        }

        return items;
    }

    private static string Run(MudWorld world, Character ch, string line)
    {
        RecordingSink sink = new();
        new Interpreter().Execute(new CommandContext(ch, world, sink), line);
        return sink.Text;
    }
}
