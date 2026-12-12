namespace RotMud.Server.Scripting;

/// <summary>The lexical classes the parser understands.</summary>
public enum ScriptTokenKind
{
    /// <summary>End of input.</summary>
    End,
    /// <summary>An identifier or keyword.</summary>
    Identifier,
    /// <summary>An integer literal.</summary>
    Integer,
    /// <summary>A long literal.</summary>
    Long,
    /// <summary>A floating-point literal.</summary>
    Double,
    /// <summary>A string literal.</summary>
    String,
    /// <summary>A character literal.</summary>
    Char,
    /// <summary><c>(</c></summary>
    OpenParen,
    /// <summary><c>)</c></summary>
    CloseParen,
    /// <summary><c>{</c></summary>
    OpenBrace,
    /// <summary><c>}</c></summary>
    CloseBrace,
    /// <summary><c>[</c></summary>
    OpenBracket,
    /// <summary><c>]</c></summary>
    CloseBracket,
    /// <summary><c>;</c></summary>
    Semicolon,
    /// <summary><c>,</c></summary>
    Comma,
    /// <summary><c>.</c></summary>
    Dot,
    /// <summary><c>?.</c></summary>
    QuestionDot,
    /// <summary><c>?</c></summary>
    Question,
    /// <summary><c>:</c></summary>
    Colon,
    /// <summary><c>??</c></summary>
    QuestionQuestion,
    /// <summary><c>=</c></summary>
    Assign,
    /// <summary><c>+=</c></summary>
    PlusAssign,
    /// <summary><c>-=</c></summary>
    MinusAssign,
    /// <summary><c>*=</c></summary>
    StarAssign,
    /// <summary><c>/=</c></summary>
    SlashAssign,
    /// <summary><c>%=</c></summary>
    PercentAssign,
    /// <summary><c>&amp;=</c></summary>
    AmpAssign,
    /// <summary><c>|=</c></summary>
    PipeAssign,
    /// <summary><c>^=</c></summary>
    CaretAssign,
    /// <summary><c>&lt;&lt;=</c></summary>
    ShlAssign,
    /// <summary><c>&gt;&gt;=</c></summary>
    ShrAssign,
    /// <summary><c>==</c></summary>
    EqualEqual,
    /// <summary><c>!=</c></summary>
    NotEqual,
    /// <summary><c>&lt;</c></summary>
    Less,
    /// <summary><c>&lt;=</c></summary>
    LessEqual,
    /// <summary><c>&gt;</c></summary>
    Greater,
    /// <summary><c>&gt;=</c></summary>
    GreaterEqual,
    /// <summary><c>+</c></summary>
    Plus,
    /// <summary><c>-</c></summary>
    Minus,
    /// <summary><c>*</c></summary>
    Star,
    /// <summary><c>/</c></summary>
    Slash,
    /// <summary><c>%</c></summary>
    Percent,
    /// <summary><c>&amp;</c></summary>
    Amp,
    /// <summary><c>|</c></summary>
    Pipe,
    /// <summary><c>^</c></summary>
    Caret,
    /// <summary><c>~</c></summary>
    Tilde,
    /// <summary><c>!</c></summary>
    Bang,
    /// <summary><c>&amp;&amp;</c></summary>
    AndAnd,
    /// <summary><c>||</c></summary>
    OrOr,
    /// <summary><c>&lt;&lt;</c></summary>
    Shl,
    /// <summary><c>&gt;&gt;</c></summary>
    Shr,
    /// <summary><c>++</c></summary>
    PlusPlus,
    /// <summary><c>--</c></summary>
    MinusMinus,
}

/// <summary>One lexical token.</summary>
/// <param name="Kind">Token class.</param>
/// <param name="Text">Identifier text or the literal spelling.</param>
/// <param name="Integer">Integer or long value.</param>
/// <param name="Double">Floating-point value.</param>
/// <param name="Character">Character value.</param>
/// <param name="Line">One-based line.</param>
/// <param name="Column">One-based column.</param>
public readonly record struct ScriptToken(
    ScriptTokenKind Kind,
    string Text,
    long Integer,
    double Double,
    char Character,
    int Line,
    int Column);

