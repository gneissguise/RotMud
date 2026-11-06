# Staff Rules

**Status:** Reference. The `help` topics the server prints for an immortal
reading the conduct expected of them. Reproduced from the loaded help data by
`tools/generate_help_docs.py` and checked against it on 2026-11-05.

What an immortal may and may not do, the duty ladder by rank, and the two
channel topics an immortal is expected to understand.

`help commandments` is the one page every new immortal is told to read.

## Topics

| Topic | Trust | Source |
| --- | --- | --- |
| `WIZNET` | -1 | `help.are:1578` |
| `WIZHELP` | -1 | `help.are:1592` |
| `JOBS` | 102 | `rot.are:227` |
| `COMMANDMENTS` | 102 | `rot.are:263` |

## Topics in full

### `WIZNET`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `help.are:1578`.

Syntax: wiznet
        wiznet show
        wiznet status
        wiznet <field>

Wiznet is sort of an immortal news service, to show important events to
the wiznetted immortal.  Wiznet by itself turns wiznet on and off,
wiznet show lists all settable flags (they are not detailed here),
wiznet status shows your current wiznet settings, and wiznet <field> toggles
a field on and off.  The events should be self-explanatory, if they are not,
fiddle with them a while.  More events are available at higher levels.

### `WIZHELP`

Trust: -1. Every character sees this, and the keyword line is not printed. Source: `help.are:1592`.

Syntax: wizhelp

Wizhelp provides a list of all the immortal commands.

### `JOBS`

Trust: 102. Printed only to a character whose trust is 102 or higher. Source: `rot.are:227`.

This is a partial list of what a god of any given level should be doing. It is
not complete yet.

Angels:(102-104)
Angels and higher level gods may not assist mortals directly in any way.
An Angel's main job is to help with quests (via switch), or possibly run
small quest of their own -- but the rewards should be minimal.

Deities:(105-106)
Deities have two main roles: reimbursement and quest running.  Be skeptical
on reimburses, don't just hand out every piece of gear.  I suggest limiting
reimbursements to 10 items at a time, and make sure that you do not load things
at too high a level (new format items have hard-coded levels, so are not a
problem).  vnum and stat are useful for this.  You can draft Angels to help you
run a quest, and please note that quests should NOT have huge rewards -- the
main point should be to have fun.  Deities have no business trying to enforce
rules -- the most you should do to a player is a NOCHANNEL or similar light
punishment.

Gods:(107-109)
Gods can run quests just like Deities, and it's nice to do reimbursements too.
However, the main role of a God is keeping the peace.  Gods can enforce (but
not create rules), using the various NOTELL-class commands, as well as deny,
purge, freeze, and ban (but be careful with these commands!)  Gods are expected
to help make the mud run more smoothly, power trips are strictly verbotten.

Not fufilling the roles of your office can result in demotion or deletion.

### `COMMANDMENTS`

Trust: 102. Printed only to a character whose trust is 102 or higher. Source: `rot.are:263`.

Also answers to: `LAWS`, `GOD RULES`, `GODS`.

                         **********************
                         ** The Rules of ROT **
                         **********************

1)  Do not kill mortals, do not kill mortals, do not kill mortals.
    This includes transferring/summoning them to aggressive mobs.

2)  Do not cheat for ANY mortal in ANY way, especially your own.
    Unless of course you LIKE deletion. Yes this includes tanking,
    healing/restoring, casting protection spells <armor, sanct>,
    and softening up or altering mobs.

3)  Do not transfer or summon mobs to mortals or mortals to mobs.
    They have legs, if they want to kill a mob, they can easilly
    go there themselves.

4)  DO NOT kill the shopkeepers for any reason at ALL.

5)  DO NOT use reboot.  <--- Note, simple English.

6)  Do not give out free equipment.  You don't need to win brownie
    points with the mortals.  Quest are fine but handing out items
    isn't.

7)  A note on quests: Quests are a good thing, more or less, BUT
    do not give out overly extravagant prizes.  Exercise some
    common sense here folks.  Do not load items more than 4 levels
    below their normal level (i.e. no level 5 ogre gauntlets).

8)  Do not undermine the authority of a higher level god.  If you
    see that someone has been frozen or nochannelled do not restore
    their priveleges.  They are being punished for a reason.

9)  Do not try to overrule each other.

10) Trusted mortals:  Do not use your god powers to help your mortal
    character.  If you do, your trust will be taken away.

## Related

- [Staff moderation](../staff/moderation.md)
- [Staff channels](../staff/channels.md)
- [Player rules](player-rules.md)
