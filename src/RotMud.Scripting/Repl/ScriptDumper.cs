using System.Collections;
using System.Globalization;
using System.Reflection;

namespace RotMud.Scripting.Repl;

/// <summary>Renders an object graph as indented lines for the REPL's <c>Dump</c> global.</summary>
/// <remarks>
/// <para>
/// This runs on the diagnostic path, so it may allocate; the hot-path rules do not reach here. What
/// it must not do is hang or throw: the world is one large cyclic graph, so every reference already
/// visited is printed as <c>cycle</c> rather than walked again, the recursion stops at
/// <see cref="MaxDepth"/>, each collection stops after <see cref="MaxItems"/>, and a property whose
/// getter throws is reported as a line rather than failing the submission.
/// </para>
/// <para>
/// Only public instance properties with no index parameters are read. Fields are deliberately
/// skipped: every value the operators need to see is a property on the domain model, and dumping
/// fields as well doubles the output of a type like <see cref="RotMud.Core.Domain.Character"/>.
/// </para>
/// </remarks>
internal static class ScriptDumper
{
    /// <summary>How deep the walk goes before it prints a value's own text instead.</summary>
    public const int MaxDepth = 3;

    /// <summary>How many items of one collection are printed.</summary>
    public const int MaxItems = 24;

    /// <summary>How many lines one <c>Dump</c> may produce.</summary>
    public const int MaxLines = 200;

    /// <summary>How wide one line may be before it is cut.</summary>
    public const int MaxWidth = 240;

    /// <summary>Renders a value as lines.</summary>
    /// <param name="value">The value. Null renders as <c>null</c>.</param>
    public static IReadOnlyList<string> Render(object? value)
    {
        List<string> lines = [];
        HashSet<object> visited = new(ReferenceEqualityComparer.Instance);

        Write(lines, value, depth: 0, indent: string.Empty, visited);

        if (lines.Count >= MaxLines)
        {
            lines[^1] = "... stopped at "
                + MaxLines.ToString(CultureInfo.InvariantCulture)
                + " lines; dump something smaller.";
        }

        return lines;
    }

    private static void Write(
        List<string> lines,
        object? value,
        int depth,
        string indent,
        HashSet<object> visited)
    {
        if (lines.Count >= MaxLines)
        {
            return;
        }

        switch (value)
        {
            case null:
                Add(lines, indent + "null");
                return;

            case string text:
                Add(lines, indent + "\"" + text + "\"");
                return;

            case char letter:
                Add(lines, indent + "'" + letter + "'");
                return;

            case bool flag:
                Add(lines, indent + (flag ? "true" : "false"));
                return;

            case Enum member:
                Add(lines, indent + member.ToString());
                return;

            case IFormattable formattable when IsScalar(value.GetType()):
                Add(lines, indent + formattable.ToString(null, CultureInfo.InvariantCulture));
                return;
        }

        if (value is not null && !visited.Add(value))
        {
            Add(lines, indent + "cycle");
            return;
        }

        try
        {
            if (value is IEnumerable sequence)
            {
                WriteSequence(lines, sequence, depth, indent, visited);
                return;
            }

            if (depth >= MaxDepth)
            {
                Add(lines, indent + Inline(value));
                return;
            }

            WriteMembers(lines, value!, depth, indent, visited);
        }
        finally
        {
            visited.Remove(value!);
        }
    }

    private static void WriteSequence(
        List<string> lines,
        IEnumerable sequence,
        int depth,
        string indent,
        HashSet<object> visited)
    {
        int index = 0;
        int total = 0;

        foreach (object? item in sequence)
        {
            total++;

            if (index >= MaxItems)
            {
                continue;
            }

            if (depth >= MaxDepth)
            {
                Add(lines, string.Create(CultureInfo.InvariantCulture, $"{indent}[{index}] {Inline(item)}"));
            }
            else
            {
                Add(lines, string.Create(CultureInfo.InvariantCulture, $"{indent}[{index}]"));
                Write(lines, item, depth + 1, indent + "  ", visited);
            }

            index++;
        }

        if (total == 0)
        {
            Add(lines, indent + "[]");
        }
        else if (total > index)
        {
            Add(lines, string.Create(
                CultureInfo.InvariantCulture,
                $"{indent}... {total - index} more"));
        }
    }

    private static void WriteMembers(
        List<string> lines,
        object value,
        int depth,
        string indent,
        HashSet<object> visited)
    {
        PropertyInfo[] properties = [.. value.GetType()
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(static property => property.CanRead && property.GetIndexParameters().Length == 0)
            .OrderBy(static property => property.Name, StringComparer.Ordinal)];

        if (properties.Length == 0)
        {
            Add(lines, indent + Inline(value));
            return;
        }

        Type type = value.GetType();
        Add(lines, indent + type.Name);

        foreach (PropertyInfo property in properties)
        {
            object? member;

            try
            {
                member = property.GetValue(value);
            }
            catch (Exception failure)
            {
                Add(lines, indent + "  " + property.Name + ": <" + ScriptGlobals.Describe(failure) + ">");
                continue;
            }

            if (member is null || member is string || member is Enum || IsScalar(member.GetType()))
            {
                Add(lines, indent + "  " + property.Name + ": " + Inline(member));
                continue;
            }

            Add(lines, indent + "  " + property.Name + ":");
            Write(lines, member, depth + 1, indent + "    ", visited);
        }
    }

    private static void Add(List<string> lines, string line)
    {
        if (lines.Count >= MaxLines)
        {
            return;
        }

        lines.Add(line.Length > MaxWidth ? line[..MaxWidth] + "..." : line);
    }

    private static string Inline(object? value) => value switch
    {
        null => "null",
        string text => "\"" + text + "\"",
        char letter => "'" + letter + "'",
        bool flag => flag ? "true" : "false",
        Enum member => member.ToString(),
        IFormattable formattable when IsScalar(value.GetType())
            => formattable.ToString(null, CultureInfo.InvariantCulture),
        _ => value.GetType().Name,
    };

    private static bool IsScalar(Type type) =>
        type.IsPrimitive
        || type.IsEnum
        || type == typeof(decimal)
        || type == typeof(DateTime)
        || type == typeof(DateTimeOffset)
        || type == typeof(TimeSpan)
        || type == typeof(Guid);
}
