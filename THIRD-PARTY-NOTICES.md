# Third-party notices

RotMud is a C# reimplementation of **RoT 1.4** (Rivers of Time), which is itself a
derivative of **ROM 2.4 beta**, **Merc Diku Mud**, and **DikuMud**. Almost every
game rule in this repository comes from that code.

The MIT licence in [LICENSE](LICENSE) covers the original C# code only. It does
**not** apply to the ported behaviour, and it does not relicense any upstream
material. The upstream terms below govern this repository as a whole and bind
anyone who distributes it or runs the game.

The authoritative files also ship inside the unmodified reference tree at
`rot14-src/doc/`: `license.doc` (DikuMud), `license.txt` (Merc), `rom.license`,
`rom.credits`, and `rot.license`. The copies below exist so the terms travel
with a distribution that omits the reference tree.

## Attribution chain

| Layer | Copyright | Terms |
| --- | --- | --- |
| DikuMud | 1990, 1991 Sebastian Hammer, Michael Seifert, Hans Henrik Staerfeldt, Tom Madsen, Katja Nyboe | `rot14-src/doc/license.doc` |
| Merc Diku Mud | 1992, 1993 Michael Chastain, Michael Quan, Mitchell Tse | `rot14-src/doc/license.txt` |
| ROM 2.4 beta | 1993, 1994 Russ Taylor | `rot14-src/doc/rom.license` |
| RoT 1.4 | 1996, 1997 Russ Walsh | `rot14-src/doc/rot.license` |
| RoT 1.4 with OLC, 2023 distribution | Packaged by <jordan@itbacon.com>; the engine is Russ Walsh's | `rot14-src/README`, archive below |
| RotMud C# port | 2026 Justin Greisiger Frost | [LICENSE](LICENSE) |

## Provenance of the reference tree

`rot14-src/` is the **RoT MUD v1.4 with OLC 2023** distribution, downloaded
unmodified from its publisher:

| Item | Value |
| --- | --- |
| Announcement | <https://itbacon.com/2023/09/11/rot-mud-v1-4-with-olc-2023/> |
| Archive | <https://itbacon.com/mud/files/rot1.4wolc2023.tgz> |
| Archive author and provider | <jordan@itbacon.com> |
| Published | 11 September 2023 |
| Archive size | 1,410,991 bytes |
| Archive SHA-256 | `537f9958dc9c7af0a68a1f3eebcb16a8c80399d102d135435a51043d40160a7a` |

The publisher describes it as RoT 1.4 with OLC, adjusted so that it compiles on
a current Ubuntu, and its `rot14-src/README` records the few changes made: the
default port is 4001 with the who-file trigger on 4080, `rot.who` is written
under `/tmp`, and the Midgaard donation pit changed from a container to a pit so
that `donate` works. The packaging is that publisher's; the engine, its
mechanics, and its copyright remain Russ Walsh's RoT 1.4, under the terms
reproduced below.

Verify the copy the port was built against, from the repository root:

```bash
curl -sSLO https://itbacon.com/mud/files/rot1.4wolc2023.tgz
sha256sum rot1.4wolc2023.tgz
tar xzf rot1.4wolc2023.tgz
diff -r rot1.4wolc2023 rot14-src
rm -rf rot1.4wolc2023 rot1.4wolc2023.tgz
```

As checked on 2026-12-03, the archive is 184 files and `diff -r` reports no
difference against the committed tree, so the reference tree can be re-verified
against the download at any time. `rot14-src/` is never edited, regenerated, or
reformatted, which is what keeps that comparison meaningful and keeps the
upstream notices shipping with it.

## How each obligation is met

