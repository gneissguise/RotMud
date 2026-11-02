# MobProgs and the Roslyn Pipeline

**Status:** design contract for `src/RotMud.Scripting/MobProg/` and
`src/RotMud.Commands/MobCmds/` (milestones 5.1 to 5.8). `ProgContext` (5.1),
`MobProgParser` (5.2), `MobProgTranspiler` (5.3), `MobProgCompiler` (5.4), the
collectible load context (5.5), the per-area `MobProgSet` (5.6), the statement
library with the mob interpreter and the program editor (5.7), and the triggers
with the host-side library (5.8) are in. A program now runs: `MobProgRuntime`
answers the generated code's checks and commands, `MobProgramText` resolves its
`$` tokens, `mob`, `mpstat`, `mpdump`, and `mpedit` are bound rows, and
`RotMud.Commands.MobProg.Triggers` fires the bindings the world actually raises.

MobProgs are the legacy scripting layer shipped in `#MOBPROGS` blocks. The port
never interprets them line by line at runtime. It parses each block once,
transpiles it to C#, compiles it to an in-memory assembly, and invokes a
strongly typed delegate on the game loop.

## 1. Pipeline

```mermaid
flowchart LR
    A["#MOBPROGS source string"] --> B["MobProgParser"]
    B --> C["MobProgAst"]
    C --> D["SyntaxFactory tree"]
    D --> E["CSharpCompilation"]
    E --> F["Emit to MemoryStream"]
    F --> G["Collectible AssemblyLoadContext"]
    G --> H["Action&lt;ProgContext&gt; delegate"]
    H --> I["Pulse loop invocation"]
```

Compilation happens on a background thread when an area loads or reloads.
Invocation happens on the pulse loop through `MudWorld.EnqueueAction` when the
compile was requested from a live command, or directly from the loop when the
area is loaded during boot.

## 2. Triggers

A mobile record binds a program with `M <trigger> <vnum> <phrase>`. Trigger
names come from `mprog_flags` in `ROT1_4Src/src/tables.c`; the C macros are in
`ROT1_4Src/src/merc.h`.

| Trigger | Bit | Phrase meaning |
| --- | --- | --- |
| `act` | `A` | Substring match against social or act text |
| `bribe` | `B` | Minimum amount offered |
| `death` | `C` | Percentage chance |
| `entry` | `D` | Percentage chance |
| `fight` | `E` | Percentage chance |
| `give` | `F` | Object keyword or vnum |
| `greet` | `G` | Percentage chance |
| `grall` | `H` | Percentage chance |
| `kill` | `I` | Percentage chance |
| `hpcnt` | `J` | Hit-point percentage threshold |
| `random` | `K` | Percentage chance (roll under) |
| `speech` | `L` | Substring match against spoken text |
| `exit` | `M` | Door direction number, 0 to 5 |
| `exall` | `N` | Door direction number, 0 to 5 |
| `delay` | `O` | No trigger handler in ROT 1.4; see below |
| `surr` | `P` | Percentage chance |

Most triggers call `mp_percent_trigger`, which evaluates
`number_percent() < atoi(phrase)`. An empty or zero phrase therefore never
fires. `act` and `speech` use `strstr`, so an empty phrase matches everything.

`delay` is declared in `mprog_flags` and `mob delay` stores a value in
`mprog_delay`, but no code path fires `TRIG_DELAY`. The value is only read by
the `isdelay` if-check. Treat the trigger as unimplemented. `random` and `time`
are in the same position: both are named in `mprog_flags`, neither has a caller
anywhere in the tree, so a binding on either never fires. The port does not
invent a scheduler or a clock for them.

Only one program per trigger fires for a given event, in list order, matching
the `break` in the C trigger loops.

Each trigger reads its phrase differently, and the difference is deliberate:

| Trigger | Match rule |
| --- | --- |
| `act`, `speech` | Case-sensitive `strstr` against the text; a first match ends the scan |
| `bribe` | Fires when the amount offered reaches `atoi(phrase)` |
| `exit`, `exall` | Door number; `exit` needs the traveller standing and able to see |
| `give` | Object vnum, or a keyword list that accepts `all` |
| `hpcnt` | Fires when hit points fall to `atoi(phrase)` percent of the maximum |
| the rest | `number_percent() < atoi(phrase)` |

## 2.1 Where the triggers are raised

`RotMud.Commands.MobProg.Triggers` is the whole of the seven C trigger
functions. The call sites are the ones the source has, and nothing else fires:

