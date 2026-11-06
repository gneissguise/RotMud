# Staff World Control

**Status:** Reference. The `help` topics the server prints for an immortal
moving themselves, loading anything, or editing the world. Reproduced from the
loaded help data by `tools/generate_help_docs.py` and checked against it on
2026-11-05.

Building verbs, travel verbs, and the two that stop the process. `help set`
and `help flag` are the field editors, and between them they can change almost
any number on a character, an object, or a room.

`help reboot` and `help shutdown` are the only two rows in the table that can
end the process, which is why the source makes a builder spell shutdown out in
full.

## Topics

| Topic | Trust | Source |
| --- | --- | --- |
| `SET` | 108 | `help.are:304` |
| `SIGN` | 101 | `help.are:624` |
| `REBOOT` | 109 | `help.are:1130` |
| `WIZLOCK` | 108 | `help.are:1143` |
| `MQUEST` | 102 | `help.are:1219` |
| `SOCKETS` | 102 | `help.are:1245` |
| `LOAD` | 104 | `help.are:1259` |
| `STRING` | 104 | `help.are:1274` |
| `PURGE` | 102 | `help.are:1327` |
| `TRANSFER` | 104 | `help.are:1361` |
| `AT` | 104 | `help.are:1381` |
| `GOTO` | 102 | `help.are:1406` |
| `GSET` | 102 | `help.are:1425` |
| `MEMORY` | 102 | `help.are:1459` |
| `VNUM` | 102 | `help.are:1474` |
| `STAT` | 102 | `help.are:1488` |
| `MWHERE` | 102 | `help.are:1502` |
| `POOFIN` | 102 | `help.are:1515` |
| `CLONE` | 102 | `rot.are:491` |
| `RANDCLAN` | 110 | `rot.are:505` |

## Topics in full

### `SET`

Trust: 108. Printed only to a character whose trust is 108 or higher. Source: `help.are:304`.

Syntax: set mob   <mobile> <field> <value>
        set obj   <object> <field> <value>
        set room  <number> <field> <value>
        set skill <char>   <name>  <rating>
        set skill <char>   all     <rating>

