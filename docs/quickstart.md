# Quickstart

**Status:** Operator guide. Every command and transcript on this page was run
against this build on 2026-11-04.

Five minutes from a clone to a fight, a shop, and a live C# session.

## 1. Build and run

```bash
dotnet build RotMud.slnx
dotnet test tests/RotMud.Tests/RotMud.Tests.csproj
dotnet run --project src/RotMud.Server/RotMud.Server.csproj
```

The boot prints what it loaded. These are the lines worth reading:

```text
Migrations: 0 applied, 0 pending, at version 2.
Character store ready at .../data/rotmud.db (schema 2).
Boot phase 1 read 62 area files, 3 licence help entries, and 16 songs from .../ROT1_4Src/area.
Boot phase 1 read 5 extra help entries from .../content/game-help.are.
World ready with 62 areas, 4072 rooms, 352 help entries, 244 socials, 16 songs, 0 diagnostics.
Reset 62 areas: 2803 mobiles and 2911 objects are alive.
```

If `Now listening on:` is followed by a different port, use that one in the next
step.

## 2. Connect

Open `http://localhost:5000` in a browser. The page is a real terminal: it
connects to `/ws` on its own, draws the server's colours through xterm.js, keeps
5000 lines of scrollback, and hides a password as it is typed.

Any WebSocket client works too, with text frames as player input:

```bash
node one-liner.mjs ws://localhost:5000/ws
```

## 3. Log in

A name that does not exist starts character creation: password, race, sex,
class, alignment, an optional customization menu, and a weapon pick. A name that
exists asks for its password. This is the real session, ANSI colour stripped:

```text
Welcome to RotMud, a C# port of the RoT 1.4 codebase.
Based on RoT 1.4, copyright 1996-1997 Russ Walsh, which builds on
ROM 2.4 beta, copyright 1993-1994 Russ Taylor, on Merc Diku Mud,
and on Diku Mud.

By what name do you wish to be known? torvold
Password:
Welcome, Torvold.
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

## 7. Open the C# session

The REPL listens on `127.0.0.1:4040` when `RotMud:Repl:Enabled` is on, and it
only attaches to a staff character who is **already logged in**, so keep the
game session open in the other window. It asks for the same name and password.

```text
Name: torvold
Password:
> Self!.Level
110
> World.Rooms.Count
4072
> Self!.Name
"Torvold"
```

`Self` is your live character, `World` is the running world, and a definition on
one line is still there on the next. The full name list is in the
[REPL guide](scripting/repl-guide.md).

## 8. Where next

| You want to | Read |
| --- | --- |
| Understand the loop and the threading boundary | [Topology](architecture/overview.md) |
| Know every command and what it refuses | [Command dispatch](reference/commands.md) |
| Run a server in production | [Runbook](operations/runbook.md) |
| Build areas in game | [OLC editors](scripting/olc.md) |
| Script a mobile | [MobProgs](scripting/mobprogs-and-roslyn.md) |
| Work on the code | [Testing](development/testing.md) |