| Obligation | Source | Where |
| --- | --- | --- |
| No profit, no charging for distribution | Diku, Merc, ROM, RoT | MIT grants no commercial rights over upstream material; operators must not charge. Stated in [README](README.md). |
| Do not remove copyright notices from the supplied sources | Diku, Merc | `rot14-src/` is committed unmodified and treated as read-only ground truth. |
| The Diku licence must always travel with copies | Diku | Reproduced verbatim below and present at `rot14-src/doc/license.doc`. |
| Original authors' names in the login sequence | Diku | `LoginOptions.Banner` in `src/RotMud.Server/Net/LoginOptions.cs`. Covered by `LicensingComplianceTests`. |
| A `credits` command with names, addresses, and the DikuMud notice | Diku | `CreditsCommand` resolves `help diku`, which is the shipped entry in `content/area/help.are`. |
| `help merc` reports the Merc terms | Merc | `content/area/rot.are`, the `MERC` entry, which is the shipped Merc 2.1 help; `content/licensing.are` carries a fallback for a corpus that lacks it. |
| Login notice for ROM 2.4 and RoT 1.4 | ROM, RoT | `LoginOptions.Banner`. |
| `help rom` and `help rot` readable by every player | ROM, RoT | `content/area/rot.are`, level `-1` entries; `content/licensing.are` carries fallbacks. |
| Do not name the game ROM or Rivers of Mud | ROM | The game is named RotMud and describes itself as a port of RoT 1.4. |
| Game must stay reachable from the internet | RoT | Operator duty, documented in [README](README.md) and `docs/operations/runbook.md`. |
| Notify the DikuMud creators and the ROM author before opening the game | Diku, ROM | Operator duty, documented in [README](README.md) and `docs/operations/runbook.md`. Cannot be automated. |
| Help text from the reference tree that the boot never loaded | RoT | `content/game-help.are` copies four records: three clan pages from `rot14-src/area/helpclan.are` and the surrender page from `rot14-src/doc/surrender.hlp`. The wording is unmodified; the only change is the tilde and section terminators those two files are missing. |

The C# port adds no restriction of its own. Do not stub out `credits`, do not
edit the `diku`, `merc`, `rom`, or `rot` help entries, and do not trim the
banner credits even when rebranding the game. The `story` help entry in
`content/game-help.are` is the port's own text, not upstream material.

## DikuMud license (`license.doc`)

The following block is a verbatim copy. The Nordic characters appear as the
seven-bit transliterations used by the original file.

```text
/* ************************************************************************
*  Copyright (C) 1990, 1991                                               *
*  All Rights Reserved                                                    *
************************************************************************* */

                             DikuMud License

                      Program & Concept created by


Sebastian Hammer
Prss. Maries Alle 15, 1
1908 Frb. C.
DENMARK
(email quinn@freja.diku.dk)

Michael Seifert
Nr. Soeg. 37C, 1, doer 3
1370 Copenhagen K.
DENMARK
(email seifert@freja.diku.dk)

Hans Henrik St{rfeldt
Langs} 19
3500 V{rl|se
DENMARK
(email bombman@freja.diku.dk)

Tom Madsen
R|de Mellemvej 94B, 64
2300 Copenhagen S.
DENMARK
(email noop@freja.diku.dk)

Katja Nyboe
Kildeg}rdsvej 2
2900 Hellerup
31 62 82 84
DENMARK
(email katz@freja.diku.dk)


This document contains the rules by which you can use, alter or publish
parts of DikuMud. DikuMud has been created by the above five listed persons
in their spare time, at DIKU (Computer Science Instutute at Copenhagen
University). You are legally bound to follow the rules described in this
document.

Rules:

   !! DikuMud is NOT Public Domain, shareware, careware or the like !!

   You may under no circumstances make profit on *ANY* part of DikuMud in
   any possible way. You may under no circumstances charge money for
   distributing any part of dikumud - this includes the usual $5 charge
   for "sending the disk" or "just for the disk" etc.
   By breaking these rules you violate the agreement between us and the
   University, and hence will be sued.

   You may not remove any copyright notices from any of the documents or
   sources given to you.

   This license must *always* be included "as is" if you copy or give
   away any part of DikuMud (which is to be done as described in this
   document).

   If you publish *any* part of dikumud, we as creators must appear in the
   article, and the article must be clearly copyrighted subject to this
   license. Before publishing you must first send us a message, by
   snail-mail or e-mail, and inform us what, where and when you are
   publishing (remember to include your address, name etc.)

   If you wish to setup a version of DikuMud on any computer system, you
   must send us a message , by snail-mail or e-mail, and inform us where
   and when you are running the game. (remember to include
   your address, name etc.)


   Any running version of DikuMud must include our names in the login
   sequence. Furthermore the "credits" command shall always cointain
   our name, addresses, and a notice which states we have created DikuMud.

   You are allowed to alter DikuMud, source and documentation as long as
   you do not violate any of the above stated rules.


Regards,



The DikuMud Group


Note:

We hope you will enjoy DikuMud, and encourage you to send us any reports
on bugs (when you find 'it'). Remember that we are all using our spare
time to write and improve DikuMud, bugs, etc. - and changes will take their
time. We have so far put extremely many programming hours into this project.
If you make any major improvements on DikuMud we would be happy to
hear from you. As you will naturally honor the above rules, you will receive
new updates and improvements made to the game.
```

