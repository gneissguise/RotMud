# MobProgs and the interpreter

**Status:** Reference. MobProgs are parsed once and interpreted by `RotMud.MobProg`. The Roslyn
transpiler, compiler, and collectible assembly loader are gone with the JIT host. The filename is
historical. Checked against the AOT publish on 2026-12-06.

## The pipeline

`RotMud.IO` reads each `#MOBPROGS` record into `MobProgData`. `RotMud.MobProg` parses the source
into a typed tree once, at boot or when OLC saves a record. The server never compiles a program at
runtime and never loads an assembly.

| Stage | Type | Where |
| --- | --- | --- |
| Record | `MobProgData` | `RotMud.Core` |
| Parse | `MobProgParser` | `RotMud.MobProg` |
| Runnable set | `MobProgSet` | `RotMud.MobProg` |
| Per-area library | `MobProgLibrary` | `RotMud.MobProg` |
| Trigger lookup | `MobProgLibrary.Find` | `RotMud.MobProg` |
| Runtime surface | `ProgContext.Test`, `Command`, `MobCommand` | `RotMud.Commands` |

`MobProgSet.Compile` parses the records and builds one `Action<ProgContext>` closure over the
tree. A trigger is a dictionary lookup. A failed record is reported in `Failures` without taking
the area down.

## Semantics

- Conditions fold left to right with `&` and `|`, so every test runs even after the answer is
  settled.
- `break` returns from the whole program, from any nesting depth.
- A `mob` action has its prefix removed once at parse time in `MobProgAction.MobText`.
- A test calls `ProgContext.Test`; a command calls `ProgContext.Command` or `MobCommand`, the same
  surface the old generated delegate used.
- Arguments keep the source's token rules, including `$i`, `$n`, and the trigger's own actor.

## Triggers

The trigger bits are `MobProgTrigger`. `MobProgLibrary` stores one set per area and the boot
installs the lookup on `MudWorld.Programs`. The mobile, object, room, and random triggers call the
same interpreter.

## OLC

The MobProg editor writes a `MobProgData` record, reparses that set, and swaps the library entry.
There is no assembly to unload and no load context to collect. A syntax error is a line in
`Failures`, not a half-loaded program.

## What was removed

Nothing compiles MobProgs now. The old `RotMud.Scripting` project held a Roslyn transpiler
(`MobProgTranspiler`), a C# compiler (`MobProgCompiler`), and a collectible
`MobProgAssemblyLoadContext`; none of them could work under Native AOT, so the project, its tests, and
the `Microsoft.CodeAnalysis.*` packages are gone. `MobProgInterpreter` walks the typed tree instead,
and it is the only execution path.

## Tests

- `MobProgParserTests`, `MobProgSetTests`, `MobProgRuntimeTests`, `MobStatementTests`, and
  `MobProgTriggerTests` cover the parser, the condition fold, `break`, the action vocabulary, and
  the trigger map.
- `HeadlessTranscriptTests` compiles a synthetic two-line program and prints
  `command:say hello | mob:echo hello`, so the headless transcript proves the interpreter runs in the
  shipped binary.
- `TheApplicationStaysOffTheRoslynHost` and `RuntimeSourceContainsNoDynamicCode` keep the Roslyn
  path from returning.

The admin language is a separate surface: see [the guide](repl-guide.md). MobProgs are game
content and are not evaluated by the admin interpreter.
