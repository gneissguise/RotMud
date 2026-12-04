using RotMud.IO.Lexing;
using Context = RotMud.IO.Area.AreaLoader.LoadContext;

namespace RotMud.IO.Area.Readers;

/// <summary>One <c>#SECTION</c> reader over the shared load state.</summary>
internal interface ISectionReader
{
    /// <summary>Reads the section named by <paramref name="section"/>.</summary>
    /// <param name="section">Section name without its <c>#</c>.</param>
    /// <param name="lexer">Shared cursor.</param>
    /// <param name="context">Shared load state.</param>
    void Read(ReadOnlySpan<char> section, ref AreaSpanLexer lexer, Context context);
}