| Trigger | Raised from |
| --- | --- |
| `act` | The act writer, for each NPC recipient of a line, when `MOBtrigger` is set |
| `speech` | `say` to the room, `tell` to an NPC, both through the `act` scan |
| `exit`, `exall` | The head of `move_char`, before the step; a handler cancels it |
| `entry`, `greet` | The tail of `move_char` after followers, and `enter` |
| `give`, `bribe` | The two `give` paths, after the object or coin lines |
| `fight`, `hpcnt` | The violence round, after assists |
| `kill` | The moment a mobile is engaged |
| `death` | The killing blow, before the body is removed |
| `surr` | `surrender`, replacing the mobile's free swing |

`act` is the trigger that carries the most of the source's own oddity: it
reaches a mobile only when `MOBtrigger` is set and the recipient has no
descriptor, and a line longer than the 1 KiB staging buffer arrives at the
handler in pieces, since `act` writes the buffer out when it fills.

## 3. Program grammar

The source is line oriented. Blank lines are ignored. A line whose first
non-space character is `*` is a comment.

| Control word | Form | Effect |
| --- | --- | --- |
| `if` | `if <check>` | Begins a conditional block |
| `or` | `or <check>` | ORs another check into the current condition |
| `and` | `and <check>` | ANDs another check into the current condition |
| `else` | `else` | Inverts the current condition |
| `endif` | `endif` | Ends the block |
| `break`, `end` | `break` | Stops the program |
| `mob` | `mob <command> [arguments]` | Dispatches to the mob-only command set |
| anything else | `<command> [arguments]` | Dispatched through the normal interpreter |

Limits from `ROT1_4Src/src/mob_prog.c`: at most 12 nested `if` blocks
(`MAX_NESTED_LEVEL`) and at most 5 nested program calls (`MAX_CALL_LEVEL`).
Exceeding either is a diagnostic, not a crash.

Evaluation short-circuits across blocks: inside a false parent block, child
conditions are not evaluated, and `and`/`or` lines are skipped. Within one
condition it does **not** short-circuit: `if`/`and`/`or` each evaluate their
check and fold it into the level's boolean left to right, with no operator
precedence. The transpiler therefore emits `|` and `&` rather than `||` and
`&&`, so a `rand` or a `$r` draw still happens on the right-hand side.

`MobProgParser` is a strict compile step. It reports the first fault and
rejects the program, which is what the source's driver does with a program it
logs a bug for. Two cases are stricter than the C, and both are recorded
rather than silently accepted: an `if` with no `endif`, which the C leaves
dangling at the end of the program, and an `and` or `or` after the block's first
command, which the C accepts and then applies to a condition it has already
tested.

## 4. If-check catalog

`cmd_eval` recognizes these keywords. `$x` means the token is expanded through
`expand_arg` before evaluation. Comparisons use one of `==`, `>=`, `<=`, `>`,
`<`, `!=`.

### Numeric and room checks

| Check | Form | Value |
| --- | --- | --- |
| `rand` | `rand <percent>` | True when `<percent> < number_percent()`, where `number_percent()` is 1 to 100 |
| `mobhere` | `mobhere <keyword\|vnum>` | A matching mobile is in the room |
| `objhere` | `objhere <keyword\|vnum>` | A matching object is in the room |
| `mobexists` | `mobexists <keyword>` | A matching mobile exists in the world; names only, no vnum |
| `objexists` | `objexists <keyword>` | A matching object exists in the world; names only, no vnum |
| `people` | `people <op> <n>` | Characters in the room |
| `players` | `players <op> <n>` | Player characters in the room |
| `mobs` | `mobs <op> <n>` | Non-player characters in the room |
| `clones` | `clones <op> <n>` | Mobs with the same vnum in the room |
| `order` | `order <op> <n>` | Position of the mobile in the room list |
| `hour` | `hour <op> <n>` | Game hour |

### Character predicates

