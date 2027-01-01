using System.Security.Cryptography;

namespace KcdNeuralEdition.Core.Security;

public static class Hashing
{
    public static string Sha256Hex(string filePath)
    {
        // Antivirus filters and games holding image sections can cause transient sharing violations:
        // retry briefly, then fall back to a plain read-share open.
        Exception? last = null;
        for (var attempt = 0; attempt < 4; attempt++)
        {
            try
            {
                var share = attempt < 3 ? FileShare.ReadWrite | FileShare.Delete : FileShare.Read;
                using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, share, 1024 * 1024, FileOptions.SequentialScan);
                return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                last = ex;
                Thread.Sleep(60 * (attempt + 1));
            }
        }
        throw last!;
    }

    public static string Sha256Hex(byte[] data) => Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();

    public static string Sha256HexOfText(string text, System.Text.Encoding? encoding = null)
        => Sha256Hex((encoding ?? System.Text.Encoding.UTF8).GetBytes(text));

    public static bool IsValidSha256(string? value)
    {
        if (value is null || value.Length != 64)
        {
            return false;
        }
        foreach (var c in value)
        {
            if (!Uri.IsHexDigit(c))
            {
                return false;
            }
        }
        return true;
    }

    public static string NormalizeSha256(string? value) => (value ?? string.Empty).Trim().ToLowerInvariant();

    public static bool FixedTimeEqualsHex(string a, string b)
    {
        var ab = Convert.FromHexString(NormalizeSha256(a));
        var bb = Convert.FromHexString(NormalizeSha256(b));
        return CryptographicOperations.FixedTimeEquals(ab, bb);
    }
}
