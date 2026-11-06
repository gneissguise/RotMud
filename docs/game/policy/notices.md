# Login Notices

**Status:** Reference. The `help` topics the server prints for a player
reading what the server prints as they connect. Reproduced from the loaded
help data by `tools/generate_help_docs.py` and checked against it on
2026-11-05.

The message of the day, the immortal message of the day, and the greeting
block a connection sees before it asks for a name.

The five greeting records are placeholders in the shipped data, and the port
prints the login banner instead, but the topics still answer.

## Topics

| Topic | Trust | Source |
| --- | --- | --- |
| `LOGIN` | -1 | `rot.are:158` |
| `GREETING1` | -1 | `rot.are:161` |
| `GREETING2` | -1 | `rot.are:166` |
| `GREETING3` | -1 | `rot.are:171` |
| `GREETING4` | -1 | `rot.are:176` |
| `GREETING5` | -1 | `rot.are:181` |
| `MOTD` | -1 | `rot.are:196` |
| `IMOTD` | 102 | `rot.are:215` |

## Topics in full

### `LOGIN`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `rot.are:158`.

What name do you wish to use?

### `GREETING1`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `rot.are:161`.

         This is Greeting #1

### `GREETING2`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `rot.are:166`.

         This is Greeting #2

### `GREETING3`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `rot.are:171`.

         This is Greeting #3

### `GREETING4`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `rot.are:176`.

         This is Greeting #4

### `GREETING5`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `rot.are:181`.

         This is Greeting #5

### `MOTD`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `rot.are:196`.

\* You are responsible for knowing the rules (type 'rules').  Ignorance of
  the rules is no excuse.
\* Important commands: help, commands, news, notes
\* Use the delete command to erase unwanted characters.
\* Use COLOR to turn on the color codes.
\* Use SECOND to wield a second weapon.
\* Use HELP FLAGS to get a list of the affect flags.
\* Use HELP CLANRULES for a list of clan specific rules.

\*** IMPORTANT: See the HELP VOODOO file!!!

 Visit us on the web at:
   http://www.rot.com/rot/

[Hit Return to continue]

### `IMOTD`

Trust: 102. Printed only to a character whose trust is 102 or higher. Source: `rot.are:215`.

Welcome Immortal!

You are responsible for following the laws of immortal behavior.

\* Type 'help laws' for the rules you are
  expected to follow as an Imm.
\* Type 'help jobs' to get some idea of what you should be doing.

 [Hit Return to continue]

## Related

- [Legal notices](../legal/credits.md)
- [Player rules](player-rules.md)
- [Session and account](../player/session.md)
