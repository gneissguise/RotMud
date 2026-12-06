using System.Globalization;
using System.Text;
using RotMud.Core.Domain;

namespace RotMud.Server.Scripting;

/// <summary>Renders interpreter values for the operator.</summary>
public static class ScriptRenderer
{
    private const int MaxItems = 24;

    /// <summary>Renders a value as the submission's result.</summary>
    /// <param name="value">Value to render.</param>
    public static string RenderValue(ScriptValue value) => value.Kind switch
    {
        ScriptValueKind.Null => "null",
        ScriptValueKind.Bool => (bool)value.Box! ? "true" : "false",
        ScriptValueKind.Int => ((int)value.Box!).ToString(CultureInfo.InvariantCulture),
        ScriptValueKind.Long => ((long)value.Box!).ToString(CultureInfo.InvariantCulture),
        ScriptValueKind.Double => ((double)value.Box!).ToString("R", CultureInfo.InvariantCulture),
        ScriptValueKind.String => "\"" + (string)value.Box! + "\"",
        ScriptValueKind.Char => "'" + (char)value.Box! + "'",
        ScriptValueKind.Enum => MemberRegistry.Default.FormatEnum(value.EnumType!, value.AsInt64()),
        ScriptValueKind.List => RenderList((ScriptList)value.Box!),
        ScriptValueKind.Dictionary => RenderDictionary((ScriptDictionary)value.Box!),
        ScriptValueKind.Set => RenderSet((ScriptSet)value.Box!),
        _ => RenderObject(value.Box),
    };

    /// <summary>Renders a value without quoting strings, for a diagnostic line.</summary>
    /// <param name="value">Value to render.</param>
    public static string RenderInline(ScriptValue value) => value.Kind switch
    {
        ScriptValueKind.String => (string)value.Box!,
        ScriptValueKind.Char => ((char)value.Box!).ToString(),
        _ => RenderValue(value),
    };

    private static string RenderObject(object? value) => value switch
    {
        null => "null",
        Character character => character.Name + " (level " + character.Level.ToString(CultureInfo.InvariantCulture) + ")",
        Room room => room.Vnum.ToString(CultureInfo.InvariantCulture) + " " + room.Name,
        GameObject gameObject => string.IsNullOrWhiteSpace(gameObject.ShortDescription)
            ? gameObject.Keywords
            : gameObject.ShortDescription,
        _ => value.GetType().Name,
    };

    private static string RenderList(ScriptList list)
    {
        StringBuilder text = new("[");

        for (int index = 0; index < list.Count && index < MaxItems; index++)
        {
            if (index > 0)
            {
                text.Append(", ");
            }

            text.Append(RenderInline(list[index]));
        }

        if (list.Count > MaxItems)
        {
            text.Append(", ...");
        }

        return text.Append(']').ToString();
    }

    private static string RenderDictionary(ScriptDictionary dictionary)
    {
        StringBuilder text = new("{");
        int count = 0;

        foreach (ScriptValue key in dictionary.Keys)
        {
            if (count == MaxItems)
            {
                text.Append(", ...");
                break;
            }

            if (count > 0)
            {
                text.Append(", ");
            }

            text.Append(RenderInline(key));
            text.Append(" = ");
            text.Append(RenderInline(dictionary[key]));
            count++;
        }

        return text.Append('}').ToString();
    }

    private static string RenderSet(ScriptSet set)
    {
        StringBuilder text = new("{");
        int count = 0;

        foreach (ScriptValue item in set)
        {
            if (count == MaxItems)
            {
                text.Append(", ...");
                break;
            }

            if (count > 0)
            {
                text.Append(", ");
            }

            text.Append(RenderInline(item));
            count++;
        }

        return text.Append('}').ToString();
    }
}
