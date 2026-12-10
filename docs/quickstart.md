# Quickstart

**Status:** Operator guide. The run and connect commands on this page were
checked against this build on 2026-12-07.

Five minutes from a clone to a fight, a shop, and a live admin REPL.

## 1. Build and run

```bash
dotnet build RotMud.slnx
dotnet test --solution RotMud.slnx
dotnet run --project src/RotMud.Server/RotMud.Server.csproj
```

That is the managed, JIT route: `dotnet build` writes
`src/RotMud.Server/bin/Debug/net11.0/RotMud.Server.dll`, and `dotnet run` starts it. The other
routes are:

| Goal | Route |
| --- | --- |
| Optimised managed build | `dotnet build RotMud.slnx -c Release`, then `dotnet run -c Release --project src/RotMud.Server/RotMud.Server.csproj` |
| Built DLL or apphost | run `dotnet bin/Release/net11.0/RotMud.Server.dll` or `./bin/Release/net11.0/RotMud.Server` from `src/RotMud.Server` |
| Native AOT executable | `dotnet publish src/RotMud.Server/RotMud.Server.csproj -c Release -r linux-x64 -o ./publish`, then `./publish/RotMud.Server` |
| Framework-dependent or self-contained publish | [the publish table](development/build-and-run.md#publish) |
| One suite, a filter, or the built test executable | [the test table](development/build-and-run.md#test) |

`dotnet run` uses the `http` launch profile, which binds `http://localhost:5286`. Pass
`--no-launch-profile` for `http://localhost:5000`, or set `ASPNETCORE_URLS` for any other address.
[Build, test, run, and publish](development/build-and-run.md) lists every route with the output each
one produces.

The boot prints what it loaded. These are the lines worth reading:

```text
Migrations: 0 applied, 0 pending, at version 2.
Character store ready at .../content/data/rotmud.db (schema 2).
Boot phase 1 read 62 area files, 3 licence help entries, and 16 songs from .../content/area.
Boot phase 1 read 5 extra help entries from .../content/game-help.are.
World ready with 62 areas, 4072 rooms, 352 help entries, 244 socials, 16 songs, 0 diagnostics.
Reset 62 areas: 2803 mobiles and 2911 objects are alive.
```

If `Now listening on:` is followed by a different port, use that one in the next
step.

## 2. Connect

Open the URL the boot printed in a browser. The page is a real terminal: it
connects to `/ws` on its own, draws the server's colours through xterm.js, keeps
5000 lines of scrollback, and hides a password as it is typed. The `http` launch
profile binds `http://localhost:5286`; `--no-launch-profile` binds
`http://localhost:5000`.

Any WebSocket client works too, with text frames as player input. `websocat`
needs `--no-line`, or its line mode turns the server's line breaks into spaces:

```bash
websocat --text --no-line ws://localhost:5286/ws
```

The server sends `server.hello` on upgrade, so a name can be the first line. Add
`--binary-prefix='@BIN@'` when you also want to see or send the binary control
frames. The README has a minimal Node example, and
[the WebSocket protocol](protocol/websocket.md) is the frame contract.

## 3. Log in

A name that does not exist starts character creation: a name confirmation, the
password twice, race, sex, class, alignment, an optional customization menu, and
a weapon pick. A name that exists asks for its password. Either way the message
of the day follows, and it pages on `[Hit Return to continue]` before the first
prompt. This is the real session, ANSI colour stripped:

```text
Welcome to RotMud, a C# port of the RoT 1.4 codebase.
Based on RoT 1.4, copyright 1996-1997 Russ Walsh, which builds on
ROM 2.4 beta, copyright 1993-1994 Russ Taylor, on Merc Diku Mud,
and on Diku Mud.
Diku Mud is copyright (C) 1990, 1991 by Sebastian Hammer,
Michael Seifert, Hans Henrik Staerfeldt, Tom Madsen, and Katja Nyboe.
Type 'credits' or 'help diku' for the full credits.
What name do you wish to use? torvold
Password:
Welcome to ROT 1.4.  Please do not feed the immortals.
```

The banner is required by the upstream licences. Do not trim it; see
[THIRD-PARTY-NOTICES.md](../THIRD-PARTY-NOTICES.md).

## 4. Look around

```text
> stand
You wake and stand up.
By the Temple Altar [Room 3054]
  You are by the temple altar in the northern end of the Temple of Thoth.
A huge altar made from white polished marble is standing in front of you and
behind it is a ten foot tall sitting statue of Thoth, the God of light.
[..........S.] A healer is here, selling spells.

> score
You are Torvold the Implementor
Level 110,  17 years old.
Race: titan  Sex: female  Class:  sage
You have 922/6290 hit, 1088/5820 mana, 1003/1260 movement.
You have 219 practices and 50 training sessions.
You are carrying 64/1000 items with weight 133/1000000 pounds.
Str: 25  Int: 25  Wis: 25  Dex: 25  Con: 25
You have 0 platinum, 18 gold and 0 silver coins.
Armor: pierce: -1467  bash: -1468  slash: -1467  magic: -1391
```

`[Room 3054]` appears because that account is an Implementor. A mortal sees the
title only.

## 5. Read what you carry

```text
> equipment
You are using:
<worn on finger>    [....H..] an engraved ((+*+)) ring
<worn around neck>  [....G..] laerkai life
<worn on torso>     [....H..] laerkai might
<primary wield>     an ionic torque wrench
<used as light>     [V...G..] flame of balance

> inventory
You are carrying:
[V...GH.] L.70 Magical Robe
[....G..] a lava lamp
a map of the city of Midgaard
a survival pack
```

The bracket in front of a line is the object's status: `V` invisible, `G`
glowing, `H` humming, and so on. `L.70` is the instance level. Both lists page
when they are long.

## 6. See who is on

```text
> who
Visible Immortals:
[IMP Titan  Sag] Torvold the Implementor
Visible Mortals:
Players found: 1   Most on today: 1
```

## 7. Open the admin REPL

The admin language is part of the one application and evaluates the live world. It is off by default.
Enable it with an environment variable and a token, then log an immortal in so the REPL has an
operator to name:

```bash
RotMud__Repl__Enabled=true \
RotMud__Repl__Token=change-me \
RotMud__Scripting__Mode=InProcess \
dotnet run --project src/RotMud.Server/RotMud.Server.csproj
```

The listener binds `127.0.0.1:4040`. Each `EVAL` frame names an in-play immortal (here the shipped
`Torvold`) and carries base64 code:

```bash
printf 'HELLO change-me\nEVAL %s %s\nQUIT\n' \
  "$(printf Torvold | base64)" \
  "$(printf '1 + 1' | base64)" | nc 127.0.0.1 4040
```

```text
OK
BEGIN
Mg==
END
```

`Mg==` is base64 for `2`. The listener is loopback only, answers a wrong token with `DENY`, and
answers a name that is not an in-play immortal with `ERROR`. It never starts without a token.
The in-game `eval` command uses the same language with `RotMud__Scripting__Mode=InProcess` and no
socket. The full language is in the [REPL guide](scripting/repl-guide.md) and the
[Native AOT reference](development/aot.md).

## 8. Where next

| You want to | Read |
| --- | --- |
| Understand the loop and the threading boundary | [Topology](architecture/overview.md) |
| Know every command and what it refuses | [Command dispatch](reference/commands.md) |
| Run a server in production | [Runbook](operations/runbook.md) |
| Build areas in game | [OLC editors](scripting/olc.md) |
| Script a mobile | [MobProgs](scripting/mobprogs-and-roslyn.md) |
| Work on the code | [Testing](development/testing.md) |
