# Staff Moderation

**Status:** Reference. The `help` topics the server prints for an immortal
punishing, watching, or moving a player. Reproduced from the loaded help data
by `tools/generate_help_docs.py` and checked against it on 2026-11-05.

The punishment ladder, the flags that silence or hide a character, the body
switch, and the two verbs that look inside another session.

`help advance` and `help trust` are here because they change a character's
standing, which is the same kind of decision as a punishment.

## Topics

| Topic | Trust | Source |
| --- | --- | --- |
| `ADVANCE` | 110 | `help.are:1086` |
| `TRUST` | 110 | `help.are:1094` |
| `WEDPOST` | 110 | `help.are:1107` |
| `ALLOW` | 109 | `help.are:1114` |
| `DENY` | 109 | `help.are:1156` |
| `DISCONNECT` | 107 | `help.are:1173` |
| `FREEZE` | 106 | `help.are:1181` |
| `DUPE` | 109 | `help.are:1189` |
| `FORCE` | 103 | `help.are:1232` |
| `NOCHANNEL` | 105 | `help.are:1283` |
| `TWIT` | 103 | `help.are:1314` |
| `RESTORE` | 106 | `help.are:1340` |
| `SLAY` | 107 | `help.are:1354` |
| `RECOVER` | 102 | `help.are:1373` |
| `HOLYLIGHT` | 102 | `help.are:1432` |
| `INCOGNITO` | 102 | `help.are:1446` |
| `PEACE` | 104 | `help.are:1508` |
| `PROTECT` | 109 | `help.are:1528` |
| `LOG` | 105 | `help.are:1535` |
| `SWITCH` | 103 | `help.are:1558` |
| `WIZSLAP` | 105 | `help.are:1598` |

## Topics in full

### `ADVANCE`

Trust: 110. Printed only to a character whose trust is 110 or higher. Source: `help.are:1086`.

Syntax: advance <character> <level>

ADVANCE sets a character's level to the specified value.  It is the
only way to create new immortal characters within the game.  ADVANCE
may also be used to demote characters.

### `TRUST`

Trust: 110. Printed only to a character whose trust is 110 or higher. Source: `help.are:1094`.

Syntax: trust <character> <level>

TRUST sets a character's trust to the specified level.  This is similar to
advancing the character for accessing immortal commands, but has no effect
on combat strength, et cetera.  You can give more trust to mortal (or
immortal) characters to give them access to more power without messing up
the character.  You can also restrict a player's trust to less than their
natural level.

A trust of 0 means to use the character's natural level again.

### `WEDPOST`

Trust: 110. Printed only to a character whose trust is 110 or higher. Source: `help.are:1107`.

Syntax: wedpost <character>

WEDPOST sets or removes the wedpost flag on a mortal player.  This flag
allows a mortal to post to the wedding announcement message list.

### `ALLOW`

Trust: 109. Printed only to a character whose trust is 109 or higher. Source: `help.are:1114`.

Also answers to: `BAN`, `PERMBAN`.

Syntax: allow   <site>
        ban     <site> <newbies|all|permit>
        ban

BAN <site> prohibits players from that site from logging in.  BAN with
no arguments lists the banned sites.  ALLOW <site> removes a site from
the ban list, if the remover is of equal or higher level than the banner.

A site may have all players, new players, or non-permitted players (set
by editing the player file) banned, by changing the argument after the site.
\*s may be used to ban either by suffix (*.edu), prefix (labmac*), or
content (*andrews*), but be careful not to accidently lock out too many
sites with a wildcard.  Bans do not save unless the permban command is used.

### `DENY`

Trust: 109. Printed only to a character whose trust is 109 or higher. Source: `help.are:1156`.

Also answers to: `WIPE`.

Syntax: deny <name>
        wipe <name>

DENY and WIPE lock a character out of a game permanently, rendering their
character name unusable.  They may only be removed by editing the pfile, for
this reason freeze is usually preferred.