| Check | Form | Meaning |
| --- | --- | --- |
| `ispc` | `ispc $n` | Target is a player character |
| `isnpc` | `isnpc $n` | Target is a non-player character |
| `isgood` | `isgood $n` | Alignment >= 350 |
| `isevil` | `isevil $n` | Alignment <= -350 |
| `isneutral` | `isneutral $n` | Alignment between -350 and 350, exclusive |
| `isimmort` | `isimmort $n` | Trust at or above `LEVEL_IMMORTAL` |
| `ischarm` | `ischarm $n` | Affected by charm |
| `isfollow` | `isfollow $n` | Leader is present in the same room |
| `isactive` | `isactive $n` | Position above sleeping |
| `isdelay` | `isdelay $i` | Mobile has a pending program delay |
| `isvisible` | `isvisible $n` | Mobile can see the target |
| `hastarget` | `hastarget $i` | Mobile has a target in the room |
| `istarget` | `istarget $n` | Target is the mobile's current target |
| `exists` | `exists $n` | Accepted by the parser but **not implemented** in ROT 1.4; always false |

### Flags, possessions, and identity

| Check | Form | Meaning |
| --- | --- | --- |
| `affected` | `affected $n <affect>` | Has the named `AffectedBy` flag |
| `act` | `act $i <act flag>` | Has the named `ActFlags` bit |
| `off` | `off $i <offense flag>` | Has the named offense flag |
| `imm` | `imm $i <immunity flag>` | Has the named immunity flag |
| `carries` | `carries $n <keyword\|vnum>` | Carries the object |
| `wears` | `wears $n <keyword\|vnum>` | Wears the object |
| `has` | `has $n <item type>` | Carries an item of the given type |
| `uses` | `uses $n <item type>` | Wears or wields an item of the given type |
| `name` | `name $n <keyword>` | Name matches |
| `pos` | `pos $n <position>` | Position matches |
| `clan` | `clan $n <clan name>` | Clan matches |
| `race` | `race $n <race>` | Race matches |
| `class` | `class $n <class>` | Accepted by the parser but **not implemented** in ROT 1.4; always false |
| `objtype` | `objtype $p <item type>` | Object type matches |

### Numeric character and object checks

| Check | Form | Value |
| --- | --- | --- |
| `vnum` | `vnum $i == <n>` | Vnum of the actor |
| `hpcnt` | `hpcnt $i <op> <n>` | `hit * 100 / max(1, max_hit)` |
| `room` | `room $i == <n>` | Room vnum of the actor |
| `sex` | `sex $i <op> <n>` | Sex value |
| `level` | `level $n <op> <n>` | Level |
| `align` | `align $n <op> <n>` | Alignment |
| `money` | `money $n <op> <n>` | `gold + silver * 100` |
| `objval0` to `objval4` | `objvalN <op> <n>` | Object `value[N]` |
| `grpsize` | `grpsize $n <op> <n>` | Visible group members in the room, excluding the subject |

An unknown check is a compile-time diagnostic. The C code logs a bug and stops
the program; the port rejects the program at compile time and leaves the mobile
without that trigger.

### Known gaps in ROT 1.4

Two keywords are listed in `fn_keyword` but have no `case` in `cmd_eval`:

- `exists`
- `class`

The switch falls through to the later argument parsers and ultimately returns
false, so both checks silently fail in the original engine. `MobProgParser`
rejects both at compile time, because a program that can never take its true
branch is a broken program and the shipped corpus binds no programs at all.
`MobProgChecks.ShapeOf` reports them as `Unimplemented`, so a later milestone
that decides to build them has one place to change.

## 5. `$` token expansion

Tokens are expanded in action text and in check arguments. Pronouns follow the
target's sex (0 neutral, 1 male, 2 female).

| Token | Expands to |
| --- | --- |
| `$i` | Mobile keyword (first word of `name`) |
| `$I` | Mobile short description |
| `$n` | Actor keyword, capitalized |
| `$N` | Actor short description or name |
| `$t` | Victim keyword, capitalized |
| `$T` | Victim short description or name |
| `$r` | Random player character in the room, keyword |
| `$R` | Random player character, display name. The C source tests `ch` instead of `rch` when choosing the non-player or player form, so this token is buggy in ROT 1.4 |
| `$q` | Mobile's current target, keyword |
| `$Q` | Mobile's current target, display name |
| `$j` | Mobile subject pronoun |
| `$e` | Actor subject pronoun |
| `$E` | Victim subject pronoun |
| `$J` | Random character subject pronoun |
| `$X` | Target subject pronoun |
| `$k` | Mobile object pronoun |
| `$m` | Actor object pronoun |
| `$M` | Victim object pronoun |
| `$K` | Random character object pronoun |
| `$Y` | Target object pronoun |
| `$l` | Mobile possessive pronoun |
| `$s` | Actor possessive pronoun |
| `$S` | Victim possessive pronoun |
| `$L` | Random character possessive pronoun |
| `$Z` | Target possessive pronoun |
| `$o` | First object argument, keyword |
| `$O` | First object argument, short description |
| `$p` | Second object argument, keyword |
| `$P` | Second object argument, short description |

