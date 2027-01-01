using System.Text;
using KcdNeuralEdition.Core.Ini;
using Xunit;

namespace KcdNeuralEdition.UnitTests;

public class IniDocumentTests
{
    private const string Sample = "; header comment\r\n; second line\r\n\r\n[Libraries]\r\n; keep this comment\r\nOptiDllPath = auto\r\n\r\n[Upscalers]\r\nDx11Upscaler = fsr31_12\r\n\r\n[DlssNr]\r\nEnabled = false\r\nPasses = 1\r\nPasses = 2\r\n";

    [Fact]
    public void Set_PreservesCommentsOrderAndUnrelatedKeys()
    {
        var doc = IniDocument.Parse(Sample);
        var result = doc.Set("Dx11Upscaler", "ffx_12", "Upscalers");
        Assert.True(result.Changed);
        Assert.Equal("fsr31_12", result.PreviousValue);
        var text = doc.ToText();
        Assert.Contains("; header comment", text);
        Assert.Contains("; keep this comment", text);
        Assert.Contains("Dx11Upscaler = ffx_12", text);
        Assert.Contains("OptiDllPath = auto", text);
        Assert.Contains("Enabled = false", text);
        Assert.EndsWith("\r\n", text);
    }

    [Fact]
    public void DuplicateKeys_AreConsolidated_FirstWinsAndIsReported()
    {
        var doc = IniDocument.Parse("[DlssNr]\nPasses = 1\nPasses = 2\n");
        var r = doc.Set("Passes", "3", "DlssNr");
        Assert.True(r.Changed);
        Assert.True(r.WasDuplicate);
        Assert.Equal("3", doc.Get("Passes", "DlssNr"));
        var occurrences = doc.ToText().Split("Passes =").Length - 1;
        Assert.Equal(1, occurrences);
        // Setting the same value again is a no-op
        var again = doc.Set("Passes", "3", "DlssNr");
        Assert.False(again.Changed);
    }

    [Fact]
    public void MissingSectionAndKey_AreAppended()
    {
        var doc = IniDocument.Parse("[A]\nKey = 1\n");
        var r = doc.Set("NewKey", "value", "B");
        Assert.True(r.Changed);
        var text = doc.ToText();
        Assert.Contains("[B]", text);
        Assert.Contains("NewKey = value", text);
        Assert.Equal(1, doc.Get("Key", "A") is null ? 0 : 1);
        Assert.Equal("1", doc.Get("Key", "A"));
    }

    [Fact]
    public void Remove_DeletesOnlyInRequestedSection()
    {
        var doc = IniDocument.Parse("[A]\nX = 1\n[B]\nX = 2\n");
        Assert.True(doc.Remove("X", "A"));
        Assert.Null(doc.Get("X", "A"));
        Assert.Equal("2", doc.Get("X", "B"));
    }

    [Fact]
    public void Encoding_Utf8Bom_And_Utf16_And_Crlf_ArePreserved()
    {
        var text = "; комментарий\r\n[DlssNr]\r\nEnabled = false\r\n";
        var utf8Bom = new byte[] { 0xEF, 0xBB, 0xBF }.Concat(Encoding.UTF8.GetBytes(text)).ToArray();
        var doc = IniDocument.Parse(IniDocument.Decode(utf8Bom).Text);
        doc.Set("Enabled", "true", "DlssNr");
        var bytes = IniDocument.Encode(doc.ToText(), IniEncodingKind.Utf8Bom);
        Assert.Equal(0xEF, bytes[0]);
        Assert.Equal(0xBB, bytes[1]);
        Assert.Equal(0xBF, bytes[2]);
        var round = Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
        Assert.Contains("; комментарий", round);
        Assert.Contains("Enabled = true", round);
        Assert.Contains("\r\n", round);

        var utf16 = new byte[] { 0xFF, 0xFE }.Concat(Encoding.Unicode.GetBytes("; café\r\n[Libraries]\r\nOptiDllPath = auto\r\n")).ToArray();
        var (decoded, enc) = IniDocument.Decode(utf16);
        Assert.Equal(IniEncodingKind.Utf16Le, enc);
        Assert.Contains("café", decoded);
    }

    [Fact]
    public void FileRoundTrip_KeepsLatin1Fallback()
    {
        var dir = Path.Combine(Path.GetTempPath(), "kcdne-ini-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var path = Path.Combine(dir, "x.ini");
            var latin = Encoding.Latin1.GetBytes("; caf\xE9\n[A]\nK = v\n");
            File.WriteAllBytes(path, latin);
            var doc = IniDocument.Load(path);
            Assert.Equal(IniEncodingKind.Latin1Fallback, doc.EncodingKind);
            doc.Set("K", "w", "A");
            doc.Save(path);
            var text = Encoding.Latin1.GetString(File.ReadAllBytes(path));
            Assert.Contains("caf\u00E9", text);
            Assert.Contains("K = w", text);
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void CaseInsensitiveKeysAndSections()
    {
        var doc = IniDocument.Parse("[libraries]\noptidllpath = AMDNR\\OptiScaler\n");
        Assert.Equal("AMDNR\\OptiScaler", doc.Get("OptiDllPath", "Libraries"));
    }
}
