namespace JGlancer.Core.Model;

/// <summary>
/// File names on Windows are any UTF-16 code units, including a surrogate without its pair (an emoji cut in half by a
/// program that shortened the name). Such a string is no valid text: normalizing it throws and the database cannot
/// store it as it is.
/// </summary>
public static class Utf16Text
{
    /// <summary>Whether every surrogate in <paramref name="text"/> is half of a pair.</summary>
    public static bool IsWellFormed(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        for (var i = 0; i < text.Length; i++)
        {
            if (!char.IsSurrogate(text[i]))
            {
                continue;
            }
            if (!char.IsHighSurrogate(text[i]) || i + 1 == text.Length || !char.IsLowSurrogate(text[i + 1]))
            {
                return false;
            }
            i++;
        }
        return true;
    }

    /// <summary><paramref name="text"/> with every unpaired surrogate replaced by U+FFFD (for showing or sorting).</summary>
    public static string Repaired(string text)
    {
        if (IsWellFormed(text))
        {
            return text;
        }
        var repaired = text.ToCharArray();
        for (var i = 0; i < repaired.Length; i++)
        {
            if (char.IsHighSurrogate(repaired[i]) && i + 1 < repaired.Length && char.IsLowSurrogate(repaired[i + 1]))
            {
                i++;
            }
            else if (char.IsSurrogate(repaired[i]))
            {
                repaired[i] = '�';
            }
        }
        return new string(repaired);
    }
}
