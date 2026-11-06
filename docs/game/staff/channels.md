# Staff Channels

**Status:** Reference. The `help` topics the server prints for an immortal
speaking on a staff channel. Reproduced from the loaded help data by
`tools/generate_help_docs.py` and checked against it on 2026-11-05.

The channel verbs that only immortals hold, and the two topics that explain
the wiznet and the help listing behind it.

`smote` is the staff emote: it reaches every immortal and never a player.

## Topics

| Topic | Trust | Source |
| --- | --- | --- |
| `SMOTE` | 102 | `help.are:687` |
| `ECHO` | 102 | `help.are:1393` |
| `IMMTALK` | 102 | `help.are:1569` |

## Topics in full

### `SMOTE`

Trust: 102. Printed only to a character whose trust is 102 or higher. Source: `help.are:687`.

Syntax: smote <action>

Smote works exactly like pmote, except you must place your name somewhere in
the string, and it will show that string to everyone in the room.

### `ECHO`

Trust: 102. Printed only to a character whose trust is 102 or higher. Source: `help.are:1393`.

Also answers to: `GECHO`, `PECHO`.

Syntax: echo  <message>
        gecho <message>
        pecho <character> <message>

These commands all perform similar functions.  Echo sends the message to
all characters in the same room as the user, with no indication of who sent
it.  Gecho does the same for all players connected to the game, and pecho
sends the message to the player specified as the target.  Any higher-level
god will see a prompt in front of your message, informing him or her that it
is an echo.

### `IMMTALK`

Trust: 102. Printed only to a character whose trust is 102 or higher. Source: `help.are:1569`.

Also answers to: `:`.

Syntax: immtalk <message>
        immtalk

Immtalk sends a message to all immortals.  : is a synonym for immtalk.
Using this command with no argument turns off the immortal channel (or
turns it back on).

## Related

- [Staff moderation](moderation.md)
- [Staff world control](world.md)
- [Wiznet systems](../../systems/communication.md)