The set command is used to change the numerical values of the various data
structures. Type set <class> without an argument to see a listing of options.
Set skill all (pc's only) will set all the character's skills to the value
given.  Use string to change the strings on an object or mobile.
(see also string, stat)

### `SIGN`

Trust: 101. Printed only to a character whose trust is 101 or higher. Source: `help.are:624`.

The SIGN command will create a floating sign with your own text.
The main use for this is for creating hint signs during a quest.

sign make       : starts a new sign.
sign + <text>   : adds a line to a sign in progress.
sign -          : remove a line from a sign in progress.
sign clear      : aborts the current sign.
sign show       : shows the sign you are working on.
sign save       : creates the new sign in the current room. (this
                  MUST be done last)

### `REBOOT`

Trust: 109. Printed only to a character whose trust is 109 or higher. Source: `help.are:1130`.

Also answers to: `SHUTDOWN`.

Syntax: reboot
        shutdown

Reboot shuts down the server.  When the normal 'startup' script is used
to control the server, a delay of fifteen seconds will ensue (to allow
old connections to die), followed by a reboot.

Shutdown shuts down the server and prevents the normal 'startup' script
from restarting it.

### `WIZLOCK`

Trust: 108. Printed only to a character whose trust is 108 or higher. Source: `help.are:1143`.

Also answers to: `NEWLOCK`.

Syntax: wizlock
        newlock

Wizlock and newlock both block login attempts to ROT. Wizlock locks
out all non-gods (i.e. level less than 101), except for link-dead players who
are returning.  Newlock only locks out new character generation, typically
used for preventing a spammer from returning.  Wizlocking should be avoided,
and newlocking should be accompanied by mail or a note to the imps.

A god must be at least Supreme level to wizlock the game.

### `MQUEST`

Trust: 102. Printed only to a character whose trust is 102 or higher. Source: `help.are:1219`.

Also answers to: `MPOINT`.

Syntax: mquest <object>
        mpoint <object>

MQUEST sets or removes the quest flag on any object.  A mortal character
may only carry ONE item with the quest flag set.

MPOINT sets or removes the questpoint flag on any object.  Any character
who then uses this object will recieve a quest point.  The questpoint
flag is automatically removed from an object by the system once the
quest point has been given.

### `SOCKETS`

Trust: 102. Printed only to a character whose trust is 102 or higher. Source: `help.are:1245`.

Syntax: sockets
        sockets <name>

SOCKETS reports all of the visible users connected to the server, including
users in the process of logging in.  The two numbers inside brackets are the
channel number and the 'connected' state.  The 'connected' states are listed in
merc.h: 0 is CON_PLAYING; non-zero values are various states of logging in.

The optional name argument shows the site of a player, or optional can be used
to identify switched gods (i.e. socket orc shows the name of anyone switched
into an orc).

### `LOAD`

Trust: 104. Printed only to a character whose trust is 104 or higher. Source: `help.are:1259`.

Syntax: load mob <vnum>
        load obj <vnum> <level>

The load command is used to load new objects or mobiles (use clone to
duplicate strung items and mobs).  The vnums can be found with the vnum
command, or by stat'ing an existing mob or object.

Load puts objects in inventory if they can be carried, otherwise they are
put in the room.  Mobiles are always put into the same room as the god. Old
format objects must be given a level argument to determine their power, new
format objects have a preset level that cannot be changed without set.
(see also clone, vnum, stat)

### `STRING`

Trust: 104. Printed only to a character whose trust is 104 or higher. Source: `help.are:1274`.

Syntax: string obj <field> <string>
        string mob <field> <string>

The string command changes the various strings associated with an object or
mobile.  A full list of fields can be viewed by typing string obj or string
mob.  Sorry, multi-line strings are not yet supported.

### `PURGE`

Trust: 102. Printed only to a character whose trust is 102 or higher. Source: `help.are:1327`.

Syntax: purge
        purge <character>

Purge is used to clean up the world.  Purge with no arguments removes all the
NPC's and objects in the current room.  Purge with an argument purges one
character from anywhere in the world.

Purge will not get rid of PC's, or objects or mobiles with a NOPURGE flag
set (i.e. the pit, the fountain, shopkeepers, Hassan).  Mobiles may be
purged if they are called directly by name.

### `TRANSFER`

Trust: 104. Printed only to a character whose trust is 104 or higher. Source: `help.are:1361`.

Also answers to: `TELEPORT`.

Syntax: transfer <character>
        transfer all
        transfer <character> <location>
        transfer all         <location>

Transfer transfers the target character, or ALL player characters,
to your current location (default) or to a specified location. Trans all
should almost never be used, as 100 players popping into one room can have
horrible effects on slow links. Teleport is a synonym for transfer.

### `AT`

Trust: 104. Printed only to a character whose trust is 104 or higher. Source: `help.are:1381`.

Syntax: at <location> <command>

At executes the given command (which may have arguments) at the given
location.  The location may be specified as a vnum, as the name of
a mobile, or as the name of an object.

At works by temporarily moving you to that location, executing the
command, and then moving you back (if the command didn't change your
location).

### `GOTO`

Trust: 102. Printed only to a character whose trust is 102 or higher. Source: `help.are:1406`.

Syntax: goto
        goto <location>

Goto takes you to a location.  The location may be specified as a vnum,
as the name of a mobile, or as the name of an object.

Goto with no argument will take you to your default location if you
have one set. (see GSET)  If used in this manner, your pet will be
transfered with you.

You may not Goto a room if it is PRIVATE and has two (or more) characters
already present, or if it is SOLITARY and has one (or more) characters
already present. Some other rooms are barred to players below a certain
god level.

Implementors can use the violate command to get into private rooms.

### `GSET`

Trust: 102. Printed only to a character whose trust is 102 or higher. Source: `help.are:1425`.

Syntax: gset <vnum>

Gset allows you to set the default location for the goto command to
take you to.

### `MEMORY`

Trust: 102. Printed only to a character whose trust is 102 or higher. Source: `help.are:1459`.

Syntax: memory

Memory reports the size of your mud.

The 'Mobs' and 'Objs' lines report the number of types of mobiles and objects,
not the number of instances currently in the game.

The 'Strings' line shows memory used by area-file strings.  These strings have
a maximum limit, which is also shown.

The 'Perms' line shows permanently allocated memory blocks.  There is no limit
on the number and size of these blocks.

### `VNUM`

Trust: 102. Printed only to a character whose trust is 102 or higher. Source: `help.are:1474`.

Syntax: vnum <name>
        vnum <obj or mob> <name>
        vnum skill <name>
        vnum area

Vnum finds all objects and mobiles with a particular name, and prints out
the results.  Use vnum obj or vnum mob to limit the search.  This vnum is
very useful for loading. Vnum skill returns the skill number (for set) and
the slot number (for making new zones) of a skill name. Vnum area lists
all areas and their range of vnums.
(see also load)

### `STAT`

Trust: 102. Printed only to a character whose trust is 102 or higher. Source: `help.are:1488`.

Syntax: stat <name>
        stat mob  <name>
        stat obj  <name>
        stat room <number>

The stat command gives you detailed information on an object, mobile, or room
within the game.  Without a class argument, the command will return a object
(if found), a mobile (if no object exists, but a mobile does), or a room
(if a number is  given).  Stat room with no argument stats the room you are
standing in.  Stat can be used to find room vnums for goto.
(see also goto, transfer)

### `MWHERE`

Trust: 102. Printed only to a character whose trust is 102 or higher. Source: `help.are:1502`.

Syntax: mwhere <name>

Mwhere shows you the locations of all mobiles with a particular name.

### `POOFIN`

Trust: 102. Printed only to a character whose trust is 102 or higher. Source: `help.are:1515`.

Also answers to: `POOFOUT`.

Syntax: poofin  <message>
Syntax: pooffout <message>

The standard messages for goto are 'arrives in a swirling mist' and
'leaves in a swirling mist'.  You can replace these messages with messages of
your own choosing using the poofin and poofout commands.  These messages
must include your name somewhere in the string.

Poofin and poofout only show to characters who can see you.
(see also goto)

### `CLONE`

Trust: 102. Printed only to a character whose trust is 102 or higher. Source: `rot.are:491`.

Syntax:
  clone obj <object>
  clone mob <mobile>
  clone <name>

The clone command duplicates an object or mobile.  The level of item or mobile
that may be cloned depends on your level.  The target object or mob must be in
the same room as you, or in your posession.  Strung and set information is
preserved by clone, as well as any spell effects and container contents or
mobile inventory, except for items which are too high for you to clone.
Strung extended descriptions on objects are not kept, however.

### `RANDCLAN`

Trust: 110. Printed only to a character whose trust is 110 or higher. Source: `rot.are:505`.

Syntax: randclan

Randclan will move the entrances to all clan halls to new randomly selected
locations.  This is automatically done by the system at boot, and once per
day thereafter, but can be called by an implementor to correct any problems
in the choice of locations from the last automatic run.

## Related

- [Staff moderation](moderation.md)
- [OLC editors](olc.md)
- [Staff tools](../../operations/staff-tools.md)