/// <summary>The interpreter's lexer.</summary>
/// <remarks>
/// The scanner is a straightforward cursor over one string. It rejects nothing the parser can
/// diagnose better: an unknown character becomes a parse error at its position.
/// </remarks>
public sealed class ScriptLexer
{
    private readonly string _text;
    private int _index;
    private int _line = 1;
    private int _column = 1;

    /// <summary>Creates a lexer over one submission.</summary>
    /// <param name="text">Submission text.</param>
    public ScriptLexer(string text) => _text = text ?? throw new ArgumentNullException(nameof(text));

    /// <summary>Tokenizes the whole submission.</summary>
    public static List<ScriptToken> Tokenize(string text)
    {
        ScriptLexer lexer = new(text);
        List<ScriptToken> tokens = [];

        while (true)
        {
            ScriptToken token = lexer.Next();
            tokens.Add(token);

            if (token.Kind == ScriptTokenKind.End)
            {
                return tokens;
            }
        }
    }

    private ScriptToken Next()
    {
        SkipTrivia();

        if (_index >= _text.Length)
        {
            return Token(ScriptTokenKind.End);
        }

        char current = _text[_index];

        if (char.IsLetter(current) || current == '_')
        {
            return Identifier();
        }

        if (char.IsDigit(current))
        {
            return Number();
        }

        if (current == '"' || (current == '@' && Peek(1) == '"'))
        {
            return StringLiteral();
        }

        if (current == '\'')
        {
            return CharLiteral();
        }

        return Operator();
    }

    private void SkipTrivia()
    {
        while (_index < _text.Length)
        {
            char current = _text[_index];

            if (char.IsWhiteSpace(current))
            {
                Advance(current);
                continue;
            }

            if (current == '/' && Peek(1) == '/')
            {
                while (_index < _text.Length && _text[_index] != '\n')
                {
                    Advance(_text[_index]);
                }

                continue;
            }

            if (current == '/' && Peek(1) == '*')
            {
                Advance('/');
                Advance('*');

                while (_index < _text.Length && !(_text[_index] == '*' && Peek(1) == '/'))
                {
                    Advance(_text[_index]);
                }

                if (_index < _text.Length)
                {
                    Advance('*');
                    Advance('/');
                }

                continue;
            }

            return;
        }
    }

    private ScriptToken Identifier()
    {
        int start = _index;
        int line = _line;
        int column = _column;

        while (_index < _text.Length && (char.IsLetterOrDigit(_text[_index]) || _text[_index] == '_'))
        {
            Advance(_text[_index]);
        }

        return new ScriptToken(
            ScriptTokenKind.Identifier,
            _text[start.._index],
            0,
            0,
            '\0',
            line,
            column);
    }

