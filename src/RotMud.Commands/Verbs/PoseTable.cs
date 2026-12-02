// Ported from RoT 1.4 (rot14-src/src/act_comm.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

namespace RotMud.Commands.Verbs;

/// <summary>
/// The <c>pose_table</c> data from <c>act_comm.c:2184</c>: one band per character level up to
/// seventeen, and fourteen lines in each band.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// Each band holds a character line and a room line for the seven class slots the source can
/// reach. A band is declared with room for <c>2 * MAX_CLASS</c> strings, but only the first
/// fourteen are initialised and <c>do_pose</c> folds a second-half class back onto the same
/// fourteen, so the remaining slots are dead in the source and are not carried here.
/// </para>
/// </remarks>
public static class PoseTable
{
    /// <summary>Bands the table holds, which caps the level a pose can be drawn from.</summary>
    public const int BandCount = 17;

    /// <summary>Messages in one band: a character line and a room line for seven class slots.</summary>
    public const int BandWidth = 14;

    /// <summary>Class slots a band carries, which is half of <c>MAX_CLASS</c>.</summary>
    public const int ClassSlots = BandWidth / 2;

    private static readonly string[] Messages =
    [
        // band 0
        "You sizzle with {Be{bn{Be{br{Bg{by{x.",
        "$n sizzles with {Be{bn{Be{br{Bg{by{x.",
        "You feel very {Wholy{x.",
        "$n looks very {Wholy{x.",
        "You perform a small card trick.",
        "$n performs a small card trick.",
        "You show your bulging muscles.",
        "$n shows $s pitiful muscles.",
        "You nonchalantly turn wine into water.",
        "$n nonchalantly turns wine into water.",
        "... 98, 99, 100 ... you do pushups.",
        "..1....mmph!.. 2 .. $n does pushups.",
        "You deftly steal everyone's weapon.",
        "$n deftly steals your weapon.",
        // band 1
        "You turn into a butterfly, then return to your normal shape.",
        "$n turns into a butterfly, then returns to $s normal shape.",
        "You nonchalantly turn wine into water.",
        "$n nonchalantly turns wine into water.",
        "You wiggle your ears alternately.",
        "$n wiggles $s ears alternately.",
        "You crack nuts between your fingers.",
        "$n cracks nuts between $s fingers.",
        "A {Whalo{x appears over your head.",
        "A {Whalo{x appears over $n's head.",
        "Deep in prayer, you levitate.",
        "Deep in prayer, $n levitates.",
        "You steal the underwear off every person in the room.",
        "Your underwear is gone!  $n stole it!",
        // band 2
        "{BBlue sparks{x fly from your fingers.",
        "{BBlue sparks{x fly from $n's fingers.",
        "A {Whalo{x appears over your head.",
        "A {Whalo{x appears over $n's head.",
        "You nimbly tie yourself into a knot.",
        "$n nimbly ties $mself into a knot.",
        "You grizzle your teeth and look mean.",
        "$n grizzles $s teeth and looks mean.",
        "Crunch, crunch -- you munch a bottle.",
        "Crunch, crunch -- $n munches a bottle.",
        "You juggle with daggers, apples, and eyeballs.",
        "$n juggles with daggers, apples, and eyeballs.",
        "Little {rred{x lights dance in your {z{Re{xy{z{Re{xs.",
        "Little {rred{x lights dance in $n's {z{Re{xy{z{Re{xs.",
        // band 3
        "Little {rred{x lights dance in your {z{Re{xy{z{Re{xs.",
        "Little {rred{x lights dance in $n's {z{Re{xy{z{Re{xs.",
        "You recite words of wisdom.",
        "$n recites words of wisdom.",
        "You juggle with daggers, apples, and eyeballs.",
        "$n juggles with daggers, apples, and eyeballs.",
        "You hit your head, and your eyes roll.",
        "$n hits $s head, and $s eyes roll.",
        "You nimbly tie yourself into a knot.",
        "$n nimbly ties $mself into a knot.",
        "A spot light hits you.",
        "A spot light hits $n.",
        "You count the money in everyone's pockets.",
        "Check your money, $n is counting it.",
        // band 4
        "A slimy {ggreen monster{x appears before you and bows.",
        "A slimy {ggreen monster{x appears before $n and bows.",
        "Deep in prayer, you levitate.",
        "Deep in prayer, $n levitates.",
        "You steal the underwear off every person in the room.",
        "Your underwear is gone!  $n stole it!",
        "Crunch, crunch -- you munch a bottle.",
        "Crunch, crunch -- $n munches a bottle.",
        "A fire elemental singes your hair.",
        "A fire elemental singes $n's hair.",
        "The sun pierces through the clouds to illuminate you.",
        "The sun pierces through the clouds to illuminate $n.",
        "Your eyes dance with greed.",
        "$n's eyes dance with greed.",
        // band 5
        "You turn everybody into a little pink elephant.",
        "You are turned into a little pink elephant by $n.",
        "An {Wangel{x consults you.",
        "An {Wangel{x consults $n.",
        "The dice roll ... and you win again.",
        "The dice roll ... and $n craps out.",
        "... 98, 99, 100 ... you do pushups.",
        "..1....mmph!.. 2 .. $n does pushups.",
        "Smoke and fumes leak from your nostrils.",
        "Smoke and fumes leak from $n's nostrils.",
        "You balance a pocket knife on your tongue.",
        "$n balances a pocket knife on your tongue.",
        "Watch your feet, you are juggling granite boulders.",
        "Watch your feet, $n is juggling granite boulders.",
        // band 6
        "A small ball of light dances on your fingertips.",
        "A small ball of light dances on $n's fingertips.",
        "Your body {Yglows with an unearthly light{x.",
        "$n's body {Yglows with an unearthly light{x.",
        "You count the money in everyone's pockets.",
        "Check your money, $n is counting it.",
        "Arnold Schwarzenegger admires your physique.",
        "PeeWee Herman laughs at $n's physique.",
        "Everyone levitates as you pray.",
        "You levitate as $n prays.",
        "You produce a coin from everyone's ear.",
        "$n produces a coin from your ear.",
        "Oomph!  You squeeze water out of a granite boulder.",
        "Oomph!  $n squeezes water out of a granite boulder.",
        // band 7
        "Smoke and fumes leak from your nostrils.",
        "Smoke and fumes leak from $n's nostrils.",
        "A spot light hits you.",
        "A spot light hits $n.",
        "You balance a pocket knife on your tongue.",
        "$n balances a pocket knife on your tongue.",
        "Watch your feet, you are juggling granite boulders.",
        "Watch your feet, $n is juggling granite boulders.",
        "A {Ccool breeze{x refreshes you.",
        "A {Ccool breeze{x refreshes $n.",
        "You step behind your {Dshadow{x.",
        "$n steps behind $s {Dshadow{x.",
        "Arnold Schwarzenegger admires your physique.",
        "PeeWee Herman laughs at $n's physique.",
        // band 8
        "The light flickers as you rap in magical languages.",
        "The light flickers as $n raps in magical languages.",
        "Everyone levitates as you pray.",
        "You levitate as $n prays.",
        "You produce a coin from everyone's ear.",
        "$n produces a coin from your ear.",
        "Oomph!  You squeeze water out of a granite boulder.",
        "Oomph!  $n squeezes water out of a granite boulder.",
        "The sky changes {Rc{Co{Gl{Bo{Yr{x to match your eyes.",
        "The sky changes {Rc{Co{Gl{Bo{Yr{x to match $n's eyes.",
        "The ocean parts before you.",
        "The ocean parts before $n.",
        "Your head disappears.",
        "$n's head disappears. {D(I was tired of looking at it anyway){x",
        // band 9
        "Your head disappears.",
        "$n's head disappears. {D(I was tired of looking at it anyway){x",
        "A {Ccool breeze{x refreshes you.",
        "A {Ccool breeze{x refreshes $n.",
        "You step behind your {Dshadow{x.",
        "$n steps behind $s {Dshadow{x.",
        "You pick your teeth with a spear.",
        "$n picks $s teeth with a spear.",
        "The stones dance to your command.",
        "The stones dance to $n's command.",
        "A thunder cloud kneels to you.",
        "A thunder cloud kneels to $n.",
        "The Grey Mouser buys you a beer.",
        "The Grey Mouser buys $n a beer.",
        // band 10
        "A fire elemental singes your hair.",
        "A fire elemental singes $n's hair.",
        "The sun pierces through the clouds to illuminate you.",
        "The sun pierces through the clouds to illuminate $n.",
        "Your eyes dance with greed.",
        "$n's eyes dance with greed.",
        "Everyone is swept off their foot by your hug.",
        "You are swept off your feet by $n's hug.",
        "Your head disappears.",
        "$n's head disappears. {D(I was tired of looking at it anyway){x",
        "A {Ccool breeze{x refreshes you.",
        "A {Ccool breeze{x refreshes $n.",
        "You step behind your {Dshadow{x.",
        "$n steps behind $s {Dshadow{x.",
        // band 11
        "The sky changes {Rc{Co{Gl{Bo{Yr{x to match your eyes.",
        "The sky changes {Rc{Co{Gl{Bo{Yr{x to match $n's eyes.",
        "The ocean parts before you.",
        "The ocean parts before $n.",
        "You deftly steal everyone's weapon.",
        "$n deftly steals your weapon.",
        "Your karate chop splits a tree.",
        "$n's karate chop breaks $s hand.",
        "A thunder cloud kneels to you.",
        "A thunder cloud kneels to $n.",
        "The Grey Mouser buys you a beer.",
        "The Grey Mouser buys $n a beer.",
        "A strap of your armor breaks over your mighty thews.",
        "A strap of $n's armor breaks over $s rolls of fat.",
        // band 12
        "The stones dance to your command.",
        "The stones dance to $n's command.",
        "A thunder cloud kneels to you.",
        "A thunder cloud kneels to $n.",
        "The Grey Mouser buys you a beer.",
        "The Grey Mouser buys $n a beer.",
        "A strap of your armor breaks over your mighty thews.",
        "A strap of $n's armor breaks over $s rolls of fat.",
        "The heavens and grass change colour as you smile.",
        "The heavens and grass change colour as $n smiles.",
        "The Burning Man speaks to you.",
        "The Burning Man speaks to $n.",
        "Everyone's pocket explodes with your fireworks.",
        "Your pocket explodes with $n's fireworks.",
        // band 13
        "The heavens and grass change colour as you smile.",
        "The heavens and grass change colour as $n smiles.",
        "The Burning Man speaks to you.",
        "The Burning Man speaks to $n.",
        "Everyone's pocket explodes with your fireworks.",
        "Your pocket explodes with $n's fireworks.",
        "A boulder cracks at your frown.",
        "A boulder cracks at $n's frown.",
        "Everyone's clothes are transparent, and you are laughing.",
        "Your clothes are transparent, and $n is laughing.",
        "An eye in a pyramid w{zi{xnks at you.",
        "An eye in a pyramid w{zi{xnks at $n.",
        "Everyone discovers your dagger a centimeter from their eye.",
        "You discover $n's dagger a centimeter from your eye.",
        // band 14
        "Everyone's clothes are transparent, and you are laughing.",
        "Your clothes are transparent, and $n is laughing.",
        "An eye in a pyramid w{zi{xnks at you.",
        "An eye in a pyramid w{zi{xnks at $n.",
        "Everyone discovers your dagger a centimeter from their eye.",
        "You discover $n's dagger a centimeter from your eye.",
        "Mercenaries arrive to do your bidding.",
        "Mercenaries arrive to do $n's bidding.",
        "A black hole swallows you.",
        "A black hole swallows $n.",
        "Valentine Michael Smith offers you a glass of water.",
        "Valentine Michael Smith offers $n a glass of water.",
        "Where did you go?",
        "Where did $n go?",
        // band 15
        "A black hole swallows you.",
        "A black hole swallows $n.",
        "Valentine Michael Smith offers you a glass of water.",
        "Valentine Michael Smith offers $n a glass of water.",
        "Where did you go?",
        "Where did $n go?",
        "Four matched Percherons bring in your chariot.",
        "Four matched Percherons bring in $n's chariot.",
        "The world shimmers in time with your whistling.",
        "The world shimmers in time with $n's whistling.",
        "The great god $G gives you a staff.",
        "The great god $G gives $n a staff.",
        "Everyone's clothes are transparent, and you are laughing.",
        "Your clothes are transparent, and $n is laughing.",
        // band 16
        "The world shimmers in time with your whistling.",
        "The world shimmers in time with $n's whistling.",
        "The great god $G gives you a staff.",
        "The great god $G gives $n a staff.",
        "Click.",
        "Click.",
        "Atlas asks you to relieve him.",
        "Atlas asks $n to relieve him.",
        "Four matched Percherons bring in your chariot.",
        "Four matched Percherons bring in $n's chariot.",
        "Mercenaries arrive to do your bidding.",
        "Mercenaries arrive to do $n's bidding.",
        "A boulder cracks at your frown.",
        "A boulder cracks at $n's frown.",
    ];

    /// <summary>One pose line.</summary>
    /// <param name="band">Band index, from 0 to <see cref="BandCount"/> minus one.</param>
    /// <param name="classIndex">Class index from 0 to <c>MAX_CLASS</c> minus one.</param>
    /// <param name="toRoom">Whether the room line is wanted rather than the character line.</param>
    /// <returns>The <c>act</c> format string.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The band is outside the table or the class is negative.
    /// </exception>
    public static string Message(int band, int classIndex, bool toRoom)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(band);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(band, BandCount);
        ArgumentOutOfRangeException.ThrowIfNegative(classIndex);

        // Classes in the second half of the list reuse the first half's slots, which is what the
        // source's `2 * (class - MAX_CLASS / 2)` does.
        int slot = classIndex < ClassSlots ? classIndex : classIndex - ClassSlots;
        int index = (band * BandWidth) + (2 * slot) + (toRoom ? 1 : 0);

        return Messages[index];
    }
}