Visibility rules are part of the contract. If the mobile cannot see the actor,
the C code substitutes `someone`; for objects it substitutes `something`; for a
missing actor it uses the neutral pronoun. The port must produce the same
fallback strings rather than an empty string or an exception.

`$J` does not resolve a random character on its own. It reuses `rch` when an
earlier `$r` or `$R` set it; otherwise it falls back to `someone`. `$K` and
`$L` do resolve `rch` if it is still null.

`$$` is not an escape in ROT. The C code logs a bad-code bug and emits
` <@@@> `. The parser should reject it at compile time.

## 6. AST to C# mapping

The transpiler emits a static class per program. This is verbatim what
`MobProgTranspiler` produces for `if ispc $n` / `say Hello, $N.` / `endif`:

```csharp
using RotMud.Core.Domain;
using RotMud.Scripting.MobProg;

public static class MobProg_1001
{
    public static void Run(ProgContext ctx)
    {
        if (ctx.Test((int)MobProgCheck.IsPc, (int)MobProgActor.Actor, "", (int)MobProgComparison.None, 0))
        {
            ctx.Command("say Hello, $N.");
        }
    }
}
```

Nothing is inlined. A check is one `ctx.Test` call and a command is one
`ctx.Command` or `ctx.MobCommand` call, so every lookup, every world read, and
every `$` expansion happens when the program runs, not when it compiles. Core
owns the contract as `IProgRuntime`, which the command layer implements in 5.7;
the check, actor, and comparison arrive as `int` because those enums live in
`RotMud.Scripting` and Core cannot reference them.

The legacy parser is whitespace based. Design notes sometimes write
`rand(50)` or `level($n)`; the canonical forms are `rand 50` and `level $n`,
and only those are accepted.

Representative mappings:

| MobProg | C# |
| --- | --- |
| `if ispc $n` | `if (ctx.Test((int)MobProgCheck.IsPc, (int)MobProgActor.Actor, "", (int)MobProgComparison.None, 0))` |
| `if level $n < 10` | `ctx.Test((int)MobProgCheck.Level, (int)MobProgActor.Actor, "", (int)MobProgComparison.Less, 10)` |
| `if carries $n sword` | `ctx.Test((int)MobProgCheck.Carries, (int)MobProgActor.Actor, "sword", (int)MobProgComparison.None, 0)` |
| `if rand 50` | `ctx.Test((int)MobProgCheck.Rand, (int)MobProgActor.None, "50", (int)MobProgComparison.None, 50)` |
| `and isgood $n` | `... & ctx.Test(...)`, inside parentheses |
| `or isgood $n` | `... \| ctx.Test(...)`, inside parentheses |
| `else` | `else` |
| `endif` | closing brace |
| `mob say hi` | `ctx.MobCommand("say hi")`, prefix dropped |
| `say hi` | `ctx.Command("say hi")` |
| `break` | `return;` |

Implementation notes:

- Build the tree with `SyntaxFactory`, not string concatenation. String
  templating reopens injection and escaping risks.
- `or`/`and` become `|` and `&`, not `||` and `&&`. The legacy driver evaluates
  every test of an open condition even after the answer is settled, so a
  `rand` or a `$r` draw on the right-hand side still happens; the
  short-circuiting operators would skip it.
- The fold is parenthesised at every step, because the legacy condition has no
  operator precedence: `a or b and c` is `(a | b) & c`, and a bare `a | b & c`
  would be re-read by C# as `a | (b & c)`.
- Keep `$` token expansion as a runtime call, not a compile-time string
  substitution, because names and visibility are dynamic.
- Do not inline `rand` as a constant. It must call the world RNG each time.

## 7. Compilation and loading

1. Parse all `#MOBPROGS` blocks of an area into ASTs.
2. Transpile each AST to a `SyntaxTree`.
3. Create one `CSharpCompilation` per program, all with the same references:
   `RotMud.Core` (for `ProgContext`), `RotMud.Scripting` (for the check, actor,
   and comparison enums the generated calls cast), and the core library with its
   `System.Runtime` facade. The facade is not optional: `RotMud.Core` is compiled
   against it, so a tree that names a Core type resolves through it, and leaving
   it out turns every `object` mention into `CS0012`. No reference to the server
   or the command layer is possible, which is the point. One compilation per
   program rather than one per area is deliberate: a shared compilation fails as
   a unit, so a single program a builder broke would disable the whole area,
   which contradicts step 4.