If a player is DENY'd, they will be sent a message telling them so, then
will be forced to quit.  They will then recieve a message telling them
they are denyed access any time they try to connect.

If a player is WIPE'd, they will recieve no message, and will be immediatly
disconnected.  They will immediatly be disconnected any time they attempt
to connect, with no explanation.

### `DISCONNECT`

Trust: 107. Printed only to a character whose trust is 107 or higher. Source: `help.are:1173`.

Syntax: disconnect <name>

Disconnect breaks a player's link to the game, dumping them back to the telnet
prompt.  This is a non-lethal way of getting rid of spammers and annoying
players.

### `FREEZE`

Trust: 106. Printed only to a character whose trust is 106 or higher. Source: `help.are:1181`.

Syntax: freeze <name>

FREEZE <character> is a toggle which prevents a character from issuing any
commands at all. It can be removed from within the game, so freezing a
troublemaker is usually a better option than they deny command.

### `DUPE`

Trust: 109. Printed only to a character whose trust is 109 or higher. Source: `help.are:1189`.

Syntax: dupe <character> <name>

DUPE will add or remove a dupe account name to a list kept on the players
account.  Anytime this player connects, all characters on their dupe list
will be forced to quit (except immortals).  This should be used only on
those who flagrantly violate the rule against bringing in more than one
character at a time and using one character to build a second.  Entering
a dupe that is already on the list will cause it to be removed.

Using DUPE <character> without the second argument will list that
characters current dupes.

### `FORCE`

Trust: 103. Printed only to a character whose trust is 103 or higher. Source: `help.are:1232`.

Syntax: force <character> <command>
Syntax: force all <command>

FORCE forces one character to execute a command, except of course delete.

Below level 107 (Deity) force can only be used on mobiles, and force all is
unavailable.  You also cannot 'force orc murder hugo', for example.

FORCE 'all' forces all player characters to execute a command.
This is typically used for 'force all save'.

### `NOCHANNEL`

Trust: 105. Printed only to a character whose trust is 105 or higher. Source: `help.are:1283`.

Also answers to: `NOCLAN`, `NOEMOTE`, `NORESTORE`, `NOSHOUT`, `NOTELL`, `NOTITLE`.

Syntax: nochannel <character>
        noclan    <character>
        noemote   <character>
        norestore <character>
        noshout   <character>
        notell    <character>
        notitle   <character>

NOEMOTE, NOSHOUT, and NOTELL are used to muffle other characters, by
preventing them from emoting, shouting, and telling, respectively.
Characters who are noshout'ed or no'telled will also not receive those
forms of communication.

The NOCHANNEL command is similar, but more drastic. It prevents the victim
from using any of the channels (gossip, cgossip, Q/A, music) on the game.
Nochannels usually result from swearing or spamming on public channels.

The NORESTORE command makes a player immune to the restore command.
This is used to punish players who constantly ask for restores from
immortals.

The NOCLAN command makes a player unable to join pkill-type clans.
This is used to punish players who are known to cause serious troubles
with pkilling.

The NOTITLE command makes a player unable to set their own title.
This is used to punish players who use the title for swearing,
threats, etc....

### `TWIT`

Trust: 103. Printed only to a character whose trust is 103 or higher. Source: `help.are:1314`.

Also answers to: `PARDON`.

Syntax: twit   <character>
        pardon <character>

TWIT sets the Twit flag on a player.  When set, the twit flag causes
any mobiles in a LAW room (all of Midgaard) to attack the player,
and the shopkeepers will not sell to the player.  Also, any player may
attack and kill a player with the twit flag, whether they can normally
pkill or not.

PARDON will remove the Twit flag if set.

### `RESTORE`

Trust: 106. Printed only to a character whose trust is 106 or higher. Source: `help.are:1340`.

Syntax: restore <character>
        restore room
        restore all

Restore restores full hit points, mana points, and movement points to the
target character.  It also heals poison, plague, and blindness.

Restore room (or restore with no argument) performs a restore on every player
in the room, restore all does the same for all connected players. Restore all
is only usable by creators and implementors.  Restore should be used sparingly
or not at all.