## Merc Diku Mud license (`license.txt`)

The following block is a verbatim copy.

<!-- markdownlint-disable MD010 -->

```text
Merc Release 2.1
Sunday 01 August 1993

Furey	mec@shell.portal.com
Hatchet	hatchet@uclink.berkeley.edu
Kahn	michael@uclink.berkeley.edu



=== Copyright and License Terms

Diku Mud is copyright (C) 1990, 1991 by Sebastian Hammer, Michael Seifert,
Hans Henrik St{rfeldt, Tom Madsen, and Katja Nyboe.  Their license agreement
is in the file 'license.doc'.

Merc Diku Mud is a derivative of the original Diku Mud and is subject to their
copyright and license agreement.  Merc Diku Mud contains substantial
enhancements to Diku Mud.  These enhancements are copyright 1992, 1993 by
Michael Chastain, Michael Quan, and Mitchell Tse.

In order to use Merc you must follow the Diku license and our license.  The
exact terms of the Diku license are in the file 'license.doc'.  A summary of
these terms is:

	-- No resale or operation for profit.
	-- Original author's names must appear in login sequence.
	-- The 'credits' command must report original authors.
	-- You must notify the Diku creators that you are operating a Diku mud.

Our license terms are:

	-- Copyrights must remain in original source.
	-- 'Help merc' must report our help text, as shipped.

Notice that our license terms don't include keeping our names in the login
sequence.  If you want to keep a line in there referring to Merc, or referring
to us by name (Furey, Hatchet, and Kahn), we'd appreciate that, but we don't
require it.  But you must keep the original Diku authors in the login sequence.

If you do not follow these license terms, we will ask you to comply.  If that
doesn't work, then we will talk to your system administrators (not about your
running a mud, but on the grounds that you're using our copyrighted software
without permission).

These are very generous terms for any software.  If you don't want to accept
them, feel free to run some other software, or write your own.
```

<!-- markdownlint-enable MD010 -->

## ROM 2.4 license (`rom.license`)

The following block is a verbatim copy.

```text
In compiling this code, you have agreed to the following restrictions on
any operating version of ROM code:

1) following all guidelines in the diku license (contained in the file
   license.doc)
2) following all guidelines in the Merc license (contained in the file
   license.txt)
3) The login message to your mud must contain a notice that it is based
   on ROM 2.4 beta, copyright 1993 - 1994 Russ Taylor.  The help files
   must include a ROM entry, readable by all players, and unaltered
   from the file included with the source code, except as authorized
   by the ROM authors.
4) Before opening a ROM-based mud, you must send email to the author
   (rtaylor@pacinfo.com), so that I can keep track of sites for
   future code releases.
5) Any use of the term Rivers of Mud remains the exclusive copyright of
   Russ Taylor, this includes the sole right to release future versions
   of ROM source code, and the title Rivers of Mud and ROM as pertains to
   a mud.  Names such as John's ROM, AnotherROM, and JustaROM are also
   forbidden.  Permission to use the name Rivers of Mud has been granted
   to Zump, the current ROM implementer, his mud will remain the only one
   with that privilige.  As a coder, you have full rights to release your
   own derivatives of the ROM code, provided they follow the restrictions of
   this license, contain all appropriate README and credits files, and are
   properly labelled as being derivatives of the ROM 2.4 code (just as ROM
   is itself a derivative of Gamma 0.0 and Merc 2.1 code).
6) Anyone not wishing to follow terms of the ROM license shall be obligated
   to delete all copies of this code in their possession.  This includes, but
   is not limited to, failure to display full credits for ROM, Merc, and Diku.
7) Collaboration with known Diku, Merc, or ROM license violators on any
   ROM code project is strictly forbidden without written permission from
   the ROM consortium (Russ Taylor, Gabrielle Taylor, and Brian Moore).
   This list includes, but is not limited to, Mike Krause (Vryce),
   Derek Snider (Thoric), and any other administrators involved in the muds
   Medievia and Realms of Despair.

(In English, this means that Alander is the only one allowed to release
ROM source code, as apposed to ROM derived source code, and that you
cannot call your mud ROM even though it uses ROM code.  You also aren't
allowed to deal with code thieves)

If you have any questions about this license, please send email to
rtaylor@pacinfo.com.
```