4. Emit to a `MemoryStream` with `EmitOptions`. A failed emit is reported as
   `MobProgCompileResult.Errors`, never thrown, because a bad program must not
   take the boot down.
5. Load the image into a new `AssemblyLoadContext(isCollectible: true)`:
   `MobProgAssembly.Load(name, image)`.
6. Resolve each program type with `MobProgAssembly.Bind(vnum)`, which caches
   the `Action<ProgContext>` it creates.
7. Hold the handles for the area in a `MobProgSet`, which is the object the
   triggers ask by vnum. `MobProgSet.Compile(areaName, records)` does steps 1 to
   6 for every record and records the ones that failed in `Failures`; `Invoke`
   returns false for a vnum the set does not hold, which is what a binding to a
   failed program looks like at run time.
8. On area reload, dispose the `MobProgSet` and build a new one. Disposal
   unloads every handle. The unload clears the delegate cache first, because a
   live delegate pins its method's assembly; a context that still has one bound
   can never be collected. Never keep a delegate or a `Type` from an unloaded
   image alive.

The context resolves nothing itself. `Load` answers null for every reference,
so the generated image falls back to the default context for `ProgContext`,
`IProgRuntime`, and the check enums. That is required, not a shortcut: a second
copy of `RotMud.Core` loaded into this context would be a different
`ProgContext` type, and the delegate could not be called with the instance the
host passes. Only the generated image lives in the collectible context, which is
also the only part that changes on a reload.

A `WeakReference` to the `AssemblyLoadContext` proves nothing about an unload:
the context object is ordinary garbage and is collected with or without one.
Watch the loaded `Assembly` instead, and pair the probe with a control that keeps
a delegate alive and asserts the image stays alive.

Compilation diagnostics are logged with the area file, mob vnum, and program
vnum. A failed program is disabled for that area; other programs still load.
Failures never take down the loop.

## 8. Determinism and safety

- `ProgContext` is the only ambient state a program sees. It exposes the mobile
  (`Character`), the character the program acts on (`Victim`), the room the
  mobile started in (`Room`), the trigger's raw argument text (`Argument`), the
  gameplay generator (`Generator`), and the `Runtime` seam. The statement
  library that turns that state into output and world changes is section 6's
  sibling work, not the record's.
- Delegates are synchronous and return `void`. They cannot spawn tasks, await,
  or capture the context beyond the call.
- All commands emitted by a program go through the same interpreter and output
  path as player commands, so ANSI handling and prompt rules stay uniform.
- Infinite loops are impossible by construction: the legacy language has no
  loop construct, only `if/else` and `break`.
- Recursion is bounded by `MAX_CALL_LEVEL` (5) and nesting by
  `MAX_NESTED_LEVEL` (12).

## 9. Statements, expansion, and the runtime

A generated program calls three things and nothing else, which is 5.3's
`IProgRuntime` seam. `RotMud.Commands.MobCmds` answers all three.

`MobProgRuntime.Test` is `cmd_eval`. Five shapes arrive, decided by the check
rather than by the call: `rand 30` and `mobhere fido` carry a value,
`people > 4` carries a comparison, `ispc $n` carries an actor, `carries $n
sword` an actor and a value, and `level $n < 10` an actor, a comparison, and a
value. The actor is a `$` code, resolved to a character or an object; a check
that names an actor the trigger did not supply tests false rather than
throwing. Two source behaviours are worth naming because they surprise: `rand`
is true when the percentage is below the roll, so `rand 30` fires about seventy
times in a hundred, and `money` converts silver to gold with the rate backwards.
Both are the C's.

`MobProgRuntime.Command` expands the line and hands it to the ordinary
interpreter as the mobile. `MobCommand` does the same and hands it to
`MobInterpreter`, the 29-row `mob_cmd_table`. The expansion is `expand_arg`,
ported as `MobProgramText` over a pooled buffer: the interpreter takes a span,
so a program's `say Greetings, $N.` costs no string and no garbage.

`mob call` is the one statement that re-enters the engine, and it is the only
reason `MobProgRuntime` holds a resolver. The command layer cannot reference
`RotMud.Scripting`, which is where the compiled programs live, so the host
supplies `MobProgRuntime.Programs` from `MobProgSet.Find`. A builder typing
`mob call` from the command line has no resolver and reaches the source's
invalid-program branch.

