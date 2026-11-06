# Clans

**Status:** Reference. The `help` topics the server prints for a player in a
clan or looking at one. Reproduced from the loaded help data by
`tools/generate_help_docs.py` and checked against it on 2026-11-05.

The clan verb, the member verb, and the twelve clan pages that ship with the
source.

Only nine of those twelve are in the group file the corpus loads. The other
three (`Predators`, `Darkness`, and `Justice`) come from `helpclan.are`, which
is not in `area.lst`; the port loads a repaired copy so the pages answer. All
twelve are background: `ClanTable` ships with no active clan, so none of them
can be joined on a stock install.

## Topics

| Topic | Trust | Source |
| --- | --- | --- |
| `MEMBER` | -1 | `help.are:157` |
| `CLAN` | -1 | `rot.are:544` |
| `GUARDIANS` | -1 | `group.are:59` |
| `ANGELS` | -1 | `group.are:71` |
| `IRONHAWX` | -1 | `group.are:114` |
| `KINDRED` | -1 | `group.are:127` |
| `JEDI` | -1 | `group.are:171` |
| `MIDNIGHT` | -1 | `group.are:189` |
| `UNFORGIVEN` | -1 | `group.are:223` |
| `DARKMIST` | -1 | `group.are:243` |
| `JUDGES` | -1 | `group.are:269` |
| `Predators` | -1 | `game-help.are:30` |
| `Darkness` | -1 | `game-help.are:48` |
| `Justice` | -1 | `game-help.are:63` |

## Topics in full

### `MEMBER`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `help.are:157`.

Syntax: member <char>          Invites or removes a member from your clan.
        member <accept|deny>   Accept or Deny an invitation to join a clan.

The first syntax of this command may only be used by the clan leader.
You may not invite a player who is already in another clan.

If you have been invited to join a clan, you may use the ACCEPT option
to actually become a member of that clan.  Use the DENY option if you
do not wish to join the clan in question.

### `CLAN`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `rot.are:544`.

A Clan is a collection of players, united to follow and further
a common cause.  Each clan has rules and regulations, to find out
more about clans and their 'beliefs' type "help <clan name>".  Only
Clan members can kill or steal from other players.  To join a Clan
you must be level 25 or above and level 70 or below.  Second tier
players may join a clan starting at level 15.  Speak to the Clan
Leader about joining.  If you go Loner before level 70 you may
join a Clan later.
   Joining a Clan is a dangerous step.  Many adventurers live to
kill and torture others and chances are that your paths will cross.
   Clans may now choose to allow pkill or not, members of clans that
choose not to have pkill will be unable to attack other players, or
be attacked by others.
   Existing Clans may buy special rooms and mobiles by acquiring
cubic zirconiums as payment.  To see room prices, type
"help prices".  New Clans may be formed by petitioning the immortals.
Please remember that their word is final on all matters not covered by
this help.

A list of current clans can be obtained with:  clan list

### `GUARDIANS`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:59`.

[CLAN]
Gaurdians is a non-pkill clan which focuses on helping others as we help
ourselves.  Any race/class/alignment/sex/whatever is welcome as long as they
adhere the clan's morals. We are here to enjoy the game and to help others do
the same.  So if you are willing to help others, you wish to be part of a
family, and you want to have some fun...give one of our clan leaders a tell.

The clan leaders reserve the right to administer a quest to member hopefuls
before admitting them to the clan.  And remember, a sense of humor is a MUST!

### `ANGELS`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:71`.

[CLAN]
                       The Hell's Angels Creed

These are the principles every Angel must uphold at all times. The
power of the clan is within' these principles, without which the clan has
no power. For the real strength of the clan lies within its abiding members.

                        honor
                      -       -
                    -           -
                  -               -
                -                   -
            truth- - - - - - - - -loyalty

These are the three principles every Angel has to live by.

1\. Honor

   Angels must honor themselves as well as uphold the honor of the clan.
   This will help ensure that this clan and its members are of their word.
   Though this principle is at the top of the triangle, it would come
   tumbling down like some walls of Jerico with out the other two
   principles.

2\. Truth

   Angels should be true to themselves, the clan leaders, and other clan
   members. Here the truth will not set you free, diceat and untruths will
   (set you free from the clan that is).

