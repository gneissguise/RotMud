using System.Buffers;
using System.Text;
using FsCheck;
using FsCheck.Fluent;
using RotMud.IO.Ansi;

namespace RotMud.Tests.Unit.Properties;

[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class AnsiPropertiesTests
{
    private static readonly Gen<string> Tokens = Bounded.Text("ab{}rRxyz 0123\n", 24);

    [FsCheck.Xunit.Property(MaxTest = 200)]
    public Property DisabledOutputStripsBraceTokens() =>
        Prop.ForAll(Tokens.ToArbitrary(), source =>
        {
            ArrayBufferWriter<byte> output = new();
            AnsiParser.Write(source, output, AnsiColorState.Plain);

            return output.WrittenSpan.SequenceEqual(Encoding.UTF8.GetBytes(Strip(source)));
        });

    private static string Strip(string source)
    {
        StringBuilder text = new();

        for (int index = 0; index < source.Length; index++)
        {
            if (source[index] != '{')
            {
                text.Append(source[index]);
                continue;
            }

            index++;

            if (index < source.Length && source[index] == '{')
            {
                text.Append('{');
            }
        }

        return text.ToString();
    }

    [FsCheck.Xunit.Property(MaxTest = 200)]
    public Property EnabledOutputNeverThrows() =>
        Prop.ForAll(Tokens.ToArbitrary(), source =>
        {
            ArrayBufferWriter<byte> output = new();
            AnsiParser.Write(source, output, AnsiColorState.Default);

            return true;
        });

    [FsCheck.Xunit.Property(MaxTest = 100)]
    public Property DoubledBraceEmitsOneBrace() =>
        Prop.ForAll(Bounded.Word().ToArbitrary(), word =>
        {
            ArrayBufferWriter<byte> output = new();
            AnsiParser.Write(word + "{{" + word, output, AnsiColorState.Default);

            return Encoding.UTF8.GetString(output.WrittenSpan)
                .Contains(word + "{" + word, StringComparison.Ordinal);
        });

    [FsCheck.Xunit.Property(MaxTest = 100)]
    public Property ATrailingBraceIsLiteral() =>
        Prop.ForAll(Bounded.Word().ToArbitrary(), word =>
        {
            ArrayBufferWriter<byte> output = new();
            AnsiParser.Write(word + "{", output, AnsiColorState.Default);

            return Encoding.UTF8.GetString(output.WrittenSpan) == word + "{";
        });
}
