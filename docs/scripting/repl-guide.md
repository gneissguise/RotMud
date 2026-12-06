# Admin REPL and the AOT admin language

**Status:** Operator guide. The session is an AOT interpreter inside `RotMud.Server`. There is no
Roslyn, no runtime C# compilation, no JIT host, and no separate scripting process. Checked against
the AOT publish on 2026-12-06.

RoT 1.4 has no evaluator. This is a port addition: a small, reflection-free language for inspecting
and repairing the running world. It is not C#, and it does not try to be. The surface is chosen so
the Native AOT linker can preserve exactly the members an operator may call.

## 1. Modes

| Surface | How | World |
| --- | --- | --- |
| `eval` disabled | the default (`RotMud:Scripting:Mode=Disabled`) | `eval` answers that scripting is unavailable |
| `eval` in process | `RotMud:Scripting:Mode=InProcess` | the live world, queued on the pulse loop |
| Admin REPL | `RotMud__Repl__Enabled=true` and `RotMud__Repl__Token=...` | the live world, queued on the pulse loop |

Both surfaces require `Levels.HighImmortal` (105). The admin REPL is part of the one AOT process;
there is no separate scripting process and no command-line verb for it. The listener binds
loopback only and never starts unless the environment variable enables it **and** a token is set.
Enabling it with an empty token logs an error and leaves the port unbound.

## 2. Connecting

```bash
# Start the live server with the admin REPL on loopback.
RotMud__Repl__Enabled=true \
RotMud__Repl__Token=change-me \
RotMud__Repl__Port=4040 \
RotMud__Scripting__Mode=InProcess \
RotMud.Server --urls http://127.0.0.1:5000
```

`RotMud__Repl__Port` defaults to `4040`. `RotMud__Repl__Timeout` defaults to `00:00:05` and bounds
one submission's wait for the pulse loop; `RotMud__Repl__MaxRequestChars` defaults to `65536`.
Connect with any line-oriented TCP client:

```bash
# HELLO, then one EVAL frame. Both fields are base64 of UTF-8 text.
printf 'HELLO change-me\nEVAL QWRtaW4= U2VsZiEuTmFtZQ==\nQUIT\n' | nc 127.0.0.1 4040
```

The wire protocol is one line per frame: `HELLO <token>`, `PING`, `EVAL <base64-name> <base64-code>`,
`QUIT`, and either `BEGIN`/base64 output lines/`END` or `ERROR`/base64 message. The token is
compared in constant time and is never written back.

## 3. The language

A submission is one expression or a sequence of statements. A bare expression prints its value; a
statement ending in `;` prints nothing.

### Values

- `true`, `false`, `null`
- integers: `1`, `0x2A`, `7L`
- floating point: `1.5`, `2e3`
- strings: `"text"`, `@"verbatim"`
- characters: `'x'`
- enums: `AffectedBy.Hide`, `ShieldFlags.Invisible`
- collections: `new List<Character>()`, `new Dictionary<string, int>()`,
  `new HashSet<int>()`

### Expressions

- member access: `Self.Name`, `World.Rooms.Count`
- null-conditional: `Self.InRoom?.Vnum`
- null-forgiving: `Self!.Name`
- method calls: `World.GetRoom(3001)`, `items.Add(Self!)`
- indexers: `items[0]`, `rooms[3001]`
- arithmetic and bitwise operators, comparisons, `&&`, `||`, `??`, `?:`
- casts: `(int)value`
- `is null` and `is not null`

### Statements

```csharp
int x = 5;
var character = Self!;
x = x + 1;
if (x > 5) { x = 0; } else { x = 1; }
foreach (var room in World.Rooms) { Announce(room.Name); }
```

`new Character(1, "probe") { Level = 5 }` creates an object and runs the initializer. A loop may
not run forever: each submission has a step budget.

### Not available

LINQ, lambdas, anonymous types, string interpolation, `try`/`catch`, `while`, `++`/`--`,
user-defined functions, classes, namespaces, and `using` directives. There is no object-graph
`Dump`; print from a block with `Announce`.

## 4. Ambient names

| Name | Type | Meaning |
| --- | --- | --- |
| `World` | `MudWorld` | the world the session runs over |
| `Self` | `Character?` | the immortal named in the `EVAL` frame, or null before one is set |
| `Announce` | `void Announce(string)` | the staff channel, queued on the pulse loop |

## 5. Session commands

| Command | Effect |
| --- | --- |
| `:help` | list the commands |
| `:globals` | list the ambient names |
| `:reset` | discard the session's variables |
| `:quit` | close the session |

## 6. Safety rules

1. **The REPL binds loopback only.** Never widen the address. An open evaluator is remote
   control of the world.
2. **The REPL requires the token.** The client sends it in `HELLO`; a wrong token gets `DENY`.
3. **The operator is gated at `Levels.HighImmortal`.** The `EVAL` frame names an immortal who is
   in play; a missing or mortal name gets `ERROR` before the interpreter runs. `eval` checks the
   same level through the command table.
4. **Every submission is queued on the pulse loop.** The listener never touches a character from
   its connection thread; it waits for the game loop to run the submission.
5. **No host types are reachable.** The interpreter cannot name `System.IO`, `Environment`, or a
   process type. The registry is the allow-list.
6. **A parse error leaves the variables alone.** A runtime fault keeps the assignments made before
   it, which is what an interactive prompt does.

## 7. Verification

`AotScriptHostTests` pins the language, state, control flow, registry, and session commands.
`EvalCommandTests` pins the pulse hop and the command gate. `ReplListenerTests` pins the loopback
protocol, the token refusal, the credential silence, the immortal gate, and live-world mutation.
The AOT publish and `RuntimeSourceContainsNoDynamicCode` keep the interpreter out of the JIT.

See [the API reference](repl-api.md) for the members the registry exposes and
[the cookbook](repl-cookbook.md) for working recipes.