3\. Loyalty

   Last but certainly not least, loyalty. A loyal clan member can be ones
   right hand man (or woman). Angels should always be loyal to the clan
   leaders, its members and the IMM's. This also means being willing to do
   whatever it takes to defend the honor of the clan.

These principles all form a triangle. One not being more important than
the other but all of them needing each other to help make a well great
Angel.

### `IRONHAWX`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:114`.

[CLAN]
The Society of IronHawx have been around for centuries.  Never
appearing until time of great need and always fighting on the side of
good.  They are non-bias towards race, gender, or class so All may request
an interview.  However, because of their secretive nature not much is
known about their initiation process.  All that can be said is that it is
a test.  Not just of physical prowless but of the power of the mind and if
you complete the journey you will be changed...forever.  If you think that
you are up to the tasks and have more than what it takes, speak with a
clan leader.

### `KINDRED`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:127`.

[CLAN]
The Kindred, as vampires all themselves, have spent countless centuries
preying secretly on humanity, cooperating uneasily amongst themselves
through a clandestine and Machiavellian social order governed by many
laws.  Preeminent among these laws is the Tradition of the Masquerade.
Disguised as humans, vampires have infiltrated and manipulated the very
history of the mortal world.

The only way to become Kindred is to be Embraced and be reborn.

There are many bloodlines within vampire society:

Toreador:  Members of this clan are thought of as artists and
           degenerates.

Nosferatu: These hideously deformed creatures use their influence to
           gain knowledge.  They are loners by necessity, but still
           manage to know more about the workings of Kindred society
           than do many of the most powerful vampire leaders.

Ventrue:   The most old-fashioned of the clans, the Ventrue are
           sophisticates who move in the highest social and political
           circles.

Brujah:    The Brujah are rebels; they make no secret of their
           disrespect for undead society and are often viewed as a force
           of chaos by other Kindred.

Gangrel:   The most earthy of Kindred, the Gangrel have close ties to
           Gypsy society.

Tremere:   This close-knit clan is known to have many arcane and magical
           skills.

Malkavian: Members of this clan are insane, yet from madness may come
           wisdom and many Malkavians seem to glimpse hidden truths.

Caitiff:   These clanless, thin-blooded outcasts are high generation
           vampires, many generations removed from Akasha, who are
           somewhate uninvolved with the political structure of the
           Kindred.

### `JEDI`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:171`.

Also answers to: `JEDIS`.

[CLAN]
The Jedis have existed for thousands of years.
Now, they have entered this realm.
They are non-denominational, so all genders, races, and classes may be Jedi.
To be a Jedi, you must take a test, conducted by a [Jedi Master].
This will involve a fight in which fleeing 3 times is allowed, but death isn't.
In this fight, you may use any eq at your disposal(and any spells or skills),
but no pets, charmed mobs assisting, and no players helping out.
The Jedi clan is run internally by [Jedi Masters], who inturn answer to the
Jedi clan leader(s).
These people are not yet fully understood, and all that is known is that being
a [Jedi Master] is a thing to be proud of.
This is partially because very few people know much about them, and because
they are masters of a dreaded weapon, the Lightsaber.
To test for Jedi, consult a [Jedi Master].

### `MIDNIGHT`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:189`.

[CLAN]
                                The Creed of
                                    Clan
                               Midnight Wolves

        The following are the four pillars of our Creed, laws, and beliefs.

        1: Order
        2: Neutrality
        3: Balance
        4: Self-control

Order: 1. Authority is respected.
       2. Actions require reasons.

Neutrality: 1. Neither good nor evil is served exclusively.
            2. It is right to keep to one's own business.

Balance: 1. Actions are to receive counter-actions.
         2. Representation will be as equal as possible.
         3. JUSTICE, not vengeance, is to be served.  Eye for an eye, etc.

Self-Control: 1. It is right to accept the consequences of one's own actions.
              2. It is right to bow to authority, not urge.

         The Way of the Wolf is...
                1. Strength through Alliance.
                2. Victory through perseverance.
                3. Power from cunning, skill, knowledge, and unity.
                4. Unity through equality of the individual, but respect of
                   authority.

### `UNFORGIVEN`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:223`.

