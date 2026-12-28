using System.Text;

namespace PGG.Net.Wire.Playground;

internal static class HexHelpers
{
    public static string ToSpacedHex(ReadOnlySpan<byte> bytes)
    {
        if (bytes.IsEmpty)
            return "(empty)";

        var chars = new char[bytes.Length * 3 - 1];
        const string alphabet = "0123456789ABCDEF";
        for (int i = 0; i < bytes.Length; i++)
        {
            byte b = bytes[i];
            int o = i * 3;
            chars[o] = alphabet[b >> 4];
            chars[o + 1] = alphabet[b & 0x0F];
            if (i + 1 < bytes.Length)
                chars[o + 2] = ' ';
        }
        return new string(chars);
    }

    public static bool TryParseHex(string? text, out byte[] bytes, out string error)
    {
        bytes = [];
        error = string.Empty;

        if (string.IsNullOrWhiteSpace(text))
            return true;

        var filtered = new StringBuilder(text.Length);
        foreach (char c in text)
        {
            if (c is ' ' or '\t' or '\r' or '\n' or '-' or ',' or ':')
                continue;
            if (!char.IsAsciiHexDigit(c))
            {
                error = $"Invalid hex character '{c}'.";
                return false;
            }
            filtered.Append(c);
        }

        if ((filtered.Length & 1) != 0)
        {
            error = "Hex input must contain an even number of digits (2 hex digits per byte).";
            return false;
        }

        bytes = Convert.FromHexString(filtered.ToString());
        return true;
    }

    public static string ToBinary8(byte value) =>
        Convert.ToString(value, 2).PadLeft(8, '0');
}