    private ScriptToken Number()
    {
        int start = _index;
        int line = _line;
        int column = _column;
        bool isDouble = false;
        bool isLong = false;

        if (_text[_index] == '0' && (Peek(1) == 'x' || Peek(1) == 'X'))
        {
            Advance('0');
            Advance(_text[_index]);
            int hexStart = _index;

            while (_index < _text.Length && Uri.IsHexDigit(_text[_index]))
            {
                Advance(_text[_index]);
            }

            string hex = _text[hexStart.._index];
            long value = Convert.ToInt64(hex, 16);

            if (_index < _text.Length && (_text[_index] == 'L' || _text[_index] == 'l'))
            {
                Advance(_text[_index]);
                return new ScriptToken(ScriptTokenKind.Long, _text[start.._index], value, 0, '\0', line, column);
            }

            return new ScriptToken(ScriptTokenKind.Integer, _text[start.._index], value, 0, '\0', line, column);
        }

        while (_index < _text.Length && char.IsDigit(_text[_index]))
        {
            Advance(_text[_index]);
        }

        if (_index < _text.Length && _text[_index] == '.')
        {
            isDouble = true;
            Advance('.');
            while (_index < _text.Length && char.IsDigit(_text[_index]))
            {
                Advance(_text[_index]);
            }
        }

        if (_index < _text.Length && (_text[_index] == 'e' || _text[_index] == 'E'))
        {
            isDouble = true;
            Advance(_text[_index]);

            if (_index < _text.Length && (_text[_index] == '+' || _text[_index] == '-'))
            {
                Advance(_text[_index]);
            }

            while (_index < _text.Length && char.IsDigit(_text[_index]))
            {
                Advance(_text[_index]);
            }
        }

        if (_index < _text.Length)
        {
            char suffix = _text[_index];

            if (suffix is 'f' or 'F' or 'd' or 'D' or 'm' or 'M')
            {
                isDouble = true;
                Advance(suffix);
            }
            else if (suffix is 'L' or 'l')
            {
                isLong = true;
                Advance(suffix);
            }
        }

        string text = _text[start.._index];

        if (isDouble)
        {
            string trimmed = text.TrimEnd('f', 'F', 'd', 'D', 'm', 'M');
            double value = double.Parse(trimmed, System.Globalization.CultureInfo.InvariantCulture);
            return new ScriptToken(ScriptTokenKind.Double, text, 0, value, '\0', line, column);
        }

        string digits = isLong ? text.TrimEnd('l', 'L') : text;
        long integer = long.Parse(digits, System.Globalization.CultureInfo.InvariantCulture);
        return new ScriptToken(
            isLong ? ScriptTokenKind.Long : ScriptTokenKind.Integer,
            text,
            integer,
            0,
            '\0',
            line,
            column);
    }

    private ScriptToken StringLiteral()
    {
        int line = _line;
        int column = _column;
        bool verbatim = _text[_index] == '@';

        if (verbatim)
        {
            Advance('@');
        }

        Advance('"');
        System.Text.StringBuilder builder = new();

        while (_index < _text.Length)
        {
            char current = _text[_index];

            if (current == '"')
            {
                if (verbatim && Peek(1) == '"')
                {
                    Advance('"');
                    Advance('"');
                    builder.Append('"');
                    continue;
                }

                Advance('"');
                return new ScriptToken(ScriptTokenKind.String, builder.ToString(), 0, 0, '\0', line, column);
            }

            if (!verbatim && current == '\\')
            {
                Advance('\\');
                builder.Append(ReadEscape());
                continue;
            }

            builder.Append(current);
            Advance(current);
        }

        throw new ScriptParseException(line, column, "unterminated string literal");
    }

    private ScriptToken CharLiteral()
    {
        int line = _line;
        int column = _column;
        Advance('\'');

        if (_index >= _text.Length)
        {
            throw new ScriptParseException(line, column, "unterminated character literal");
        }

        char value;

        if (_text[_index] == '\\')
        {
            Advance('\\');
            value = ReadEscape();
        }
        else
        {
            value = _text[_index];
            Advance(value);
        }

        if (_index >= _text.Length || _text[_index] != '\'')
        {
            throw new ScriptParseException(line, column, "unterminated character literal");
        }

        Advance('\'');
        return new ScriptToken(ScriptTokenKind.Char, value.ToString(), value, 0, value, line, column);
    }

    private char ReadEscape()
    {
        if (_index >= _text.Length)
        {
            throw new ScriptParseException(_line, _column, "unterminated escape");
        }

        char escape = _text[_index];
        Advance(escape);

        return escape switch
        {
            '\\' => '\\',
            '"' => '"',
            '\'' => '\'',
            'n' => '\n',
            'r' => '\r',
            't' => '\t',
            '0' => '\0',
            _ => escape,
        };
    }

