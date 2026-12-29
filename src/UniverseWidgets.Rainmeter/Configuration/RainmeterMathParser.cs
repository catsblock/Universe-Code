using System.Globalization;

namespace UniverseWidgets.Rainmeter.Configuration;

public sealed class RainmeterMathParser
{
    private readonly string _expr;
    private int _pos;

    private static readonly Random Rng = new();

    private RainmeterMathParser(string expression)
    {
        _expr = expression.Trim();
    }

    public static bool TryEvaluate(string expression, out double result)
    {
        result = 0;
        if (string.IsNullOrWhiteSpace(expression))
        {
            return false;
        }

        string cleaned = expression.Trim();
        if (cleaned.StartsWith('(') && cleaned.EndsWith(')') && AreMatchingOuterParens(cleaned))
        {
            cleaned = cleaned[1..^1];
        }

        try
        {
            var parser = new RainmeterMathParser(cleaned);
            double value = parser.ParseTernary();
            parser.SkipWhitespace();
            if (parser._pos != parser._expr.Length || double.IsNaN(value) || double.IsInfinity(value))
            {
                return false;
            }

            result = value;
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static double Evaluate(string expression, double fallback = 0) =>
        TryEvaluate(expression, out double value) ? value : fallback;

    private double ParseTernary()
    {
        double cond = ParseLogicalOr();
        SkipWhitespace();
        if (Match('?'))
        {
            double whenTrue = ParseTernary();
            SkipWhitespace();
            Expect(':');
            double whenFalse = ParseTernary();
            return Math.Abs(cond) > double.Epsilon ? whenTrue : whenFalse;
        }
        return cond;
    }

    private double ParseLogicalOr()
    {
        double left = ParseLogicalAnd();
        while (true)
        {
            SkipWhitespace();
            if (Match("||"))
            {
                double right = ParseLogicalAnd();
                left = (left != 0 || right != 0) ? 1 : 0;
            }
            else break;
        }
        return left;
    }

    private double ParseLogicalAnd()
    {
        double left = ParseBitwiseOr();
        while (true)
        {
            SkipWhitespace();
            if (Match("&&"))
            {
                double right = ParseBitwiseOr();
                left = (left != 0 && right != 0) ? 1 : 0;
            }
            else break;
        }
        return left;
    }

    private double ParseBitwiseOr()
    {
        double left = ParseBitwiseXor();
        while (true)
        {
            SkipWhitespace();
            if (Peek() == '|' && PeekNext() != '|')
            {
                _pos++;
                left = (long)left | (long)ParseBitwiseXor();
            }
            else break;
        }
        return left;
    }

    private double ParseBitwiseXor()
    {
        double left = ParseBitwiseAnd();
        while (true)
        {
            SkipWhitespace();
            if (Match("XOR"))
            {
                left = (long)left ^ (long)ParseBitwiseAnd();
            }
            else break;
        }
        return left;
    }

    private double ParseBitwiseAnd()
    {
        double left = ParseEquality();
        while (true)
        {
            SkipWhitespace();
            if (Peek() == '&' && PeekNext() != '&')
            {
                _pos++;
                left = (long)left & (long)ParseEquality();
            }
            else break;
        }
        return left;
    }

    private double ParseEquality()
    {
        double left = ParseRelational();
        while (true)
        {
            SkipWhitespace();
            if (Match("==") || Match('='))
            {
                double right = ParseRelational();
                left = Math.Abs(left - right) < 1e-9 ? 1 : 0;
            }
            else if (Match("<>") || Match("!="))
            {
                double right = ParseRelational();
                left = Math.Abs(left - right) >= 1e-9 ? 1 : 0;
            }
            else break;
        }
        return left;
    }

    private double ParseRelational()
    {
        double left = ParseShift();
        while (true)
        {
            SkipWhitespace();
            if (Match("<=")) left = left <= ParseShift() ? 1 : 0;
            else if (Match(">=")) left = left >= ParseShift() ? 1 : 0;
            else if (Match('<')) left = left < ParseShift() ? 1 : 0;
            else if (Match('>')) left = left > ParseShift() ? 1 : 0;
            else break;
        }
        return left;
    }

    private double ParseShift()
    {
        double left = ParseAdditive();
        while (true)
        {
            SkipWhitespace();
            if (Match("<<")) left = (long)left << (int)ParseAdditive();
            else if (Match(">>")) left = (long)left >> (int)ParseAdditive();
            else break;
        }
        return left;
    }

    private double ParseAdditive()
    {
        double left = ParseMultiplicative();
        while (true)
        {
            SkipWhitespace();
            if (Match('+')) left += ParseMultiplicative();
            else if (Match('-')) left -= ParseMultiplicative();
            else break;
        }
        return left;
    }

    private double ParseMultiplicative()
    {
        double left = ParsePower();
        while (true)
        {
            SkipWhitespace();
            if (Match('*')) left *= ParsePower();
            else if (Match('/'))
            {
                double denom = ParsePower();
                left = Math.Abs(denom) < double.Epsilon ? 0 : left / denom;
            }
            else if (Match('%'))
            {
                double denom = ParsePower();
                left = Math.Abs(denom) < double.Epsilon ? 0 : left % denom;
            }
            else break;
        }
        return left;
    }

    private double ParsePower()
    {
        double left = ParseUnary();
        SkipWhitespace();
        if (Match("**") || Match('^'))
        {
            double exp = ParsePower();
            return Math.Pow(left, exp);
        }
        return left;
    }

    private double ParseUnary()
    {
        SkipWhitespace();
        if (Match('+')) return ParseUnary();
        if (Match('-')) return -ParseUnary();
        if (Match('~')) return ~(long)ParseUnary();
        if (Match('!')) return ParseUnary() == 0 ? 1 : 0;
        return ParsePrimary();
    }

    private double ParsePrimary()
    {
        SkipWhitespace();
        if (Match('('))
        {
            double v = ParseTernary();
            SkipWhitespace();
            Expect(')');
            return v;
        }

        if (Peek() == '0' && (PeekNext() == 'x' || PeekNext() == 'X'))
        {
            _pos += 2;
            int start = _pos;
            while (_pos < _expr.Length && Uri.IsHexDigit(_expr[_pos])) _pos++;
            return Convert.ToInt64(_expr[start.._pos], 16);
        }

        if (char.IsDigit(Peek()) || Peek() == '.')
        {
            int start = _pos;
            while (_pos < _expr.Length && (char.IsDigit(_expr[_pos]) || _expr[_pos] == '.')) _pos++;
            if (_pos < _expr.Length && (_expr[_pos] == 'e' || _expr[_pos] == 'E'))
            {
                _pos++;
                if (_pos < _expr.Length && (_expr[_pos] == '+' || _expr[_pos] == '-')) _pos++;
                while (_pos < _expr.Length && char.IsDigit(_expr[_pos])) _pos++;
            }
            return double.Parse(_expr[start.._pos], CultureInfo.InvariantCulture);
        }

        if (char.IsLetter(Peek()) || Peek() == '_')
        {
            int start = _pos;
            while (_pos < _expr.Length && (char.IsLetterOrDigit(_expr[_pos]) || _expr[_pos] == '_')) _pos++;
            string ident = _expr[start.._pos].ToUpperInvariant();
            SkipWhitespace();
            if (Match('('))
            {
                var args = new List<double>();
                SkipWhitespace();
                if (!Match(')'))
                {
                    do
                    {
                        args.Add(ParseTernary());
                        SkipWhitespace();
                    } while (Match(','));
                    Expect(')');
                }
                return CallFunction(ident, args);
            }

            return ident switch
            {
                "PI" => Math.PI,
                "E" => Math.E,
                "TRUE" => 1,
                "FALSE" => 0,
                _ => throw new FormatException($"Unknown identifier '{ident}'.")
            };
        }

        throw new FormatException($"Unexpected character '{Peek()}' at position {_pos}.");
    }

    private static double CallFunction(string name, List<double> a) => name switch
    {
        "SIN" => Math.Sin(a[0]),
        "COS" => Math.Cos(a[0]),
        "TAN" => Math.Tan(a[0]),
        "ASIN" => Math.Asin(a[0]),
        "ACOS" => Math.Acos(a[0]),
        "ATAN" => Math.Atan(a[0]),
        "ATAN2" => Math.Atan2(a[0], a[1]),
        "SQRT" => Math.Sqrt(a[0]),
        "ABS" => Math.Abs(a[0]),
        "EXP" => Math.Exp(a[0]),
        "LN" => Math.Log(a[0]),
        "LOG" => a.Count > 1 ? Math.Log(a[0], a[1]) : Math.Log10(a[0]),
        "CEIL" => Math.Ceiling(a[0]),
        "FLOOR" => Math.Floor(a[0]),
        "ROUND" => a.Count > 1 ? Math.Round(a[0], (int)a[1]) : Math.Round(a[0]),
        "TRUNC" => Math.Truncate(a[0]),
        "FRAC" => a[0] - Math.Truncate(a[0]),
        "MOD" => a[0] % a[1],
        "MIN" => a.Min(),
        "MAX" => a.Max(),
        "CLAMP" => Math.Clamp(a[0], a[1], a[2]),
        "RAD" => a[0] * Math.PI / 180.0,
        "DEG" => a[0] * 180.0 / Math.PI,
        "SGN" => Math.Sign(a[0]),
        "RANDOM" => a.Count >= 2 ? Rng.Next((int)a[0], (int)a[1] + 1) : Rng.NextDouble(),
        _ => throw new FormatException($"Unknown math function '{name}'.")
    };

    private static bool AreMatchingOuterParens(string s)
    {
        int depth = 0;
        for (int i = 0; i < s.Length; i++)
        {
            if (s[i] == '(') depth++;
            else if (s[i] == ')')
            {
                depth--;
                if (depth == 0 && i < s.Length - 1) return false;
            }
        }
        return depth == 0;
    }

    private void SkipWhitespace()
    {
        while (_pos < _expr.Length && char.IsWhiteSpace(_expr[_pos])) _pos++;
    }

    private char Peek() => _pos < _expr.Length ? _expr[_pos] : '\0';
    private char PeekNext() => _pos + 1 < _expr.Length ? _expr[_pos + 1] : '\0';

    private bool Match(char c)
    {
        if (Peek() == c)
        {
            _pos++;
            return true;
        }
        return false;
    }

    private bool Match(string s)
    {
        if (_expr.AsSpan(_pos).StartsWith(s, StringComparison.OrdinalIgnoreCase))
        {
            _pos += s.Length;
            return true;
        }
        return false;
    }

    private void Expect(char c)
    {
        if (!Match(c))
        {
            throw new FormatException($"Expected '{c}' at position {_pos}.");
        }
    }
}
