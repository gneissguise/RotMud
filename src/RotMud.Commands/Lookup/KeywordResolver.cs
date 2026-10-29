namespace RotMud.Commands.Lookup;

/// <summary>
/// The <c>is_name</c> and <c>is_exact_name</c> ports from <c>handler.c:889</c>.
/// </summary>
/// <remarks>
/// <para>
/// Both sides are space-delimited keyword lists. Every word of the query must
/// match some keyword by prefix, and different words may match different
/// keywords. The <c>is_name</c> scan also keeps a shortcut that lets the whole
/// remaining query match a single keyword, which is what makes multi-word
/// keywords such as <c>"claymore two"</c> reachable.
/// </para>
/// <para>
/// The comparison is keyword-starts-with-input, never the reverse:
/// <c>gua</c> matches <c>guard</c>, while <c>guardian</c> does not.
/// </para>
/// </remarks>
public static class KeywordResolver
{
    /// <summary>
    /// Whether a query matches a keyword list by prefix, matching <c>is_name</c>.
    /// </summary>
    /// <param name="query">Words the player typed.</param>
    /// <param name="keywordList">Space-delimited keywords from a prototype.</param>
    /// <returns><see langword="true"/> when every query word matches a keyword.</returns>
    public static bool IsName(ReadOnlySpan<char> query, ReadOnlySpan<char> keywordList)
    {
        ReadOnlySpan<char> remaining = query;

        while (true)
        {
            ReadOnlySpan<char> part = ArgumentReader.Word(remaining, out remaining);

            if (part.IsEmpty)
            {
                return true;
            }

            ReadOnlySpan<char> keywords = keywordList;

            while (true)
            {
                ReadOnlySpan<char> keyword = ArgumentReader.Word(keywords, out keywords);

                if (keyword.IsEmpty)
                {
                    return false;
                }

                if (keyword.StartsWith(query, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }

                if (keyword.StartsWith(part, StringComparison.OrdinalIgnoreCase))
                {
                    break;
                }
            }
        }
    }

    /// <summary>
    /// Whether a query matches a keyword list exactly, matching <c>is_exact_name</c>
    /// (<c>handler.c:921</c>).
    /// </summary>
    /// <param name="query">Words the player typed.</param>
    /// <param name="keywordList">Space-delimited keywords from a prototype.</param>
    /// <returns><see langword="true"/> when every query word equals a keyword.</returns>
    public static bool IsExactName(ReadOnlySpan<char> query, ReadOnlySpan<char> keywordList)
    {
        ReadOnlySpan<char> remaining = query;

        while (true)
        {
            ReadOnlySpan<char> part = ArgumentReader.Word(remaining, out remaining);

            if (part.IsEmpty)
            {
                return true;
            }

            ReadOnlySpan<char> keywords = keywordList;

            while (true)
            {
                ReadOnlySpan<char> keyword = ArgumentReader.Word(keywords, out keywords);

                if (keyword.IsEmpty)
                {
                    return false;
                }

                if (keyword.Equals(query, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }

                if (keyword.Equals(part, StringComparison.OrdinalIgnoreCase))
                {
                    break;
                }
            }
        }
    }
}