### `SLAY`

Trust: 107. Printed only to a character whose trust is 107 or higher. Source: `help.are:1354`.

Syntax: slay <character>

Slay kills a character in cold blood, no saving throw.  Best not to use this
command on players if you enjoy being a god.

### `RECOVER`

Trust: 102. Printed only to a character whose trust is 102 or higher. Source: `help.are:1373`.

Syntax: recover <character>

Recover transfers the target character to their default recall point.
You may only recover a character who is either cursed, or is stuck in
a no-recall area.

### `HOLYLIGHT`

Trust: 102. Printed only to a character whose trust is 102 or higher. Source: `help.are:1432`.

Also answers to: `INVIS`, `WIZINVIS`.

Syntax: holylight
        wiznvis <level>

Holylight is a toggle that allows you to see (almost) every character and
mobile in the game.  With holy light, you can see what's in the game more
easily.  Without holy light, you can see what mortal players see.

Wizinvis takes a level argument, and will mke you invisible to all players of
a lower level than your invisibility level.  It defaults to the maximum
(your level) if no argument is given.  Wizi 110 characters are totally
invisible.

### `INCOGNITO`

Trust: 102. Printed only to a character whose trust is 102 or higher. Source: `help.are:1446`.

Also answers to: `GHOST`.

Toggling your incognito status will hide your presence from people outside the
room you are in, but leave you visible to those who are with you.
Toggling your ghost status will do the exact opposite, making you invisible
to anyone in the same room as you, but visible to those outside the room.
While ghost is set, you will still appear visible to all characters in the
game through the 'who' command. (depending on your wizinv level)
Both take a level argument similar to wizinvis, people at that level
or higher can see you regarless of location.
These flags are mutually exclusive, turning on one will automatically turn
the other off.

### `PEACE`

Trust: 104. Printed only to a character whose trust is 104 or higher. Source: `help.are:1508`.

Syntax: peace

Peace causes all characters in a room to stop fighting. It also strips the
AGGRESSIVE bit from mobiles.

### `PROTECT`

Trust: 109. Printed only to a character whose trust is 109 or higher. Source: `help.are:1528`.

Syntax: protect <character>

Protect is used to protect a character from unwanted snooping.  Removing
protected status from a character WILL be seen by that character.

### `LOG`

Trust: 105. Printed only to a character whose trust is 105 or higher. Source: `help.are:1535`.

Also answers to: `SNOOP`.

Syntax: log   <character>
        log   all
        snoop <character>

Log <character> causes all of a character's commands to be logged into
the server's log file.  Like Freeze, it is a permanent character toggle.
Logs may only be used by creators and implementors, and should be accompanied
by mail to the implementors.

Certain commands (Password) are protected against log.  Conversely, certain
commands (especially immortal commands) are always logged.

Log all logs all character commands.  It is a server-wide toggle; it does not
persist across reboots. Please do not use this unless you tell the imps.

Snoop shows you a copy of all the input and output going to a character.
The character must have an open channel.  You may snoop more than one
character at a time. Try to respect privacy.

Snoop yourself to cancel all outstanding snoops.

### `SWITCH`

Trust: 103. Printed only to a character whose trust is 103 or higher. Source: `help.are:1558`.

Also answers to: `RETURN`.

Syntax: switch <character>
        return

Switch switches you into the body of another character (who must not
already have a descriptor, e.g. you can't switch into a PC). You also cannot
switch into link-dead PCs.

Return returns you to your original body.

### `WIZSLAP`

Trust: 105. Printed only to a character whose trust is 105 or higher. Source: `help.are:1598`.

Syntax: wizslap <character>

Wizslap is a mild punishment used against an unruly character.  This
teleports the victim to a random room, and sets the weaken spell on
them for a period of 5 game hours.

## Related

- [Staff rules](../policy/staff-rules.md)
- [Staff world control](world.md)
- [Staff tools](../../operations/staff-tools.md)