## RoT 1.4 license (`rot.license`)

The following block is a verbatim copy.

```text
In compiling this code, you have agreed to the following restrictions on
any operating version of RoT code:

1) following all guidelines in the diku license (contained in the file
   license.doc)
2) following all guidelines in the Merc license (contained in the file
   license.txt)
3) following all guidelines in the ROM license (contained in the file
   rom.license)
3) The login message to your mud must contain a notice that it is based
   on RoT 1.4, copyright 1996-1997 Russ Walsh.  The help files
   must include a RoT entry, readable by all players, and unaltered
   from the file included with the source code, except as authorized
   by the RoT author.
4) Any Mud based upon this software must be reachable from any system on the
   internet, barring network failures on either end.  The only exception
   to this clause is in the event of specific domains/machines being
   permbanned to remove spamming players that can not be removed in any
   other acceptable fashion.  In plain english, this clause forbids any
   mud based on this software from being locked to one specific system
   or network, or group of machines or networks to force people to enter
   the game through those systems.
5) Anyone not wishing to follow terms of the RoT license shall be obligated
   to delete all copies of this code in their possession.  This includes, but
   is not limited to, failure to display full credits for RoT, ROM, Merc,
   and Diku.

If you have any questions about this license, please send email to
russ@rot.com
```

## ROM 2.4 credits (`rom.credits`)

Copied verbatim from `rot14-src/doc/rom.credits` for completeness. These are in
addition to the Diku and Merc credits.

```text
(these are in addition to the standard credits listed for both the
diku dev team and the merc dev team)

The following people contributed to the ROM flavor of the merc base code:

Socials --
    Kelsey and Liralen

New, Improved Valhalla --
    Liralen

Puff's new special proc and improved poofin/poofout code --
    Seth

Maps and map shop --
    Ezra, Regnan (Olympus)

Nirvana zone --
    Forstall (mobiles rewritten by Alander)

Mob Factory --
    Pinkfloyd (originally written for ROM, mobiles rewritten by Alander)

Geographically correct Midgaard (tm) --
    Alander

Ideas and playtesting --
    Thousands of dedicated mudders around the world

New Thalos area was donated by Onivel of Jedi, who was also the originator
of the ASCII flags used in the zone files

Beta testing --
    Ken Blosser, Doug Araya, and Sherene Neil all helped with bugs reports
    and suggestions, saving a lot of headaches

ROM 2.4 was developed during my time with Moosehead mud, and the release
shares many of the features I wrote while I was there.  Additional code
was written by Seth Scott (the new poofin/poofout), and many contributions
and ideas from the Merc list were used.

The new features of 2.4 were largely produced in bull sessions with
Gabrielle (my wife) and Brian Moore, without whom this release wouldn't
have happened.  In particular, the new privacy code, furniture, and
wiznet are largely the results of Gabrielle's ideas.

Changes to the standard diku mob and object format, as well as the changes
to Merc 2.1 source code, were done by Alander over many a late night of
hair-pulling. Hope you enjoy it.

(my apologies if anyone was forgotten in this list)
```

## Bundled software

The browser client vendors one third-party library so a deployment does not depend on a CDN at
boot. It is MIT licensed, and the full text follows the pattern of the upstream licences above:
the copyright and permission notice travel with the code.

| Library | Version | Files | Terms |
| --- | --- | --- | --- |
| xterm.js (`@xterm/xterm`, `@xterm/addon-fit`, `@xterm/addon-webgl`) | 5.5.0, 0.10.0, 0.18.0 | `content/wwwroot/vendor/xterm/` | MIT, reproduced below |

`content/wwwroot/vendor/xterm/README.md` records the exact source URLs, the one change
applied to the published builds (the trailing source map reference is removed, because the maps
are not vendored), and the commands to re-vendor a new version. `LICENSE` in that directory carries
the upstream notice and, below it, the RotMud MIT notice covering the change, so a distribution
that copies only the bundled files still carries both.

