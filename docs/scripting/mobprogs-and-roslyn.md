# MobProgs and the AOT interpreter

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

The MobProg editor writes a `MobProgData` record, recompiles that set, and swaps the library entry.
There is no assembly to unload and no collectible context to collect. A syntax error is a line in
`Failures`, not a partially loaded assembly.

## What was removed

`RotMud.Scripting` held the Roslyn transpiler (`MobProgTranspiler`), the C# compiler
(`MobProgCompiler`), and the collectible `MobProgAssemblyLoadContext`. They could not run under
Native AOT and the server boot path stopped using them in Phase 17.1. The AOT scripting extension
deleted the project, its tests, and the `Microsoft.CodeAnalysis.*` packages entirely.

## Tests

- `MobProgParserTests`, `MobProgSetTests`, `MobProgRuntimeTests`, `MobStatementTests`, and
  `MobProgTriggerTests` cover the parser, the condition fold, `break`, the action vocabulary, and
  the trigger map.
- `HeadlessTranscriptTests` compiles a synthetic two-line program and prints
  `command:say hello | mob:echo hello`, so the AOT transcript proves the interpreter runs in the
  shipped binary.
- `TheApplicationStaysOffTheRoslynHost` and `RuntimeSourceContainsNoDynamicCode` keep the Roslyn
  path from returning.

The admin language is a separate surface: see [the guide](repl-guide.md). MobProgs are game
content and are not evaluated by the admin interpreter.
