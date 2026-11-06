# Communication

**Status:** Reference. The `help` topics the server prints for a player
talking to another player. Reproduced from the loaded help data by
`tools/generate_help_docs.py` and checked against it on 2026-11-05.

Speech, the public channels, and the boards. The channel rows all behave the
same way: no argument toggles the channel off and on, and an argument is what
you say.

Every spoken line has a range. `say` reaches the room, `yell` the neighbouring
rooms, and `shout` the whole area.

## Topics

| Topic | Trust | Source |
| --- | --- | --- |
| `GTELL` | 0 | `help.are:576` |
| `NOTE` | -1 | `help.are:595` |
| `GOSSIP` | 0 | `help.are:636` |
| `FORGET` | 0 | `help.are:659` |
| `EMOTE` | 0 | `help.are:672` |
| `BUG` | 0 | `help.are:718` |
| `SOCIALS` | -1 | `rot.are:89` |

## Topics in full

### `GTELL`

Trust: 0. Every character sees this. Source: `help.are:576`.

Also answers to: `;`, `REPLY`, `SAY`, `TELL`.

Syntax: gtell <message>
Syntax: say   <message>
Syntax: tell  <character> <message>

All of these commands send messages to other players.  GTELL sends a message to
all of the characters in your group, wherever they are, even if they are
sleeping or stunned or dying.  ';' is a synonym for GTELL.

SAY sends a message to all awake players in your room.  The single quote '''
is a synonym for SAY.

TELL sends a message to one awake player anywhere in the world.

REPLY sends a message to the last player who sent you a TELL.  REPLY will work
even if you can't see the player, and without revealing their identity.  This
is handy for talking to invisible or switched immortal players.

### `NOTE`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `help.are:595`.

Also answers to: `NOTES`, `CHANGES`, `NEWS`, `PENALTY`, `IDEA`, `WEDDINGS`, `UNREAD`.

The notes on ROT replace the bulletin boards and mail systems found on many
other mud.  The following options are usable:

reading notes:
note list       : show all notes (unread notes are marked with an N)
note read       : either by number, or read next to read unread notes
note remove     : removes a note that you wrote or are the target of
note catchup    : markes all notes as read

writing new notes:
note to         : sets the to line (playername, clanname, immortal, or all)
note subject    : sets the subject for a new note
note +          : adds a line to a new note (i.e. note + hi guys!)
note -          : remove a line from a note in progress
note clear      : erase a note in progress
note show       : shows the note you are working on
note post       : posts a new note. This MUST be done to post a note.

When you log in, you will be informed if there are unread notes waiting. Type
note read to scroll through them one at a time.

Five other note directories exist, these are ideas, news, changes, weddings,
and penalties (gods only).  They are used the exact same way, for example
idea read 5 will read idea #5.  Posting to the news, changes, and weddings
boards is restricted.
The 'unread' command can be used to show your unread notes on all the note
spools.

### `GOSSIP`

Trust: 0. Every character sees this. Source: `help.are:636`.

Also answers to: `CGOSSIP`, `QGOSSIP`, `.`, `-`, `=`, `SHOUT`, `YELL`.

Syntax: gossip  <message>
Syntax: cgossip <message>
Syntax: qgossip <message>
Syntax: shout   <message>
Syntax: yell    <message>

SHOUT sends a message to all awake players in the world.  To curb excessive
shouting, SHOUT imposes a three-second delay on the shouter.

GOSSIP, CGOSSIP, and QGOSSIP are variants of SHOUT (without the delay).
GOSSIP will send the message to everyone listening, CGOSSIP will send
only to those who are clanned, and QGOSSIP will send only to those
who are on a quest.
'.' is a synonym for GOSSIP.
'=' is a synonym for CGOSSIP.
'-' is a synonym for QGOSSIP.

YELL sends a message to all awake players within your area.

Type a channel name by itself to turn it off.

### `FORGET`

Trust: 0. Every character sees this. Source: `help.are:659`.

Also answers to: `REMEMBER`.

Syntax: forget   <character>
        remember <character>

Forgetting a player will block out all global messages from that player.
Local messages (say, emote, etc..) will still be visible.

Remember will remove a player from your forget list.

Use either command without an argument for a list of players currently
forgotten.

### `EMOTE`

Trust: 0. Every character sees this. Source: `help.are:672`.

Also answers to: `PMOTE`, `POSE`, `SOCIAL`.

Syntax: emote <action>
Syntax: pose

EMOTE is used to express emotions or actions.  Besides EMOTE, there are
several dozen built-in social commands, such as CACKLE, HUG, and THANK
(type socials or help socials for a listing).

PMOTE is similar to emote, but will substitute you and your for a target's
name (i.e. pmote bonks Alander will be read as bonks you by Alander, and
as bonks Alander by everyone else).

POSE produces a random message depending on your class and level.

### `BUG`

Trust: 0. Every character sees this. Source: `help.are:718`.

Also answers to: `TYPO`.

Syntax: bug <message>
Syntax: idea <message>
Syntax: typo <message>

These commands will take your message and record it into a file as feedback
to the mud implementors.

### `SOCIALS`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `rot.are:89`.

This is a complete list of socials for this MUD:
Compiled originally by: Sara
accuse       adjust      air          apologize     applaud     babble
bark         bcatch      beckon       beer          bearhug     beg
bird         bkiss       bleed        blink         blush       boast
boggle       bonk        bounce       bow           brb         burp
cackle       caress      charge       cheer         chuckle     clap
claw         collapse    comfort      comb          cough       cover
cower        cringe      criticize    cry           cuddle      curse
curtsey      dance       daydream     drool         duck        embrace
explode      eyebrow     faint        fart          flare       flash
flex         flinch      flip         flirt         flutter     fondle
french       frown       fume         gasp          giggle      glare
goose        grimace     grin         groan         grope       grovel
growl        grumble     hand         head          hiccup      highfive
hop          howl        hug          hush          ignore      innocent
insane       judge       kiss         knee          laugh       lick
love         lust        massage      meditate      moan        moon
mosh         mutter      nibble       nod           nudge       nuzzle
pant         passout     pat          peck          pie         pinch
pissed       plead       point        poke          ponder      pout
pray         propose     puke         punch         purr        ramble
raspberry    rofl        roll         rub           ruffle      run
scratch      scream      serenade     shake         shiver      shrug
sigh         sing        slap         slobber       smile       smirk
snap         snarl       sneeze       snicker       sniff       snore
snort        snowball    snuggle      sob           spam        spank
spit         squeal      squeeze      squirm        stare       stretch
strip        stroke      strut        sulk          swoon       tackle
tease        thank       threaten     tickle        tip         tongue
twiddle      type        undress      view          wave        whine
whistle      wiggle      wince        wink          wonder      worry
worship      yawn        yeehaw       yodel         rose        laces
tank         starve      aargh        homework      puff        differ
yae          lightbulb   ogg          confused      beam        twitch
bite         discodance  scuff        whap          lag         chortle
zerbert

## Related

- [Communication systems](../../systems/communication.md)
- [Preferences](preferences.md)
- [Policy notices](../policy/notices.md)
