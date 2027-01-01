using System.Text;

namespace KcdNeuralEdition.Core.Ini;

public enum IniEncodingKind
{
    Utf8NoBom,
    Utf8Bom,
    Utf16Le,
    Utf16Be,
    Latin1Fallback,
}

public sealed record IniSetResult(bool Changed, string? PreviousValue, bool WasDuplicate);

/// <summary>
/// Line-preserving INI editor. Comments, blank lines, unknown keys, ordering, encoding BOM and line endings survive edits.
/// Duplicate keys are consolidated within a section (first occurrence wins and is updated, later duplicates removed).
/// </summary>
public sealed class IniDocument
{
    private readonly List<IniLine> _lines = [];
    private readonly IniEncodingKind _encoding;
    private readonly string _newLine;

    private sealed class IniLine
    {
        public string Text { get; set; } = string.Empty;
        public bool IsSection { get; set; }
        public string? SectionName { get; set; }
        public bool IsKeyValue { get; set; }
        public string? Key { get; set; }
        public string? Value { get; set; }
        public string? KeyPrefix { get; set; } // text before key, e.g. leading whitespace
        public string? Separator { get; set; }  // e.g. " = "
    }

    public IniEncodingKind EncodingKind => _encoding;
    public string NewLine => _newLine;
    public bool HasTrailingNewLine { get; private set; }
    public IReadOnlyList<string> Sections => _lines.Where(l => l.IsSection && l.SectionName is not null).Select(l => l.SectionName!).ToList();

    private IniDocument(IniEncodingKind encoding, string newLine)
    {
        _encoding = encoding;
        _newLine = newLine;
    }

    public static IniDocument Parse(string text)
    {
        var encoding = IniEncodingKind.Utf8NoBom;
        var newLine = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var doc = new IniDocument(encoding, newLine);
        if (text.Length == 0)
        {
            return doc;
        }

        var startsWithBom = text.Length > 0 && text[0] == '\uFEFF';
        if (startsWithBom)
        {
            doc = new IniDocument(IniEncodingKind.Utf8Bom, newLine);
            text = text[1..];
        }

        doc.HasTrailingNewLine = text.EndsWith('\n');
        var rawLines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        var count = rawLines.Length;
        if (doc.HasTrailingNewLine)
        {
            count--;
        }

        string? currentSection = null;
        for (var i = 0; i < count; i++)
        {
            var raw = rawLines[i];
            if (raw.EndsWith('\r'))
            {
                raw = raw[..^1];
            }

            var line = ParseLine(raw, currentSection);
            if (line.IsSection)
            {
                currentSection = line.SectionName;
            }
            doc._lines.Add(line);
        }
        return doc;
    }

    public static IniDocument Load(string path)
    {
        var bytes = File.ReadAllBytes(path);
        var (text, encoding) = Decode(bytes);
        var doc = Parse(text);
        return new IniDocument(encoding, doc._newLine) { HasTrailingNewLine = doc.HasTrailingNewLine }.WithLines(doc._lines);
    }

    private IniDocument WithLines(List<IniLine> lines)
    {
        _lines.Clear();
        _lines.AddRange(lines);
        return this;
    }

