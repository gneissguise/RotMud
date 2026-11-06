# Session and Account

**Status:** Reference. The `help` topics the server prints for a logged-in
player about their own session. Reproduced from the loaded help data by
`tools/generate_help_docs.py` and checked against it on 2026-11-05.

These are the topics about the account rather than the world: naming a
character, setting a password, leaving, and starting over. `help quit` is the
topic that matters most, because the server saves on the way out.

## Topics

| Topic | Trust | Source |
| --- | --- | --- |
| `DEAF` | -1 | `help.are:50` |
| `AFK` | -1 | `help.are:59` |
| `DESCRIPTION` | 0 | `help.are:810` |
| `PASSWORD` | 0 | `help.are:821` |
| `TITLE` | 0 | `help.are:830` |
| `QUIT` | 0 | `help.are:983` |
| `SUICIDE` | 0 | `rot.are:399` |
| `REROLL` | 0 | `rot.are:408` |
| `TIER` | 0 | `rot.are:424` |

## Topics in full

### `DEAF`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `help.are:50`.

The deaf toggle turns off incoming tells, helpfull if you are being bombarded
by messages from other players.  You can still use reply (see 'help reply') to
reply to people who were telling you before you went deaf, although you
cannot reply to a deaf person unless you or they are a diety (it's mostly
useful for sending a quick "I'm being spammed so I went deaf" message to
a person).

### `AFK`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `help.are:59`.

Typing AFK puts your character in a tell-saving mode as follows: any tell
to you is stored in a special buffer, and can be seen later by typing
recall.  This is useful when you need to leave the mud for 5 or 10 minutes,
but don't want to miss tells.  AFK shows up in your prompt until it is
turned off.

Tells to link-dead players are stored in a similar fashion, and can also be
seen by typing replay (unless, of course, the character logs off before
reading them).

### `DESCRIPTION`

Trust: 0. Every character sees this. Source: `help.are:810`.

Also answers to: `DESC`.

Syntax: description <string>
Syntax: description + <string>
Syntax: description -

Sets your long description to the given string.  If the description string
starts with a '+', the part after the '+' is appended to your current
description, so that you can make multi-line descriptions. You can delete
lines by uses description -.

### `PASSWORD`

Trust: 0. Every character sees this. Source: `help.are:821`.

Syntax: password <old-password> <new-password>

PASSWORD changes your character's password.  The first argument must be
your old password.  The second argument is your new password.

The PASSWORD command is protected against being snooped or logged.

### `TITLE`

Trust: 0. Every character sees this. Source: `help.are:830`.

Syntax: title <string>

Sets your title to a given string.

The game supplies a title when your character is created and when you
advance a level.  You can use TITLE to set your title to something else.

### `QUIT`

Trust: 0. Every character sees this. Source: `help.are:983`.

Also answers to: `RENT`, `SAVE`.

Syntax: QUIT
Syntax: RENT ... not!
Syntax: SAVE

SAVE saves your character and object.  The game saves your character every
15 minutes regardless, and is the preferred method of saving.  Typing save
will block all other command for about 20 seconds, so use it sparingly.
(90+ players all typing save every 30 seconds just generated too much lag)

Some objects, such as keys and potions, may not be saved.

QUIT leaves the game.  You may QUIT anywhere.  When you re-enter the game
you will be back in the same room.

QUIT automatically does a SAVE, so you can safely leave the game with just one
command.  Nevertheless it's a good idea to SAVE before QUIT.  If you get into
the habit of using QUIT without SAVE, and then you play some other mud that
doesn't save before quitting, you're going to regret it.

There is no RENT in this mud.  Just SAVE and QUIT whenever you want to leave.

### `SUICIDE`

Trust: 0. Every character sees this. Source: `rot.are:399`.

Also answers to: `DELETE`.

Use the delete command to erase unwanted characters, so the name will be
available for use.  This command must be typed twice to delete a character,
and you cannot be forced to delete.  Typing delete with an argument will
return your character to 'safe' status if you change your mind after the
first delete.  Second tier players should use reroll to recreate a
character, instead of the delete command.

### `REROLL`

Trust: 0. Every character sees this. Source: `rot.are:408`.

The reroll command may be used once you reach hero status in the first
tier of classes, or at any time while playing a second tier character.
This command must be typed twice to reroll a character, and you cannot
be forced to reroll.  Typing reroll with an argument will return your
character to 'safe' status if you change your mind after the first reroll.

After typing reroll the second time, you will be forced to quit.  When
you reconnect, you will have to re-create your character, but will be
given the second tier classes to choose from, instead of the first tier
classes. (see 'help tier')

After rerolling, you will start out in your new class at level 1, so
this command is similar to deleting and recreating your character.

### `TIER`

Trust: 0. Every character sees this. Source: `rot.are:424`.

There are currently fourteen classes in ROT, split into two tiers.
1st tier classes:
   mage  cleric  thief  warrior  ranger  druid  vampire
2nd tier classes:
   wizard  priest  mercenary  gladiator  paladin  sage  lich

The second tier classes are notably stronger than the first tier
classes, but you cannot create a character in these classes until
you reach the hero level in a first tier class. (see 'help reroll')

You DO NOT have to choose the second tier class that is in the same
slot as the first tier class, ie: a mage does not have to become
a wizard, you are given the option of choosing any of the classes.

Because of the strength difference between the tiers, player killing
and player stealing is forbidden between the tiers.

## Related

- [Preferences](preferences.md)
- [Information and status](information.md)
- [The in-game help index](../README.md)
