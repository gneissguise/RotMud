using RotMud.Commands.Combat;
using RotMud.Commands.Interp;
using RotMud.Commands.Verbs;
using RotMud.Core.Combat;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Progression;

namespace RotMud.Tests.Unit;

/// <summary>
/// The last of the player verbs: <c>peek</c>, <c>track</c>, <c>recall</c>, <c>donate</c>,
/// <c>cdonate</c>, <c>surrender</c>, <c>second</c>, <c>envenom</c>, <c>quest</c>, <c>rent</c>,
/// and <c>qui</c>, plus the two rows that reuse the sacrifice and enter handlers.
/// </summary>
/// <remarks>
/// The tracking cases need two rooms with an exit between them, because a trail only exists
/// after a step, and the donation cases need a pit in the world, because both verbs refuse
/// outright when there is nowhere to put the gift.
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class PlayerUtilityCommandTests
{
    // ------------------------------------------------------------------ peek

    [Fact]
    public void Peek_WithNoArgument_Asks()
    {
        Fixture f = Setup();

        Assert.Contains("Peek at who?", f.Run("peek"), StringComparison.Ordinal);
    }

    [Fact]
    public void Peek_AtAnAbsentCharacter_SaysTheyAreNotHere()
    {
        Fixture f = Setup();

        Assert.Contains("They aren't here.", f.Run("peek nobody"), StringComparison.Ordinal);
    }

    [Fact]
    public void Peek_AtYourself_ShowsYourOwnInventory()
    {
        Fixture f = Setup();
        f.Give(f.Actor, "sword");

        string text = f.Run("peek self");

        Assert.Contains("a sword", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Peek_WithTheSkill_ListsWhatTheOtherPersonCarries()
    {
        Fixture f = Setup();
        Character bob = f.Player("Bob");

        f.Give(bob, "dagger");
        Learn(f.Actor, "peek");

        string text = f.Run("peek bob");

        Assert.Contains("You peek at the inventory:", text, StringComparison.Ordinal);
        Assert.Contains("a dagger", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Peek_WhenTheRollFails_SaysSo()
    {
        Fixture f = Setup();
        Character bob = f.Player("Bob");

        f.Give(bob, "dagger");

        string text = f.Run("peek bob");

        Assert.Contains("You fail to see anything.", text, StringComparison.Ordinal);
        Assert.DoesNotContain("a dagger", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Peek_IsNoticedByThePersonPeekedAt()
    {
        Fixture f = Setup();
        Character bob = f.Player("Bob");

        f.Run("peek bob");

        Assert.Contains("Actor peers intently at you.", f.Sink.TextFor(bob), StringComparison.Ordinal);
    }

    // ----------------------------------------------------------------- track

    [Fact]
    public void Track_WithoutTheSkill_Refuses()
    {
        Fixture f = Setup();

        Assert.Contains("You don't know how to track.", f.Run("track bob"), StringComparison.Ordinal);
    }

    [Fact]
    public void Track_WithNoArgument_Asks()
    {
        Fixture f = Setup();

        Learn(f.Actor, "track");

        Assert.Contains("Track whom?", f.Run("track"), StringComparison.Ordinal);
    }

    [Fact]
    public void Track_TooExhaustedToTry_Refuses()
    {
        Fixture f = Setup();

        Learn(f.Actor, "track");

        f.Actor.Vitals.Move = 0;

        Assert.Contains("You are too exhausted.", f.Run("track bob"), StringComparison.Ordinal);
    }

    [Fact]
    public void Track_FollowsATrailThroughAnExit()
    {
        Fixture f = Setup();
        Character bob = f.Player("Bob");

        Learn(f.Actor, "track");

        // Bob walks north, which records the step in his trail.
        CommandFixtures.Run(f.World, bob, "north");

        string text = f.Run("track bob");

        Assert.Contains("Some tracks lead off to the north.", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Track_OnSomebodyInTheRoom_EndsUnderTheirFeet()
    {
        Fixture f = Setup();

        Learn(f.Actor, "track");
        f.Player("Bob");

        Assert.Contains(
            "The tracks end right under",
            f.Run("track bob"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Track_WhenNobodyMatches_ReportsNoTracks()
    {
        Fixture f = Setup();

        Learn(f.Actor, "track");

        Assert.Contains(
            "You can find no recent tracks for bob.",
            f.Run("track bob"),
            StringComparison.Ordinal);
    }

    // ---------------------------------------------------------------- recall

    [Fact]
    public void Recall_RefusesAMobileThatIsNotAPet()
    {
        Fixture f = Setup();
        Character guard = CommandFixtures.CreateMobile(f.World, "guard", "the guard", f.Here);

        Assert.Contains("Only players can recall.", f.RunAs(guard, "recall"), StringComparison.Ordinal);
    }

    [Fact]
    public void Recall_MovesTheCharacterHome()
    {
        Fixture f = Setup();

        f.Player("Witness");

        f.Run("recall");

        Assert.Same(f.World.GetRoom(RoomVnums.Temple), f.Actor.InRoom);
        Assert.Contains("prays for transportation!", f.Sink.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void Recall_InANoRecallRoom_IsForsaken()
    {
        Fixture f = Setup();

        f.Here.Flags |= RoomFlags.NoRecall;

        Assert.Contains("Thoth has forsaken you.", f.Run("recall"), StringComparison.Ordinal);
        Assert.Same(f.Here, f.Actor.InRoom);
    }

    [Fact]
    public void Recall_WithNoTemple_SaysTheCharacterIsLost()
    {
        Fixture f = Setup(includeTemple: false);

        Assert.Contains("You are completely lost.", f.Run("recall"), StringComparison.Ordinal);
        Assert.Same(f.Here, f.Actor.InRoom);
    }

    [Fact]
    public void Recall_AlreadyAtTheTemple_SaysNothing()
    {
        Fixture f = Setup();

        f.Run("recall");

        int marker = f.Sink.Writes.Count;

        f.Run("recall");

        Assert.Equal(marker, f.Sink.Writes.Count);
    }

    [Fact]
    public void Recall_RecordsATrailWithNoDestination()
    {
        Fixture f = Setup();
        int origin = f.Here.Vnum;

        f.Run("recall");

        Assert.Equal(origin, f.Actor.TrackFrom[0]);
        Assert.Equal(0, f.Actor.TrackTo[0]);
    }

    [Fact]
    public void Recall_OutOfAFight_CostsExperience()
    {
        Fixture f = Setup();
        Character guard = CommandFixtures.CreateMobile(f.World, "guard", "the guard", f.Here);
        Fight fight = new(f.World, f.Sink, new ScriptedRandom(99));

        fight.SetFighting(f.Actor, guard);
        f.Actor.Experience = 1000;

        string text = f.Run("recall");

        Assert.Contains("You recall from combat!", text, StringComparison.Ordinal);
        Assert.Equal(1000 - RecallCommand.LinkedExperienceLoss, f.Actor.Experience);
        Assert.Same(f.World.GetRoom(RoomVnums.Temple), f.Actor.InRoom);
    }

    [Fact]
    public void Recall_TakesAnEvilCharacterToTheFallenTemple()
    {
        Fixture f = Setup(includeFallenTemple: true);

        f.Actor.Alignment = -100;
        f.Run("recall");

        Assert.Same(f.World.GetRoom(RoomVnums.TempleEvil), f.Actor.InRoom);
    }

    [Fact]
    public void Recall_AnEvilCharacterWithNoFallenTempleIsLost()
    {
        Fixture f = Setup();

        f.Actor.Alignment = -100;

        Assert.Contains("You are completely lost.", f.Run("recall"), StringComparison.Ordinal);
        Assert.Same(f.Here, f.Actor.InRoom);
    }

    [Fact]
    public void Recall_TakesThePetAlong()
    {
        Fixture f = Setup();
        Character pet = CommandFixtures.CreateMobile(f.World, "dog", "a dog", f.Here);

        pet.Act |= ActFlags.Pet;
        pet.Master = f.Actor;
        f.Actor.Pet = pet;

        f.Run("recall");

        Assert.Same(f.World.GetRoom(RoomVnums.Temple), pet.InRoom);
    }

    // ------------------------------------------------------------------ rent

    [Fact]
    public void Rent_IsRefusedBecauseThereIsNoRent()
    {
        Fixture f = Setup();

        Assert.Contains(UtilityCommands.NoRentLine, f.Run("rent"), StringComparison.Ordinal);
    }

    [Fact]
    public void Qui_IsShadowedByQuietInTheSourceTable()
    {
        Fixture f = Setup();

        // The C table lists `quiet` before `qui`, so a player who types `qui` reaches the
        // quiet toggle. The port keeps the order, which leaves do_qui only reachable directly.
        Assert.Contains("you will only hear", f.Run("qui"), StringComparison.Ordinal);
    }

    [Fact]
    public void Qui_Handler_RefusesToQuitQuietly()
    {
        Fixture f = Setup();
        CommandContext context = new(f.Actor, f.World, f.Sink, new ScriptedRandom(0));

        UtilityCommands.QuitAbbreviated(context, []);

        Assert.Contains(UtilityCommands.SpellItOutLine, f.Sink.Text, StringComparison.Ordinal);
    }

    // -------------------------------------------------------- junk and tap

    [Fact]
    public void Junk_SacrificesTheObject()
    {
        Fixture f = Setup();
        GameObject sword = f.Drop("sword");

        Assert.NotEqual("", f.Run("junk sword"));
        Assert.Null(sword.InRoom);
    }

    [Fact]
    public void Tap_IsTheSameVerbAsJunk()
    {
        Fixture f = Setup();
        GameObject sword = f.Drop("sword");

        f.Run("tap sword");

        Assert.Null(sword.InRoom);
    }

    // ---------------------------------------------------------------- donate

    [Fact]
    public void Donate_WithNoArgument_Asks()
    {
        Fixture f = Setup();

        Assert.Contains(DonationCommands.DonateWhatLine, f.Run("donate"), StringComparison.Ordinal);
    }

    [Fact]
    public void Donate_All_IsRefused()
    {
        Fixture f = Setup();

        Assert.Contains(
            DonationCommands.OneAtATimeLine,
            f.Run("donate all"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Donate_WithNoPit_Refuses()
    {
        Fixture f = Setup();
        f.Give(f.Actor, "sword");

        Assert.Contains(DonationCommands.NoPitLine, f.Run("donate sword"), StringComparison.Ordinal);
    }

    [Fact]
    public void Donate_DropsTheObjectIntoThePit()
    {
        Fixture f = Setup();
        GameObject sword = f.Give(f.Actor, "sword");
        GameObject pit = f.Pit(ObjectVnums.Pit);

        string text = f.Run("donate sword");

        Assert.Contains("glows", text, StringComparison.Ordinal);
        Assert.Same(pit, sword.InObject);
        Assert.Null(f.Actor.Carrying);
    }

    [Fact]
    public void Donate_RefusesAQuestItem()
    {
        Fixture f = Setup();
        GameObject sword = f.Give(f.Actor, "sword");

        sword.ExtraFlags |= ExtraFlags.Quest;
        f.Pit(ObjectVnums.Pit);

        Assert.Contains(DonationCommands.QuestItemLine, f.Run("donate sword"), StringComparison.Ordinal);
    }

    [Fact]
    public void Donate_RefusesTrash()
    {
        Fixture f = Setup();
        GameObject trash = f.Give(f.Actor, "trash", ItemTypes.Trash);

        f.Pit(ObjectVnums.Pit);

        Assert.Contains(
            DonationCommands.NotATrashCanLine,
            f.Run("donate trash"),
            StringComparison.Ordinal);
        Assert.Same(f.Actor, trash.CarriedBy);
    }

    [Fact]
    public void ClanDonate_FallsBackToThePublicPit()
    {
        Fixture f = Setup();
        GameObject sword = f.Give(f.Actor, "sword");
        GameObject pit = f.Pit(ObjectVnums.Pit);

        f.Actor.Clan = 1;

        f.Run("cdonate sword");

        Assert.Same(pit, sword.InObject);
    }

    // -------------------------------------------------------------- surrender

    [Fact]
    public void Surrender_WithNoFight_Refuses()
    {
        Fixture f = Setup();

        Assert.Contains(UtilityCommands.NotFightingLine, f.Run("surrender"), StringComparison.Ordinal);
    }

    [Fact]
    public void Surrender_GivesTheMobileAFreeSwing()
    {
        Fixture f = Setup();
        Character guard = CommandFixtures.CreateMobile(f.World, "guard", "the guard", f.Here);
        Fight fight = new(f.World, f.Sink, new ScriptedRandom(19));

        guard.Vitals.MaxHit = 100;
        guard.Vitals.Hit = 100;
        f.Actor.Vitals.MaxHit = 100;
        f.Actor.Vitals.Hit = 100;
        fight.SetFighting(f.Actor, guard);

        string text = f.Run("surrender");

        Assert.Contains("You surrender to", text, StringComparison.Ordinal);
        Assert.Contains("cowardly act", text, StringComparison.Ordinal);

        // The free swing lands or misses, but either way it re-engages the fight, which is
        // what makes a surrender to a mobile cost something.
        Assert.Contains("the guard", text, StringComparison.Ordinal);
        Assert.Same(guard, f.Actor.Fighting);
    }

    [Fact]
    public void Surrender_AgainstAPlayer_EarnsNoFreeBlow()
    {
        Fixture f = Setup();
        Character bob = f.Player("Bob");
        Fight fight = new(f.World, f.Sink, new ScriptedRandom(19));

        f.Actor.Vitals.MaxHit = 100;
        f.Actor.Vitals.Hit = 100;
        fight.SetFighting(f.Actor, bob);

        string text = f.Run("surrender");

        Assert.Contains("You surrender to", text, StringComparison.Ordinal);
        Assert.DoesNotContain("cowardly act", text, StringComparison.Ordinal);
        Assert.Equal(100, f.Actor.Vitals.Hit);
    }

    [Fact]
    public void Surrender_AnnouncesTheSurrendererToTheMobile()
    {
        Fixture f = Setup();
        Character guard = CommandFixtures.CreateMobile(f.World, "guard", "the guard", f.Here);
        Fight fight = new(f.World, f.Sink, new ScriptedRandom(19));

        guard.Vitals.MaxHit = 100;
        guard.Vitals.Hit = 100;
        f.Actor.Vitals.MaxHit = 100;
        f.Actor.Vitals.Hit = 100;
        fight.SetFighting(f.Actor, guard);

        f.Run("surrender");

        Assert.Contains("Actor surrenders to you!", f.Sink.TextFor(guard), StringComparison.Ordinal);
    }

    // ----------------------------------------------------------------- second

    [Fact]
    public void Second_WithNoArgument_Asks()
    {
        Fixture f = Setup();

        Assert.Contains(
            "Wear which weapon in your off-hand?",
            f.Run("second"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Second_RefusesSomethingThatIsNotAWieldableWeapon()
    {
        Fixture f = Setup();
        f.Give(f.Actor, "loaf", ItemTypes.Food, WearFlags.Take);

        Assert.Contains("You can't second that!", f.Run("second loaf"), StringComparison.Ordinal);
    }

    [Fact]
    public void Second_NeedsAPrimaryWeaponFirst()
    {
        Fixture f = Setup();
        f.Give(f.Actor, "dagger", ItemTypes.Weapon, WearFlags.Take | WearFlags.Wield);

        Assert.Contains(
            "You need to wield a primary weapon",
            f.Run("second dagger"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Second_RefusesATwoHandedPrimary()
    {
        Fixture f = Setup();

        GameObject primary = f.Give(f.Actor, "greatsword", ItemTypes.Weapon, WearFlags.Take | WearFlags.Wield);
        f.Give(f.Actor, "dagger", ItemTypes.Weapon, WearFlags.Take | WearFlags.Wield);

        primary.Value[4] = (int)WeaponFlags.TwoHands;
        f.Actor.Wear(primary, WearSlots.Wield);

        Assert.Contains(
            "Your primary weapon requires",
            f.Run("second dagger"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Second_WieldsTheBladeInTheOffHand()
    {
        Fixture f = Setup();

        GameObject primary = f.Give(f.Actor, "sword", ItemTypes.Weapon, WearFlags.Take | WearFlags.Wield);
        GameObject offhand = f.Give(f.Actor, "dagger", ItemTypes.Weapon, WearFlags.Take | WearFlags.Wield);

        f.Actor.Wear(primary, WearSlots.Wield);

        string text = f.Run("second dagger");

        Assert.Contains("You wield", text, StringComparison.Ordinal);
        Assert.Same(offhand, f.Actor.GetEquipment(WearSlots.WieldSecondary));
    }

    [Fact]
    public void Second_WithTwoIdenticalWeapons_LeavesThePrimaryInPlace()
    {
        Fixture f = Setup();

        // The primary sits first in the carried list, which is what the live save order produced.
        // The old lookup matched it and moved the worn blade into the off-hand, leaving the
        // primary slot empty.
        GameObject offhand = f.Give(f.Actor, "sword", ItemTypes.Weapon, WearFlags.Take | WearFlags.Wield);
        GameObject primary = f.Give(f.Actor, "sword", ItemTypes.Weapon, WearFlags.Take | WearFlags.Wield);

        f.Actor.Wear(primary, WearSlots.Wield);

        string text = f.Run("second sword");

        Assert.Contains("You wield", text, StringComparison.Ordinal);
        Assert.Same(primary, f.Actor.GetEquipment(WearSlots.Wield));
        Assert.Same(offhand, f.Actor.GetEquipment(WearSlots.WieldSecondary));
    }

    // ---------------------------------------------------------------- remort

    [Fact]
    public void Remort_ChangesClassAndAddsTheNewClassSkills()
    {
        Fixture f = Setup(immortal: true);
        int fireball = SkillTable.Lookup("fireball");

        f.Actor.SetLearned(fireball, 75);

        string text = f.Run("remort sage");

        Assert.Contains("You remort from mage to sage.", text, StringComparison.Ordinal);
        Assert.Equal(12, f.Actor.Class);
        Assert.Equal(Levels.Immortal, f.Actor.Level);
        Assert.True(f.Actor.KnowsGroup(GroupTable.Lookup("sage basics")));
        Assert.True(f.Actor.KnowsGroup(GroupTable.Lookup("sage default")));
        Assert.True(f.Actor.KnowsSkill(SkillTable.Lookup("invisibility")));
        Assert.Equal(40, f.Actor.GetLearned(SkillTable.Lookup("polearm")));

        // The old skill keeps its percentage; the remort is additive.
        Assert.Equal(75, f.Actor.GetLearned(fireball));
        Assert.Contains(f.Actor, f.Sink.SavedCharacters);
    }

    [Fact]
    public void Remort_RefusesAnUnknownClass()
    {
        Fixture f = Setup(immortal: true);

        Assert.Contains(
            "That is not a valid class.",
            f.Run("remort nonsense"),
            StringComparison.Ordinal);
        Assert.Equal(0, f.Actor.Class);
    }

    [Fact]
    public void Remort_RefusesTheCurrentClass()
    {
        Fixture f = Setup(immortal: true);

        Assert.Contains("You are already mage.", f.Run("remort mage"), StringComparison.Ordinal);
        Assert.Equal(0, f.Actor.Class);
    }

    [Fact]
    public void Remort_AnotherMortal_ChangesTheirClassAndAddsTheNewGroups()
    {
        Fixture f = Setup(immortal: true);
        f.Actor.Level = Levels.MaxLevel;
        Character fuzz = f.Player("Fuzz");
        fuzz.Class = 3;

        string text = f.Run("remort thief fuzz");

        Assert.Contains("You remort Fuzz from warrior to thief.", text, StringComparison.Ordinal);
        Assert.Equal(2, fuzz.Class);
        Assert.True(fuzz.KnowsGroup(GroupTable.Lookup("thief basics")));
        Assert.True(fuzz.KnowsGroup(GroupTable.Lookup("thief default")));
        Assert.True(fuzz.KnowsSkill(SkillTable.Lookup("backstab")));
        Assert.Contains(fuzz, f.Sink.SavedCharacters);
        Assert.Contains(
            "Actor remorts you from warrior to thief.",
            f.Sink.TextFor(fuzz),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Remort_AnotherMortal_KeepsTheGroupsAndSkillsTheyAlreadyHad()
    {
        Fixture f = Setup(immortal: true);
        f.Actor.Level = Levels.MaxLevel;
        Character fuzz = f.Player("Fuzz");
        fuzz.Class = 3;
        SkillGrants.Add(fuzz, "warrior basics");
        SkillGrants.Add(fuzz, "warrior default");

        int bash = SkillTable.Lookup("bash");

        fuzz.SetLearned(bash, 75);

        f.Run("remort thief fuzz");

        Assert.True(fuzz.KnowsGroup(GroupTable.Lookup("warrior basics")));
        Assert.True(fuzz.KnowsGroup(GroupTable.Lookup("warrior default")));
        Assert.Equal(75, fuzz.GetLearned(bash));
    }

    [Fact]
    public void Remort_AnotherMortal_RefusesBelowGodTrust()
    {
        Fixture f = Setup(immortal: true);
        Character fuzz = f.Player("Fuzz");
        fuzz.Class = 3;

        string text = f.Run("remort thief fuzz");

        Assert.Contains("Only a god may remort another character.", text, StringComparison.Ordinal);
        Assert.Equal(3, fuzz.Class);
    }

    [Fact]
    public void Remort_AnotherMortal_RefusesAHero()
    {
        Fixture f = Setup(immortal: true);
        f.Actor.Level = Levels.MaxLevel;
        Character hero = f.Player("Hero");
        hero.Level = Levels.Hero;

        Assert.Contains(
            "Only a mortal may be remorted by another.",
            f.Run("remort thief hero"),
            StringComparison.Ordinal);
        Assert.Equal(0, hero.Class);
    }

    [Fact]
    public void Remort_AnotherMortal_RefusesAnAbsentCharacter()
    {
        Fixture f = Setup(immortal: true);
        f.Actor.Level = Levels.MaxLevel;

        Assert.Contains(
            "They aren't here.",
            f.Run("remort thief nobody"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Remort_NamingYourself_UsesTheSelfForm()
    {
        Fixture f = Setup(immortal: true);

        string text = f.Run("remort thief actor");

        Assert.Contains("You remort from mage to thief.", text, StringComparison.Ordinal);
        Assert.Equal(2, f.Actor.Class);
    }

    // ---------------------------------------------------------------- envenom

    [Fact]
    public void Envenom_WithNoObject_AsksWhat()
    {
        Fixture f = Setup();

        Assert.Contains("Envenom what item?", f.Run("envenom"), StringComparison.Ordinal);
    }

    [Fact]
    public void Envenom_WithoutTheSkill_Refuses()
    {
        Fixture f = Setup();
        f.Give(f.Actor, "sword");

        Assert.Contains(
            "Are you crazy? You'd poison yourself!",
            f.Run("envenom sword"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Envenom_RefusesSomethingNeitherFoodNorWeapon()
    {
        Fixture f = Setup();
        f.Give(f.Actor, "rock", ItemTypes.Treasure);

        Learn(f.Actor, "envenom");

        Assert.Contains("You can't poison", f.Run("envenom rock"), StringComparison.Ordinal);
    }

    [Fact]
    public void Envenom_PoisonsFood()
    {
        Fixture f = Setup();
        GameObject loaf = f.Give(f.Actor, "loaf", ItemTypes.Food);

        Learn(f.Actor, "envenom");

        Assert.Contains("You treat", f.Run("envenom loaf"), StringComparison.Ordinal);
        Assert.Equal(1, loaf.Value[3]);
    }

    [Fact]
    public void Envenom_RefusesBlessedFood()
    {
        Fixture f = Setup();
        GameObject loaf = f.Give(f.Actor, "loaf", ItemTypes.Food);

        loaf.ExtraFlags |= ExtraFlags.Bless;
        Learn(f.Actor, "envenom");

        Assert.Contains("You fail to poison", f.Run("envenom loaf"), StringComparison.Ordinal);
        Assert.Equal(0, loaf.Value[3]);
    }

    [Fact]
    public void Envenom_RefusesABluntWeapon()
    {
        Fixture f = Setup();

        GameObject mace = f.Give(f.Actor, "mace", ItemTypes.Weapon);

        mace.Value[3] = IndexOfAttack(DamageClass.Bash);
        Learn(f.Actor, "envenom");

        Assert.Contains(
            "You can only envenom edged weapons.",
            f.Run("envenom mace"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Envenom_CoatsAnEdgedWeapon()
    {
        Fixture f = Setup();
        GameObject sword = f.Give(f.Actor, "sword", ItemTypes.Weapon);

        Learn(f.Actor, "envenom");

        f.Run("envenom sword");

        Affect venom = Assert.Single(sword.Affects);

        Assert.Equal(AffectWhere.Weapon, venom.Where);
        Assert.Equal((ulong)WeaponFlags.Poison, venom.BitVector);
    }

    [Fact]
    public void Envenom_RefusesAWeaponThatAlreadyCarriesASpecial()
    {
        Fixture f = Setup();
        GameObject sword = f.Give(f.Actor, "sword", ItemTypes.Weapon);

        sword.Value[4] = (int)WeaponFlags.Flaming;
        Learn(f.Actor, "envenom");

        Assert.Contains(
            "You can't seem to envenom",
            f.Run("envenom sword"),
            StringComparison.Ordinal);
    }

    // ------------------------------------------------------------------ quest

    [Fact]
    public void Quest_WithNoQuestRunning_SaysSo()
    {
        Fixture f = Setup();

        Assert.Contains("There is no quest in progress.", f.Run("quest"), StringComparison.Ordinal);
    }

    [Fact]
    public void Quest_JoinsARunningQuest()
    {
        Fixture f = Setup();

        f.World.GlobalQuest = true;

        Assert.Contains("Your quest flag is now on.", f.Run("quest"), StringComparison.Ordinal);
        Assert.True(f.Actor.OnQuest);
        Assert.Contains(
            "You'll have to wait till the quest is over.",
            f.Run("quest"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Quest_AnImmortalTurnsTheFlagOnAndOff()
    {
        Fixture f = Setup(immortal: true);
        Character player = f.Player("Bob");

        player.OnQuest = true;

        Assert.Contains("The global quest flag is now on.", f.Run("quest on"), StringComparison.Ordinal);
        Assert.True(f.World.GlobalQuest);

        Assert.Contains("The global quest flag is now off.", f.Run("quest off"), StringComparison.Ordinal);
        Assert.False(f.World.GlobalQuest);
        Assert.False(player.OnQuest);
    }

    // --------------------------------------------- the enter and sacrifice tails

    [Fact]
    public void Enter_WithNoArgument_SaysItCannotBeDone()
    {
        Fixture f = Setup();

        Assert.Contains("Nope, can't do it.", f.Run("enter"), StringComparison.Ordinal);
    }

    [Fact]
    public void Enter_AtAMissingObject_StillNamesWhatIsMissing()
    {
        Fixture f = Setup();

        Assert.Contains("You don't see that here.", f.Run("enter portal"), StringComparison.Ordinal);
        Assert.DoesNotContain("Nope, can't do it.", f.Run("enter portal"), StringComparison.Ordinal);
    }

    [Fact]
    public void Sacrifice_WithAutoSplit_HandsTheCoinsRoundTheGroup()
    {
        Fixture f = Setup();
        Character mate = f.Player("Bob");

        mate.Leader = f.Actor;
        f.Actor.Act |= (ActFlags)PlayerFlags.AutoSplit;
        f.Drop("sword");

        string text = f.Run("sacrifice sword");

        Assert.Contains("You split 3 silver coins. Your share is 2 silver.", text, StringComparison.Ordinal);
        Assert.Equal(2L, f.Actor.Currency.TotalSilver);
        Assert.Equal(1L, mate.Currency.TotalSilver);
    }

    [Fact]
    public void Sacrifice_WithoutAutoSplit_KeepsTheCoins()
    {
        Fixture f = Setup();
        Character mate = f.Player("Bob");

        mate.Leader = f.Actor;
        f.Drop("sword");

        f.Run("sacrifice sword");

        Assert.Equal(3L, f.Actor.Currency.TotalSilver);
        Assert.Equal(0L, mate.Currency.TotalSilver);
    }

    [Fact]
    public void Sacrifice_WithAutoSplitAndNoGroup_KeepsTheCoins()
    {
        Fixture f = Setup();

        f.Actor.Act |= (ActFlags)PlayerFlags.AutoSplit;
        f.Drop("sword");

        string text = f.Run("sacrifice sword");

        Assert.Contains("gives you", text, StringComparison.Ordinal);
        Assert.DoesNotContain("You split", text, StringComparison.Ordinal);
        Assert.Equal(3L, f.Actor.Currency.TotalSilver);
    }

    private static int IndexOfAttack(int damageClass)
    {
        for (int index = 0; index < AttackTable.Rows; index++)
        {
            if (AttackTable.ClassOf(index) == damageClass)
            {
                return index;
            }
        }

        return 0;
    }

    /// <summary>
    /// Gives a character a skill at full percentage, using the first class that can train it at
    /// their level, because <see cref="CombatMath.SkillPercent"/> reads zero under the class
    /// level gate no matter what was learned.
    /// </summary>
    private static void Learn(Character ch, string name)
    {
        int skill = SkillTable.Lookup(name);

        for (int cls = 0; cls < SkillTable.ClassCount; cls++)
        {
            if (SkillTable.LevelOf(skill, cls) <= ch.Level)
            {
                ch.Class = cls;
                break;
            }
        }

        ch.SetLearned(skill, 100);
    }

    private static Fixture Setup(bool includeTemple = true, bool immortal = false, bool includeFallenTemple = false)
    {
        RoomData here = CommandFixtures.CreateRoomData(3101);
        RoomData there = CommandFixtures.CreateRoomData(3102);

        List<RoomData> rooms = [here, there];

        if (includeTemple)
        {
            // The temple vnum is 3001, which is why the fixture rooms start at 3101: a
            // recall from 3001 would already be home and print nothing at all.
            rooms.Add(CommandFixtures.CreateRoomData(RoomVnums.Temple));
        }

        if (includeFallenTemple)
        {
            rooms.Add(CommandFixtures.CreateRoomData(RoomVnums.TempleEvil));
        }

        MudWorld world = CommandFixtures.CreateWorld([.. rooms]);
        Room start = world.GetRoom(3101)!;

        CommandFixtures.Link(start, Directions.North, world.GetRoom(3102)!, "gate");

        Character actor = CommandFixtures.CreatePlayer(
            world,
            "Actor",
            start,
            level: immortal ? Levels.Immortal : 20);

        actor.Vitals.MaxMove = 100;
        actor.Vitals.Move = 100;

        return new Fixture(world, start, actor);
    }

    private sealed class Fixture(MudWorld world, Room here, Character actor)
    {
        public MudWorld World { get; } = world;

        public Room Here { get; } = here;

        public Character Actor { get; } = actor;

        public RecordingSink Sink { get; } = new();

        public Character Player(string name) =>
            CommandFixtures.CreatePlayer(World, name, Here, level: 20);

        public GameObject Give(
            Character owner,
            string name,
            int itemType = ItemTypes.Weapon,
            WearFlags wear = WearFlags.Take | WearFlags.Wield)
        {
            GameObject item = Spawn(name, itemType, wear);

            owner.AddCarried(item);
            return item;
        }

        public GameObject Drop(string name, int itemType = ItemTypes.Weapon)
        {
            GameObject item = Spawn(name, itemType, WearFlags.Take | WearFlags.Wield);

            Here.AddObject(item);
            return item;
        }

        public GameObject Pit(int vnum)
        {
            ObjectData prototype = new()
            {
                Vnum = vnum,
                Name = "pit",
                ShortDescription = "the pit",
                Description = "",
                ItemType = ItemTypes.Pit,
                Value = [100, 0, 0, 100, 0],
            };

            World.AddObjectPrototype(prototype);

            GameObject pit = GameObject.FromPrototype(prototype);

            World.AddGameObject(pit);
            Here.AddObject(pit);

            return pit;
        }

        public string Run(string line, Random? random = null) => RunAs(Actor, line, random);

        public string RunAs(Character ch, string line, Random? random = null)
        {
            CommandContext context = new(ch, World, Sink, random ?? new ScriptedRandom(0));
            new Interpreter().Execute(context, line);

            return Sink.TextFor(ch);
        }

        private GameObject Spawn(string name, int itemType, WearFlags wear)
        {
            ObjectData prototype = new()
            {
                Vnum = 5700 + World.GameObjects.Count,
                Name = name,
                ShortDescription = "a " + name,
                Description = "A " + name + " lies here.",
                ItemType = itemType,
                WearFlags = wear,
                Weight = 1,
                Level = 1,
                Cost = 10,

                // A weapon carries the usual (type, dice, attack, flags) columns; anything else
                // starts zeroed, because envenom treats value[3] of food as its poison marker.
                Value = itemType == ItemTypes.Weapon
                    ? [WeaponTypes.Sword, 1, 6, IndexOfAttack(DamageClass.Slash), 0]
                    : [0, 0, 0, 0, 0],
            };

            World.AddObjectPrototype(prototype);

            GameObject item = GameObject.FromPrototype(prototype);

            World.AddGameObject(item);
            return item;
        }
    }
}