The .NET runtime, ASP.NET Core, Roslyn, SQLite, Argon2, xUnit, and BenchmarkDotNet are consumed as
packages rather than vendored, so their notices ship inside the packages themselves and their
licences are recorded in the NuGet lock files. The same holds for the packages used only by the
tests and the gates: `coverlet.collector` (MIT), `FsCheck.Xunit` (BSD-3-Clause), `Microsoft.Playwright`
(Apache-2.0), and the three tools pinned in `.config/dotnet-tools.json`, `dotnet-reportgenerator-globaltool`
5.6.1 (Apache-2.0), `dotnet-stryker` 5.2.0 (Apache-2.0), and `sharpfuzz.commandline` 2.3.0
(Apache-2.0). None of them is modified, and each package's own licence file is authoritative over
this list.

## Development tools the scripts invoke

The test scripts call some programs as separate processes. Nothing in this row is vendored,
modified, or redistributed with RotMud: the repository holds no copy of any of them, a checkout runs
whatever version is on `PATH`, and the licences below bind a distributor who chooses to bundle one
alongside a copy of this code rather than RotMud itself.

| Tool | Version seen here | Licence | What invokes it |
| --- | --- | --- | --- |
| Grafana k6 | v2.4.0 | AGPL-3.0-or-later, as distributed by Grafana Labs | `tools/k6.sh`, `tools/smoke.sh`: the performance, load, stress, and smoke scenarios |
| Prometheus | v3.9.1 | Apache-2.0 | `tools/k6-stack.sh`: the store that receives a run's metrics |
| Grafana | v12.4.9 | AGPL-3.0-or-later, as distributed by Grafana Labs | `tools/k6-stack.sh`: the dashboard over that store |
| websocat | 1.14.1 | MIT | `tools/ws-journey.sh`: the terminal WebSocket session |
| socat | 1.8.1.3 | GPL-2.0 | `tools/repl-journey.sh`: the raw connection under the pty |
| `script` (util-linux) | 2.42.4 | GPL-2.0-or-later | `tools/repl-journey.sh`: the pty and the typescript that becomes the transcript |
| CPython | 3.14.10 | PSF-2.0 | Every script's JSON, CSV, socket, and SQLite work, including `tools/package_audit.py` |
| .NET SDK | 10.0 | MIT | Every script: build and test |
| gitleaks | optional | MIT | `tools/security-check.sh`, when it is installed |
| AFL++ (`afl-fuzz`) | optional | Apache-2.0 | `tools/fuzz.sh`, when it is installed and `FUZZ_AFL_SECONDS` is set |
| Chromium (Playwright build) | downloaded per machine | BSD-3-Clause and the licences of its components | `tools/playwright-install.sh`; the E2E suite drives it |

k6 is the one worth reading twice. Its AGPL-3.0-or-later terms would reach a modified k6 offered to
others over a network; RotMud runs it unmodified as a separate program and distributes no k6 binary,
so no k6 code is part of this repository or of a RotMud image, and the obligation that travels with
a RotMud distribution is the one in the table above rather than a source offer. An operator who
packages k6 into an image carries those terms from Grafana Labs.

Grafana reaches the same question from the other side. Its AGPL-3.0-or-later terms would reach a
modified Grafana offered to others over a network, and `tools/k6-stack.sh` runs it unmodified from
the image `compose.yaml` names, holding nothing of its own but a provisioned datasource and a
dashboard file, so no Grafana code is part of this repository and the file is configuration rather
than a derived work. Both containers are development tooling on loopback: RotMud does not serve a
dashboard to players, and an operator who puts one in front of others carries Grafana's terms from
Grafana Labs. Prometheus is Apache-2.0 and imposes no such condition beyond its notice.

### xterm.js license (`vendor/xterm/LICENSE`)

```text
Copyright (c) 2017-2019, The xterm.js authors (https://github.com/xtermjs/xterm.js)
Copyright (c) 2014-2016, SourceLair Private Company (https://www.sourcelair.com)
Copyright (c) 2012-2013, Christopher Jeffrey (https://github.com/chjj/)

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in
all copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN
THE SOFTWARE.
```
