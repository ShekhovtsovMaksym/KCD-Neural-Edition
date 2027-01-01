using System.Text;

namespace KcdNeuralEdition.Core.Detection;

/// <summary>Parser for Valve KeyValues text (libraryfolders.vdf, appmanifest_*.acf).</summary>
public static class VdfParser
{
    public static Dictionary<string, object> Parse(string text)
    {
        var parser = new Parser(text);
        return parser.ParseRoot();
    }

    private sealed class Parser(string text)
    {
        private int _pos;

        public Dictionary<string, object> ParseRoot()
        {
            var root = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
            while (true)
            {
                var key = ReadToken();
                if (key is null)
                {
                    break;
                }
                var value = ReadValue();
                root[key] = value;
            }
            return root;
        }

        private object ReadValue()
        {
            SkipWhitespace();
            if (_pos < text.Length && text[_pos] == '{')
            {
                _pos++;
                var obj = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
                while (true)
                {
                    SkipWhitespaceAndComments();
                    if (_pos >= text.Length)
                    {
                        throw new FormatException("Unterminated VDF object.");
                    }
                    if (text[_pos] == '}')
                    {
                        _pos++;
                        return obj;
                    }
                    var key = ReadToken();
                    if (key is null)
                    {
                        throw new FormatException("Unexpected end of VDF object.");
                    }
                    obj[key] = ReadValue();
                }
            }
            return ReadQuotedOrBareString();
        }

        private string ReadQuotedOrBareString()
        {
            SkipWhitespaceAndComments();
            if (_pos >= text.Length)
            {
                return string.Empty;
            }
            if (text[_pos] == '"')
            {
                _pos++;
                var sb = new StringBuilder();
                while (_pos < text.Length)
                {
                    var c = text[_pos++];
                    if (c == '\\' && _pos < text.Length)
                    {
                        var next = text[_pos++];
                        sb.Append(next switch
                        {
                            'n' => '\n',
                            't' => '\t',
                            '\\' => '\\',
                            '"' => '"',
                            _ => next,
                        });
                    }
                    else if (c == '"')
                    {
                        break;
                    }
                    else
                    {
                        sb.Append(c);
                    }
                }
                return sb.ToString();
            }

            var start = _pos;
            while (_pos < text.Length && !char.IsWhiteSpace(text[_pos]) && text[_pos] != '{' && text[_pos] != '}')
            {
                _pos++;
            }
            return text[start.._pos];
        }

        private string? ReadToken()
        {
            SkipWhitespaceAndComments();
            if (_pos >= text.Length || text[_pos] == '}')
            {
                return null;
            }
            if (text[_pos] == '{')
            {
                return null;
            }
            return ReadQuotedOrBareString();
        }

        private void SkipWhitespaceAndComments()
        {
            SkipWhitespace();
            while (_pos + 1 < text.Length && text[_pos] == '/' && text[_pos + 1] == '/')
            {
                while (_pos < text.Length && text[_pos] != '\n')
                {
                    _pos++;
                }
                SkipWhitespace();
            }
        }

        private void SkipWhitespace()
        {
            while (_pos < text.Length && (char.IsWhiteSpace(text[_pos]) || text[_pos] == '\uFEFF'))
            {
                _pos++;
            }
        }
    }

    public static string? GetString(IReadOnlyDictionary<string, object> dict, string key)
        => dict.TryGetValue(key, out var v) && v is string s ? s : null;

    public static Dictionary<string, object>? GetObject(IReadOnlyDictionary<string, object> dict, string key)
        => dict.TryGetValue(key, out var v) && v is Dictionary<string, object> d ? d : null;
}

public static class VdfStringExtensions
{
    public static string NormalizeLibraryPath(this string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return path;
        }
        var p = path.Trim();
        if (p.StartsWith(@"\\?\UNC\", StringComparison.Ordinal))
        {
            p = @"\\" + p[8..];
        }
        else if (p.StartsWith(@"\\?\", StringComparison.Ordinal))
        {
            p = p[4..];
        }
        return p.Replace('/', '\\');
    }
}