    private ScriptToken Operator()
    {
        int line = _line;
        int column = _column;
        char current = _text[_index];
        char next = Peek(1);
        char next2 = Peek(2);

        (ScriptTokenKind kind, int length) = (current, next) switch
        {
            ('?', '.') => (ScriptTokenKind.QuestionDot, 2),
            ('?', '?') => (ScriptTokenKind.QuestionQuestion, 2),
            ('=', '=') => (ScriptTokenKind.EqualEqual, 2),
            ('!', '=') => (ScriptTokenKind.NotEqual, 2),
            ('<', '=') => (ScriptTokenKind.LessEqual, 2),
            ('>', '=') => (ScriptTokenKind.GreaterEqual, 2),
            ('&', '&') => (ScriptTokenKind.AndAnd, 2),
            ('|', '|') => (ScriptTokenKind.OrOr, 2),
            ('+', '+') => (ScriptTokenKind.PlusPlus, 2),
            ('-', '-') => (ScriptTokenKind.MinusMinus, 2),
            ('<', '<') when next2 == '=' => (ScriptTokenKind.ShlAssign, 3),
            ('>', '>') when next2 == '=' => (ScriptTokenKind.ShrAssign, 3),
            ('<', '<') => (ScriptTokenKind.Shl, 2),
            ('>', '>') => (ScriptTokenKind.Shr, 2),
            ('+', '=') => (ScriptTokenKind.PlusAssign, 2),
            ('-', '=') => (ScriptTokenKind.MinusAssign, 2),
            ('*', '=') => (ScriptTokenKind.StarAssign, 2),
            ('/', '=') => (ScriptTokenKind.SlashAssign, 2),
            ('%', '=') => (ScriptTokenKind.PercentAssign, 2),
            ('&', '=') => (ScriptTokenKind.AmpAssign, 2),
            ('|', '=') => (ScriptTokenKind.PipeAssign, 2),
            ('^', '=') => (ScriptTokenKind.CaretAssign, 2),
            _ => (Single(current), 1),
        };

        for (int count = 0; count < length; count++)
        {
            Advance(_text[_index]);
        }

        return new ScriptToken(kind, string.Empty, 0, 0, '\0', line, column);
    }

    private static ScriptTokenKind Single(char current) => current switch
    {
        '(' => ScriptTokenKind.OpenParen,
        ')' => ScriptTokenKind.CloseParen,
        '{' => ScriptTokenKind.OpenBrace,
        '}' => ScriptTokenKind.CloseBrace,
        '[' => ScriptTokenKind.OpenBracket,
        ']' => ScriptTokenKind.CloseBracket,
        ';' => ScriptTokenKind.Semicolon,
        ',' => ScriptTokenKind.Comma,
        '.' => ScriptTokenKind.Dot,
        '?' => ScriptTokenKind.Question,
        ':' => ScriptTokenKind.Colon,
        '=' => ScriptTokenKind.Assign,
        '<' => ScriptTokenKind.Less,
        '>' => ScriptTokenKind.Greater,
        '+' => ScriptTokenKind.Plus,
        '-' => ScriptTokenKind.Minus,
        '*' => ScriptTokenKind.Star,
        '/' => ScriptTokenKind.Slash,
        '%' => ScriptTokenKind.Percent,
        '&' => ScriptTokenKind.Amp,
        '|' => ScriptTokenKind.Pipe,
        '^' => ScriptTokenKind.Caret,
        '~' => ScriptTokenKind.Tilde,
        '!' => ScriptTokenKind.Bang,
        _ => throw new ScriptParseException(1, 1, $"unexpected character '{current}'"),
    };

    private char Peek(int offset)
    {
        int position = _index + offset;
        return position < _text.Length ? _text[position] : '\0';
    }

    private void Advance(char current)
    {
        _index++;

        if (current == '\n')
        {
            _line++;
            _column = 1;
        }
        else
        {
            _column++;
        }
    }

    private ScriptToken Token(ScriptTokenKind kind) =>
        new(kind, string.Empty, 0, 0, '\0', _line, _column);
}
