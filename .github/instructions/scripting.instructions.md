---
description: "Use when editing the AOT scripting evaluator or the MobProg interpreter: typed lexer and parser, generated member registry, pulse-bound in-process eval, and the loopback admin REPL."
name: "RotMud Scripting Rules"
applyTo: "src/RotMud.Server/Scripting/**, src/RotMud.MobProg/**"
---

# RotMud Scripting Rules

Apply the full contract in `.github/copilot-instructions.md`. Key points:

- Roslyn is deleted. Never add `Microsoft.CodeAnalysis`, `AssemblyLoadContext`, runtime IL emit, or a collectible load context back to `src/`.
- MobProgs are parsed once into `MobProg`'s typed tree and interpreted. Do not go back to line-by-line execution.
- The admin language is a typed lexer, recursive-descent parser, AST, evaluator, and `AotScriptHost`. Keep it allocation-conscious but never add reflection or dynamic dispatch.
- Member access goes through `MemberRegistry`. Add a type to `MemberRegistry.Types.txt`, run `tools/generate-script-registry.sh`, and review the generated file. Do not hand-edit `MemberRegistry.Generated.cs`.
- `Character.Vitals`, `GameObject.Value`, and `Room.Exits` are ref-return struct properties. Boxed copies lose writes; `DomainViews` supplies the live `Vitals` view. Add a view for any future ref-return property the language exposes.
- `InProcess` eval and the loopback admin REPL both queue every submission through `MudWorld.EnqueueAction()`. The listener never touches a character from its connection thread.
- Ambient context: `World`, `Self`, `Announce(string)`. There is no `Dump`, LINQ, lambdas, anonymous types, `while`, or `try`/`catch`.
- Tests: `AotScriptHostTests` pins the language, `EvalCommandTests` pins the pulse hop, and `ReplListenerTests` pins the protocol, token refusal, immortal gate, and live-world mutation. Add a focused case for every new grammar rule or registry member.
