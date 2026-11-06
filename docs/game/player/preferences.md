# Preferences

**Status:** Reference. The `help` topics the server prints for a player tuning
how the game talks to them. Reproduced from the loaded help data by
`tools/generate_help_docs.py` and checked against it on 2026-11-05.

Everything here changes what you see rather than what happens. The server
keeps these as flags on the character, so they survive a relog.

`help prompt` and `help colour` are the two with a syntax worth reading twice:
the prompt takes `%` tokens, and the colour verb takes either a number or a
channel name.

## Topics

| Topic | Trust | Source |
| --- | --- | --- |
| `BRIEF` | 0 | `help.are:27` |
| `PROMPT` | -1 | `help.are:71` |
| `COLOUR` | 0 | `help.are:211` |
| `COLOURS` | 0 | `help.are:252` |
| `SETTINGS` | 0 | `help.are:319` |
| `FLAG` | 0 | `help.are:353` |
| `LONG` | 0 | `help.are:385` |
| `WIMPY` | 0 | `help.are:839` |
| `SCROLL` | 0 | `help.are:916` |
| `AUTO` | 0 | `rot.are:528` |

## Topics in full

### `BRIEF`

Trust: 0. Every character sees this. Source: `help.are:27`.

Also answers to: `COMPACT`.

Brief and compact help set your display options for the game. Typing brief
toggles on and off the showing of room descriptions when you move around
(considerably reducing the text to be processed), and typing compact
removes the extra blank line before your prompt.

### `PROMPT`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `help.are:71`.

Syntax: prompt
Syntax: prompt all
Syntax: prompt <%*>

PROMPT with out an argument will turn your prompt on or off.

PROMPT ALL will give you the standard "<hits mana moves>" prompt.

PROMPT <%*> where the %* are the various variables you may set yourself.

        %h :  Display your current hits
        %H :  Display your maximum hits
        %m :  Display your current mana
        %M :  Display your maximum mana
        %v :  Display your current moves
        %V :  Display your maximum moves
        %x :  Display your current experience
        %X :  Display experience to level
        %p :  Display your platinum held
        %g :  Display your gold held
        %s :  Display your silver held
        %a :  Display your alignment
        %r :  Display the room name you are in
        %e :  Display the exits from the room in NESWDU style
        %c :  Display a carriage return (useful for multi-line prompts)
        %R :  Display the vnum you are in (IMMORTAL ONLY)
        %z :  Display the area name you are in (IMMORTAL ONLY)

Example:  PROMPT <%hhp %mm %vmv>
        Will set your prompt to "<10hp 100m 100mv>"

### `COLOUR`

Trust: 0. Every character sees this. Source: `help.are:211`.

Also answers to: `COLOR`, `ANSI`.

Syntax: colour              Toggles colour mode on/off
        colour list         Lists the available colours and channels
        colour #            Sets your default colour to #
        colour <channel> #  Sets the channel colour to #

Use the list option to view a list of all the channels you can set a color
for, along with the color numbers to use for channels and the default color.

Using a number as the only argument will set your default color to this
number. (Default color is the color most text is displayed in)

Using a channel name as the first argument and a number as the second argument
will set this channels color to the number. for example:
       colour gossip 13
This will change the gossip channel color from the default bright blue to
bright magenta.

