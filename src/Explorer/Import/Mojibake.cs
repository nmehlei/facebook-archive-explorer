using System.Text;

namespace FacebookArchive.Import;

/// <summary>The regular export writes UTF-8 bytes as if each byte were a character. Undoes that where it is safe.</summary>
public static class Mojibake
{
    private static readonly UTF8Encoding Strict = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    public static string Repair(string s)
    {
        if (s.AsSpan().IndexOfAnyExceptInRange('\0', '\u007f') < 0 || s.AsSpan().IndexOfAnyExceptInRange('\0', 'ÿ') >= 0)
        {
            return s;
        }
        try
        {
            return Strict.GetString(Encoding.Latin1.GetBytes(s));
        }
        catch (DecoderFallbackException)
        {
            return s;
        }
    }
}
