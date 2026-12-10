# Glossary

**Status:** Reference. The terms used across the codebase and these manuals. Checked against the
port on 2026-12-09.

| Term | Meaning |
| --- | --- |
| **Affect** | A temporary or permanent modifier on a character or object. Carries a type, where, level, duration, modifier, location, and bitvector. |
| **Area** | A group of rooms, mobiles, objects, resets, shops, and programs loaded from one `.are` file. Identified by name and a vnum range. |
| **Bitvector** | A flag set stored as bits in an unsigned integer. ROT encodes file flags as letters, one bit per letter. See [the flag map](formats/bitvectors-and-flags.md). |
| **CIL** | Common Intermediate Language, the bytecode a .NET assembly holds. Nothing in this repository emits it at runtime. |
| **`CON_*`** | Descriptor connection states: name, password, race, sex, class, alignment, playing, and so on. |
| **Descriptor** | The per-connection state object: socket, character, login state, editor session, and snoop links. |
| **Dice notation** | `NdS+B`: `N` dice of `S` sides plus a bonus, for example `3d8+12`. |
| **Extra description** | A keyword-triggered description attached to a room or object (`E` records). |
| **Flag letter token** | A single character in a flag expression. `A` to `Z` are bits 0 to 25; `a` to `z` are bits 26 to 51. |
| **`gsn`** | Skill index name in the C source (`gsn_bash`, `gsn_dodge`). The port uses stable skill names. |
| **Hit points** | The `Hit` and `MaxHit` vital. In prose, "hit points"; in code, `Hit` and `MaxHit`. |
| **Link-dead** | A player whose socket closed. ROT 1.4 keeps the character for `check_reconnect`; the port closes the session at once, so there is no link-dead window. |
| **Mobile** | A non-player creature at runtime. "Mob" appears in legacy names such as MobProg, `#MOBILES`, and the `mob` command prefix. |
| **MobProg** | A legacy script attached to a mobile trigger (`act`, `speech`, `greet`, and so on). Parsed once at boot into a typed tree and walked by `MobProgInterpreter`; never compiled. |
| **NPC** | Non-player character. Prefer "mobile" when referring to the creature itself. |
| **OLC** | Online creation: in-game editors for areas, rooms, objects, mobiles, and programs. |
| **Practice** | A currency spent to improve skills. Gained on level-up from wisdom. |
| **Pulse** | One 250 ms tick of the game loop. Four pulses per second. Phase lengths are counted in pulses. |
| **Pulse phase** | A timed unit of work within the loop: area, music, mobile, violence, or tick. `PulseScheduler` counts each down and reports which are due. |
| **Reset** | A repop instruction (`M`, `O`, `P`, `G`, `E`, `D`, `R`) executed when an area resets. |
| **ROM 2.4** | The Diku/Merc derivative that ROT 1.4 is based on. Vintage ROM areas need normalization. |
| **Room** | A location with a description, flags, exits, and contents. Identified by vnum. |
| **ROT 1.4** | The reference server under `rot14-src/`, the RoT MUD v1.4 with OLC 2023 archive published by [jordan@itbacon.com](mailto:jordan@itbacon.com). Its behavior wins over port assumptions. |
| **Sector** | The terrain type of a room, used for movement cost and weather. |
| **SGR** | Select Graphic Rendition, the ANSI escape sequence family used for color and blink (`ESC[...m`). |
| **`sh_int`** | Signed 16-bit integer in the C source, used for vitals and many counters. Cap 32,767. |
| **Shield vector** | ROT's separate `shielded_by` bit set for sanctuary, invisibility, and elemental protections. |
| **Skill** | A learned ability with a level, rating, and class restrictions. Stored by name in the port. |
| **Skill group** | A named set of skills used during character creation and practice. |
| **Spec proc** | A special procedure attached to a mobile, resolved by `spec_lookup`. |
| **Spell** | A skill with a spell function, cast from a spell slot rather than practiced directly. |
| **Train** | A point spent on a permanent attribute at a trainer. One is gained per level. |
| **Vitals** | The `Hit`, `Mana`, and `Move` pools with their maxima, plus the `Stun` counter. |
| **Vnum** | Virtual number. A stable identifier for a mobile, object, room, or area. The prototype is the record a vnum names; a live entity is one instance of it. |
| **Wear slot** | An equipment location such as finger, neck, body, wield, or hold. |
| **World** | The live graph of areas, rooms, characters, and objects, owned by the pulse loop. |
| **Zone** | Used loosely in the C source for an area, especially for mobile home and decay logic. |
