using BenchmarkDotNet.Attributes;
using RotMud.IO.Lexing;

namespace RotMud.Benchmarks.Lexing;

[MemoryDiagnoser]
public class AreaSpanLexerBenchmarks
{
    private const string Source =
        "#3000\nA room~\nA description of the room.~\n0 0 0\nD0\ndoor~\ndoor~\n1 0 3001\nS\n";

    [Benchmark]
    public int Scan()
    {
        AreaSpanLexer lexer = new(Source);
        int tokens = 0;

        // The lexer throws at end of input, so the scan covers the record above, not the whole buffer.
        while (tokens < 10 && lexer.Peek() != AreaSpanLexer.Eof)
        {
            char next = lexer.Peek();

            try
            {
                if (next == '~')
                {
                    lexer.ReadTildeString();
                }
                else if (char.IsAsciiDigit(next))
                {
                    lexer.ReadNumber();
                }
                else
                {
                    lexer.ReadWordSpan();
                }
            }
            catch (AreaFormatException)
            {
                break;
            }

            tokens++;
        }

        return tokens;
    }
}