`mob asound` clears `MobTriggerGuard` around its six echoes, which is the C's
`MOBtrigger = FALSE`: a line echoed into a neighbouring room must not start that
room's `act` trigger, or two programs could bounce between two rooms.

The editor is `olc_mpcode.c`, and it differs from the other four in one way
worth recording: it refuses anybody below security seven rather than gating on
`IS_BUILDER`, because a program runs with the engine's privileges. Its rows are
`commands`, `create`, `code`, `show`, and `?`, and it has no `version` row where
every other editor has one.

## 10. Test strategy

- Parser tests: comments, blank lines, nested `if`, `or`/`and`, `else`,
  `endif`, `break`, malformed input, nesting limits. `MobProgParserTests`
  covers each of the five `cmd_eval` argument shapes, every actor code, every
  comparison, all 52 check names, and one case per fault.
- Transpiler tests: compare generated syntax text against expected snippets.
  `MobProgTranspilerTests` compares whole programs verbatim, then pins the
  pieces a whole-program diff would hide: the parenthesised fold, the absence
  of `&&`/`||`, escaping, and an empty syntax-diagnostic list.
- Compiler tests: emit, load, invoke with a synthetic `ProgContext`, assert
  output and state changes. `MobProgCompilerTests` runs a program against a
  recording `IProgRuntime`, so a test states what the program asked for rather
  than what it printed.
- Reload tests: load, unload, force GC, verify the image is collectible and no
  strong references remain. `MobProgAssemblyLoadContextTests` pairs the unload
  probe with a control that holds a delegate and asserts the image survives, so
  the probe cannot pass by measuring nothing.
- Set tests: `MobProgSetTests` runs an area file through `AreaLoader` and its
  `#MOBPROGS` records through `MobProgSet.Compile`, then invokes the result. It
  also pins the isolation: a program the parser refuses lands in `Failures` with
  its vnum while the area's other programs still run, a disposed set refuses to
  run, and a vnum the area lists twice keeps the last program.
- Statement tests: `MobStatementTests` runs one case per statement whose effect
  is observable without a program, from the `asound` echo and its trigger guard
  through the loads, the transfers, the purge, the damage, the delay timer, and
  the two inspectors.
- Runtime tests: `MobProgRuntimeTests` is the end-to-end case and the one that
  pins the mirror between the Scripting enums and the command layer's copies. It
  compiles real programs and runs them, so all five check shapes, the `$`
  expansion, `mob call`, and the adoption of the trigger's character as the
  remembered target are covered by behaviour rather than by a numbered table.
- Editor tests: `MpEditorTests` walks `mpedit` from the entry point through the
  four rows, including the security refusal, the create refusals, and one
  appended `code` capture that replaces the source.
- Trigger tests: `MobProgTriggerTests` is the integration probe, one case per
  trigger plus the refusals and the guards. Each case builds two linked rooms,
  compiles a program through `MobProgSet`, installs it with `world.Programs`,
  and then causes the real event: a line in the room, a word spoken, a walk, an
  arrival, a handover, an offer of coin, a blow, a death, a surrender. The three
  triggers with no caller are pinned as silent rather than left untested.
- Corpus test: parse every `#MOBPROGS` block in `ROT1_4Src/area/` without
  throwing, and report the programs that use unsupported checks. The shipped
  files carry 59 sections and no programs, so this proves the loader and nothing
  else; the programs in `ROT1_4Src/doc/mobprogs.txt` are the real sample. That
  is also why the triggers are exercised by `MobProgTriggerTests` and not by a
  boot: production carries nothing to fire.

## 11. Host wiring

The compile step lives in `RotMud.Scripting` and the triggers live in
`RotMud.Commands`, which does not reference it. The seam is a delegate on the
world:

```
MudWorld.Programs : Func<int, Action<ProgContext>?>?
```

`MobProgLibrary` fills it at boot. It compiles one `MobProgSet` per area that
carries records, keys each failure by file name, and answers a vnum by resolving
its area through `MudWorld.GetAreaForVnum`. The same delegate is what
`MobProgRuntime.Programs` takes for `mob call`, so a program reached by a
trigger and a program reached by `mob call` are the same delegate from the same
set.

## Related

- [Area file specification](../formats/area-file-spec.md)
- [Admin REPL guide](repl-guide.md)
- [OLC editors](olc.md)