You may also talk in colour; the format is like this: the 'escape character'
to specify a colour is the left handed brace '{', following that you should
use one of the following numbers,

         {0     reset, returns to default

         {1     red     {5     magenta
         {2     green   {6     cyan
         {3     yellow  {7     white
         {4     blue    {8     grey

For brighter colours, use the shifted numbers: !@#$%^&
When using colour, it looks better if you finish the line with whatever
colour it would normally be in, such as a gossip, the colour is magenta, so:
                Lope gossips 'hello, world'
        looks better than:
                Lope gossips 'hello, world'

Colour is courtesy of Lope from Loping Through The MUD.
Direct questions to ant@solace.mh.se or leave at note at Loping
Through The MUD, current site lttm.westside.net port 23 or 9000

### `COLOURS`

Trust: 0. Every character sees this. Source: `help.are:252`.

Also answers to: `COLORS`.

The following colors are available to be set as either your default, or
on a channel.

     0 - Reset           9 - Bright Red
     1 - Red            10 - Bright Green
     2 - Green          11 - Yellow
     3 - Brown          12 - Bright Blue
     4 - Blue           13 - Bright Magenta
     5 - Magenta        14 - Bright Cyan
     6 - Cyan           15 - Bright White
     7 - White          16 - Black
     8 - Grey           17 - None

The Reset(0) and None(17) options are different depending on how you
are using them.
    If setting your default text color:
       Both 0 and 17 will turn off any default color, reverting back
       to your terminals default color.
    If setting a channel color:
       0 will reset the color back to the games default.
       17 will set the color to your default text color, or to your
       terminals default color if you have no default set.

You may change the default color for the following channels:

auction   - The auction channel
cgossip   - The clan gossip channel (global)
qgossip   - The quest gossip channel
clan      - The clan talk channel (same clan only)
gossip    - The gossip channel
grats     - The grats channel
gtell     - The group tell channel
immtalk   - The immortal talk channel (imms only)
music     - The music channel
ask       - The question and answer channels
quote     - The quote channel
say       - The say channel
shout     - The shout and yell channels
tell      - The tell and reply channels
wiznet    - The wiznet messages (imms and 2nd tier only)
mobsay    - Tells and says from mobiles
room      - The room titles
condition - An opponents condition
fight     - Your fight actions
opponent  - Your opponents fight actions
witness   - Fights you are not participating in
disarm    - Messages about disarming

See HELP SETTINGS for a list of default settings and your current settings.

### `SETTINGS`

Trust: 0. Every character sees this. Source: `help.are:319`.

channel     default        current
\----------------------------------
auction     bright green    THIS
cgossip     bright red      THIS
clan        bright magenta  THIS
qgossip     bright cyan     THIS
gossip      bright blue     THIS
grats       brown           THIS
gtell       cyan            THIS
immtalk     bright white    THIS
music       bright cyan     THIS
ask         yellow          THIS
quote       green           THIS
say         magenta         THIS
shout       red             THIS
tell        cyan            THIS
wiznet      white           THIS
mobsay      magenta         THIS
room        bright blue     THIS
condition   bright red      THIS
fight       bright blue     THIS
opponent    cyan            THIS
witness     none            THIS
disarm      yellow          THIS

### `FLAG`

Trust: 0. Every character sees this. Source: `help.are:353`.

Also answers to: `FLAGS`.

The following are the description flags for players and mobiles:
      [VHCTPIFLEGSQ]
Where:
       V = Invisible
        H = Hiding
         C = Charmed
          T = Translucent (pass_door)
           P = Faerie Fire
            I = Ice Shield
             F = Fire Shield
              L = Shock Shield
               E = Evil
                G = Good
                 S = Sanctuary
                  Q = Quest

The following are the description flags for equiptment:
      [VEBMGHQ]
Where:
       V = Invisible
        E = Evil
         B = Blessed
          M = Magical
           G = Glowing
            H = Humming
             Q = Quest

You may switch to the old format for flags (as used on other
muds) at any time with the 'long' command.

### `LONG`

Trust: 0. Every character sees this. Source: `help.are:385`.

The LONG command will affect the way you see special flags on other
characters and equipment.  With the long flag set, you will see the
flags much as you do on other muds, most of them as (Aura)'s.
Without the long flag (default), you will see any flags within
a much shorter table.  See 'HELP FLAGS' for the shorter tables.

### `WIMPY`

Trust: 0. Every character sees this. Source: `help.are:839`.

Syntax: wimpy
Syntax: wimpy <number>

WIMPY sets your wimpy value.  When your character takes damage that reduces
your hit points below your wimpy value, you will automatically attempt to flee.
You will only flee if your character is not in a wait state -- i.e. has not
been using combat commands like cast, trip and bash, and has not been
tripped or bash by an enemy.

WIMPY with no argument sets your wimpy value to 20% of your maximum hit points.

Some monsters are wimpy.

### `SCROLL`

Trust: 0. Every character sees this. Source: `help.are:916`.

Syntax: scroll
Syntax: scroll <number>

This command changes the number of lines the mud sends you in a page (the
default is 24 lines).  Change this to a higher number for larger screen
sizes, or to 0 to disabling paging.

### `AUTO`

Trust: 0. Every character sees this. Source: `rot.are:528`.

Also answers to: `AUTOLIST`, `AUTOLOOT`, `AUTOGOLD`, `AUTOSAC`, `AUTOEXIT`, `AUTOASSIST`, `AUTOSPLIT`, `AUTOSTORE`, `AUTOPEEK`.

ROT uses varies automatic actions, to ease the boredom of always splitting
gold and sacrificing corpses.  The commands are as follows:

autolist  : list all automatic actions
autoloot  : take all equipment from dead mobiles
autogold  : take all gold from dead mobiles
autosac   : sacrifice dead monsters (if autoloot is on, only empty corpes)
autoexit  : display room exits upon entering a room
autosplit : split up spoils from combat among your group members
autoassist: makes you help group members in combat
autostore : saves all tells during combat
autopeek  : will show inventory during a look <char> (with the peek skill)

Typing a command sets the action , typing it again removes it.

## Related

- [ANSI and prompt reference](../../reference/ansi-and-prompt.md)
- [Communication](communication.md)
- [Session and account](session.md)