    public static (string Text, IniEncodingKind Encoding) Decode(byte[] bytes)
    {
        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
        {
            return (Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3), IniEncodingKind.Utf8Bom);
        }
        if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
        {
            return (Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2), IniEncodingKind.Utf16Le);
        }
        if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
        {
            return (Encoding.BigEndianUnicode.GetString(bytes, 2, bytes.Length - 2), IniEncodingKind.Utf16Be);
        }
        try
        {
            var strict = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
            return (strict.GetString(bytes), IniEncodingKind.Utf8NoBom);
        }
        catch (DecoderFallbackException)
        {
            return (Encoding.Latin1.GetString(bytes), IniEncodingKind.Latin1Fallback);
        }
    }

    public static byte[] Encode(string text, IniEncodingKind encoding)
    {
        return encoding switch
        {
            IniEncodingKind.Utf8Bom => [0xEF, 0xBB, 0xBF, .. Encoding.UTF8.GetBytes(text)],
            IniEncodingKind.Utf16Le => [0xFF, 0xFE, .. Encoding.Unicode.GetBytes(text)],
            IniEncodingKind.Utf16Be => [0xFE, 0xFF, .. Encoding.BigEndianUnicode.GetBytes(text)],
            IniEncodingKind.Latin1Fallback => Encoding.Latin1.GetBytes(text),
            _ => new UTF8Encoding(false).GetBytes(text),
        };
    }

    private static IniLine ParseLine(string raw, string? currentSection)
    {
        var trimmed = raw.Trim();
        if (trimmed.Length == 0)
        {
            return new IniLine { Text = raw };
        }
        if (trimmed[0] is ';' or '#')
        {
            return new IniLine { Text = raw };
        }
        if (trimmed[0] == '[' && trimmed[^1] == ']')
        {
            var name = trimmed[1..^1].Trim();
            return new IniLine { Text = raw, IsSection = true, SectionName = name };
        }

        var eq = raw.IndexOf('=');
        if (eq > 0)
        {
            var keyPart = raw[..eq];
            var value = raw[(eq + 1)..];
            var leading = keyPart.Length - keyPart.TrimStart().Length;
            var key = keyPart.Trim();
            if (key.Length > 0 && !key.StartsWith(';') && !key.StartsWith('#'))
            {
                return new IniLine
                {
                    Text = raw,
                    IsKeyValue = true,
                    Key = key,
                    Value = value.Trim(),
                    KeyPrefix = raw[..leading],
                    Separator = "=",
                };
            }
        }
        return new IniLine { Text = raw };
    }

    public string? Get(string key, string? section = null)
    {
        var line = FindLine(key, section);
        return line?.Value;
    }

    public bool ContainsKey(string key, string? section = null) => FindLine(key, section) is not null;

    public IReadOnlyDictionary<string, string> GetSection(string? section)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in _lines)
        {
            if (line.IsSection && string.Equals(line.SectionName, section, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }
            if (line.IsKeyValue && line.Key is not null && line.Value is not null && seen.Add(line.Key) && GetKeySection(line, section))
            {
                result[line.Key] = line.Value;
            }
        }
        return result;
    }

    private bool GetKeySection(IniLine line, string? section) => string.Equals(GetLineSection(line), section, StringComparison.OrdinalIgnoreCase);

    private string? GetLineSection(IniLine target)
    {
        string? current = null;
        foreach (var line in _lines)
        {
            if (ReferenceEquals(line, target))
            {
                return current;
            }
            if (line.IsSection)
            {
                current = line.SectionName;
            }
        }
        return null;
    }

    private IniLine? FindLine(string key, string? section)
    {
        string? current = null;
        foreach (var line in _lines)
        {
            if (line.IsSection)
            {
                current = line.SectionName;
                continue;
            }
            if (line.IsKeyValue && string.Equals(line.Key, key, StringComparison.OrdinalIgnoreCase) && string.Equals(current, section, StringComparison.OrdinalIgnoreCase))
            {
                return line;
            }
        }
        return null;
    }

    /// <summary>Sets a key value; returns whether anything changed. Removes duplicate occurrences in the same section.</summary>
    public IniSetResult Set(string key, string value, string? section = null)
    {
        var sectionExists = section is null || _lines.Any(l => l.IsSection && string.Equals(l.SectionName, section, StringComparison.OrdinalIgnoreCase));
        if (!sectionExists)
        {
            if (_lines.Count > 0)
            {
                _lines.Add(new IniLine { Text = string.Empty });
            }
            _lines.Add(new IniLine { Text = $"[{section}]", IsSection = true, SectionName = section });
        }

        IniLine? first = null;
        var duplicates = new List<IniLine>();
        string? current = null;
        foreach (var line in _lines)
        {
            if (line.IsSection)
            {
                current = line.SectionName;
                continue;
            }
            if (line.IsKeyValue && string.Equals(line.Key, key, StringComparison.OrdinalIgnoreCase) && string.Equals(current, section, StringComparison.OrdinalIgnoreCase))
            {
                if (first is null)
                {
                    first = line;
                }
                else
                {
                    duplicates.Add(line);
                }
            }
        }

        if (first is not null)
        {
            var previous = first.Value;
            var duplicate = duplicates.Count > 0;
            foreach (var d in duplicates)
            {
                _lines.Remove(d);
            }
            if (string.Equals(previous, value, StringComparison.Ordinal))
            {
                return new IniSetResult(false, previous, duplicate);
            }
            first.Value = value;
            first.Text = $"{first.KeyPrefix}{first.Key} = {value}";
            return new IniSetResult(true, previous, duplicate);
        }

        var newLine = new IniLine
        {
            IsKeyValue = true,
            Key = key,
            Value = value,
            KeyPrefix = string.Empty,
            Separator = "=",
            Text = $"{key} = {value}",
        };

        if (section is null)
        {
            // Insert before the first section header so that section-less keys stay at the top.
            var idx = _lines.FindIndex(l => l.IsSection);
            if (idx >= 0)
            {
                _lines.Insert(idx, newLine);
            }
            else
            {
                _lines.Add(newLine);
            }
            return new IniSetResult(true, null, false);
        }

        var lastInSection = -1;
        current = null;
        for (var i = 0; i < _lines.Count; i++)
        {
            var line = _lines[i];
            if (line.IsSection)
            {
                if (current is not null && string.Equals(current, section, StringComparison.OrdinalIgnoreCase))
                {
                    break;
                }
                current = line.SectionName;
            }
            if (current is not null && string.Equals(current, section, StringComparison.OrdinalIgnoreCase))
            {
                lastInSection = i;
            }
        }

        if (lastInSection >= 0)
        {
            _lines.Insert(lastInSection + 1, newLine);
        }
        else
        {
            _lines.Add(newLine);
        }
        return new IniSetResult(true, null, false);
    }

    public bool Remove(string key, string? section = null)
    {
        var removed = false;
        string? current = null;
        for (var i = _lines.Count - 1; i >= 0; i--)
        {
            var line = _lines[i];
            if (line.IsSection)
            {
                current = line.SectionName;
                continue;
            }
            if (line.IsKeyValue && string.Equals(line.Key, key, StringComparison.OrdinalIgnoreCase) && string.Equals(GetLineSection(line), section, StringComparison.OrdinalIgnoreCase))
            {
                _lines.RemoveAt(i);
                removed = true;
            }
        }
        return removed;
    }

    public string ToText()
    {
        var sb = new StringBuilder();
        for (var i = 0; i < _lines.Count; i++)
        {
            sb.Append(_lines[i].Text);
            if (i < _lines.Count - 1 || HasTrailingNewLine)
            {
                sb.Append(_newLine);
            }
        }
        return sb.ToString();
    }

    public void Save(string path)
    {
        var bytes = Encode(ToText(), _encoding);
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }
        File.WriteAllBytes(path, bytes);
    }

    public static string? ReadValue(string path, string key, string? section = null)
    {
        if (!File.Exists(path))
        {
            return null;
        }
        return Load(path).Get(key, section);
    }
}
