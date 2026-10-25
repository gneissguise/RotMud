---
description: "Use when editing RotMud.Scripting: MobProg parsing, Roslyn transpilation to C#, CIL emit, collectible AssemblyLoadContext, and the REPL."
name: "RotMud Scripting Rules"
applyTo: "src/RotMud.Scripting/**"
---

# RotMud Scripting Rules

Apply the full contract in `.github/copilot-instructions.md`. Key points:

- Never interpret MobProgs line by line during gameplay. Parse, transpile, and compile.
- Transpile to Roslyn `SyntaxTree` objects and emit an in-memory assembly with `CSharpCompilation`.
- Emit strongly typed `Action<ProgContext>` delegates.
- Load generated assemblies in `AssemblyLoadContext(isCollectible: true)` so area reloads can unload them.
- REPL state uses `ScriptState<object>`. Compile asynchronously, but invoke delegates only through `MudWorld.EnqueueAction()` inside the pulse step.
- Ambient REPL context: `World`, `Self`, `Dump(object)`, `Announce(string)`.