[CLAN]
The Clan of Unforgiven is for everyone: any gender, race, align, or class.
To get into the Unforgiven you must:
        1. Get an initation test from one of Unforgiven's leaders.
        2. Do that test.
To stay in, you must:
        1. Follow the rules of the clan:
                A.) Never distrust a fellow Unforgiven.
                B.) Listen to the rules a leader of Unforgiven puts into
                    notes.
                C.) When a clan member needs help, try to help him as much as
                    possable.
        2. Do not engage in war without the leader(s) of Unforgiven telling
           so.

                                                Signed,
                         Minotuar Strag, the Unforgiven

### `DARKMIST`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:243`.

[CLAN]
Welcome to Thoth, if your reading this you must be considering joining a
clan.  Right now you are asking yourself, what can Dark Mist offer me, well
let me tell you...
        1.)  We are dedicated to becoming the strongest clan on Thoth, this
means on individual level and as a whole.  We support each other in our
endevours to level to gain equipment and to retrieve corpses (should you
die.)
        2.)  We are building one of the greatest clan halls in exsistence,
what that means is you'll have a really cool place to call home.  We hope to
have high healing and mana regenerating inbuilt, our very own healer, a
special store to buy clan only items, and private clan member rooms.
        3.)  We use an inner clan rank system that goes as follows:
When you pass the entrance exam you become a Dark Mist Initiate or a[DMI].
You can then test for Dark Adept at any level, or [DA].
Upon attaining level 40 you can test for Dark Warrior or [DW].
Upon attaining level 80 you can test for Mist master or [MM].
Upon attaining level 101 you can test for Dark Overlord or [DO].

        So if you are interested in joing the best clan on Thoth send me a
note, and I will test you for entrance!

                                        Draken Leader O' Dark Mist!

### `JUDGES`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `group.are:269`.

[CLAN]
Judges is the name, justice is the game.  Judges is a stricly non-pk clan.
We are here to help newbies, answer questions, and help keep things in order.
If you want to kill people and constantly worry about getting a watcher's
dagger in the back then join a different clan!  If you want to be sort of
lackadaisical and help others (and recieve help) then judges is for you.
If you are an avid pkiller and your sick of listening to the whinning's of
you kills then take a break from the mayhem and join today!

### `Predators`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `game-help.are:30`.

Also answers to: `Preds`, `Pred`, `Predator`.

                         Predator Clan Help file:

          The Predators clan is the clan of hunters, They are a pkill
          clan. The predators don't really enjoy taking NO for an
          answer so saying no to them is NOT a good idea. There
          area very few rules for the predator clan. They are:
                       1:Help your clan members when they ask.
                       2:If you join the Predators Clan you will
                         not jump from clan to clan.
                       3:Always listen to your Clan Leader.
                       4:Never turn on a Clan member.
                       5:Never make ANY peace treaties without the
                         Clan Leaders Permission.
                      6:That is All.

### `Darkness`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `game-help.are:48`.

Also answers to: `Dark`, `ness`.

                      Darkness Help file
         We are the followers of the hidden, and night. We keep ourselves
under the protection of the unseen. We choose to live a cast out life.
Away from others so that we may not be noticed, or seen. When we kill, we
kill single, for even a slight hint of a coming attack would reveal us. It
is easier to kill alone. If a clan member is killed, we will all act as a
group to kill the person who has killed a darkened soul. We believe that
with death comes darkness. A corpse can be hidden six feet under. We will
protect each others identity, and the identity of the clan and especially
the knowledge of where to find the clan hall, We are a secretive clan. We
are silent. We believe that by bringing death we bring a silence.

### `Justice`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `game-help.are:63`.

Also answers to: `Just`, `ice`.

                     Justice Help File
          We are the protectors of the law. We allow no evil for evil knows
not the laws and how to follow. We are the messengers of all that is good.
If there is a law to be passed it shall be brought to us. We only except
those of the community that are devoted to upholding the law and doing
whatever it takes to uphold a law. We are a pk clan, but for good reasons
only. If a person is evil or has broken a law, that is the only reason. If
a Justice member has been pked, the whole clan may attempt to bring
justice to this member. The light of good has been shown to the Justice
members and they are responsible for keeping the light right and fair.

## Related

- [Player rules](../policy/player-rules.md)
- [Communication](communication.md)
- [Session and account](session.md)
