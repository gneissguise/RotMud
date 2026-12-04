// Ported from RoT 1.4 (rot14-src/src/mob_prog.c, program_flow).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using System.Reflection;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Emit;
using RotMud.Core.Domain;
using RotMud.MobProg;

namespace RotMud.Scripting.MobProg;

/// <summary>One program on its way into an assembly: its vnum and the tree 5.2 parsed.</summary>
/// <param name="Vnum">The program's vnum, which names its generated class.</param>
/// <param name="Program">The parsed program.</param>
public readonly record struct MobProgSource(int Vnum, MobProgProgram Program);

/// <summary>One fault the C# compiler found in a generated tree.</summary>
/// <param name="Id">The compiler's diagnostic id, such as <c>CS0103</c>.</param>
/// <param name="Message">The compiler's message.</param>
public readonly record struct MobProgCompileError(string Id, string Message)
{
    /// <summary>The fault as one line, for a log or a test failure.</summary>
    public override string ToString() => $"{Id}: {Message}";
}

/// <summary>The outcome of one compile.</summary>
public sealed record MobProgCompileResult
{
    /// <summary>
    /// The emitted assembly image, or null when the compile failed. 5.5 loads it into a collectible
    /// context; until then a caller may load it with <see cref="Assembly.Load(byte[])"/>.
    /// </summary>
    public byte[]? Image { get; init; }

    /// <summary>What stopped the emit. Empty when <see cref="Image"/> is set.</summary>
    public IReadOnlyList<MobProgCompileError> Errors { get; init; } = [];

    /// <summary>True when an image was emitted.</summary>
    public bool Success => Image is not null;
}

/// <summary>
/// Compiles transpiled MobProg trees into one in-memory assembly and binds the
/// <see cref="Action{T}"/> each program runs as.
/// </summary>
/// <remarks>
/// <para>
/// The generated code is machine output over a validated tree, so a compile error is a bug in the
/// port rather than a mistake in a builder's program. The fault is still reported instead of
/// thrown, because a bad program must never take the boot down: a caller disables it and loads the
/// rest.
/// </para>
/// <para>
/// The compilation references exactly three assemblies. <c>RotMud.Core</c> supplies
/// <see cref="ProgContext"/> and <see cref="IProgRuntime"/>, this assembly supplies the check,
/// actor, and comparison enums the generated calls cast, and the core library supplies
/// <see cref="string"/> and <see cref="int"/>. No reference to the server or the command layer is
/// possible, which is the point: a program cannot reach past its invocation.
/// </para>
/// <para>
/// Nothing is cached. Every call builds its own compilation, so an area reload can never observe
/// a tree from a previous build.
/// </para>
/// </remarks>
public static class MobProgCompiler
{
    /// <summary>The prefix every generated assembly name carries.</summary>
    public const string AssemblyNamePrefix = "RotMud.MobProgs.";

    private static readonly Lazy<IReadOnlyList<MetadataReference>> References = new(BuildReferences);

    /// <summary>Transpiles and compiles a set of programs into one assembly.</summary>
    /// <param name="assemblyName">The name to emit under.</param>
    /// <param name="programs">The programs, each with the vnum that names its class.</param>
    public static MobProgCompileResult Compile(string assemblyName, IReadOnlyList<MobProgSource> programs)
    {
        ArgumentNullException.ThrowIfNull(assemblyName);
        ArgumentNullException.ThrowIfNull(programs);

        List<SyntaxTree> trees = new(programs.Count);
        foreach (MobProgSource source in programs)
        {
            trees.Add(MobProgTranspiler.Transpile(source.Vnum, source.Program));
        }

        return CompileTrees(assemblyName, trees);
    }

    /// <summary>Compiles trees that are already transpiled.</summary>
    /// <param name="assemblyName">The name to emit under.</param>
    /// <param name="trees">The trees, usually one per program.</param>
    /// <remarks>
    /// This overload exists so the fault path is reachable from a test. A tree this method is given
    /// in production always came out of <see cref="MobProgTranspiler"/>.
    /// </remarks>
    public static MobProgCompileResult CompileTrees(string assemblyName, IReadOnlyList<SyntaxTree> trees)
    {
        ArgumentNullException.ThrowIfNull(assemblyName);
        ArgumentNullException.ThrowIfNull(trees);

        CSharpCompilation compilation = CSharpCompilation.Create(
            assemblyName,
            trees,
            References.Value,
            new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                optimizationLevel: OptimizationLevel.Release));

        using MemoryStream image = new();
        EmitResult emit = compilation.Emit(image);

        if (!emit.Success)
        {
            List<MobProgCompileError> errors = [];
            foreach (Diagnostic diagnostic in emit.Diagnostics)
            {
                if (diagnostic.Severity == DiagnosticSeverity.Error)
                {
                    errors.Add(new MobProgCompileError(
                        diagnostic.Id,
                        diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture)));
                }
            }

            return new MobProgCompileResult { Errors = errors };
        }

        return new MobProgCompileResult { Image = image.ToArray() };
    }

    /// <summary>
    /// Binds one program's entry point out of a loaded image.
    /// </summary>
    /// <param name="assembly">The loaded image.</param>
    /// <param name="vnum">The program's vnum.</param>
    /// <exception cref="InvalidOperationException">
    /// The image holds no such program, or its shape is not the one the transpiler writes.
    /// </exception>
    public static Action<ProgContext> Bind(Assembly assembly, int vnum)
    {
        ArgumentNullException.ThrowIfNull(assembly);

        string name = MobProgTranspiler.ClassPrefix
            + vnum.ToString(System.Globalization.CultureInfo.InvariantCulture);

        Type type = assembly.GetType(name, throwOnError: false)
            ?? throw new InvalidOperationException(
                $"{assembly.GetName().Name} holds no program {vnum}, so it has no type {name}.");

        MethodInfo run = type.GetMethod(MobProgTranspiler.MethodName, BindingFlags.Public | BindingFlags.Static)
            ?? throw new InvalidOperationException(
                $"{name} has no public static {MobProgTranspiler.MethodName} method.");

        return run.CreateDelegate<Action<ProgContext>>();
    }

    /// <summary>
    /// Builds the reference set once: the core library and the <c>System.Runtime</c> facade that
    /// forwards it, plus the two assemblies the generated code names.
    /// </summary>
    /// <remarks>
    /// The facade is not optional. <c>System.Private.CoreLib</c> defines <c>object</c> and
    /// <c>value</c> types, but <c>RotMud.Core</c> is compiled against the facade, so a tree that
    /// calls into it needs both or every reference resolves to <c>CS0012</c>.
    /// </remarks>
    private static IReadOnlyList<MetadataReference> BuildReferences()
    {
        string framework = Path.GetDirectoryName(typeof(object).Assembly.Location)!;

        List<MetadataReference> references =
        [
            MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(ProgContext).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(MobProgCheck).Assembly.Location),
        ];

        string facade = Path.Combine(framework, "System.Runtime.dll");
        if (File.Exists(facade))
        {
            references.Add(MetadataReference.CreateFromFile(facade));
        }

        return references;
    }
}
