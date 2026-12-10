namespace JGlancer.Platform.Windows;

/// <summary>
/// How much of a reading looks like real words (W-128): a recognizer for the wrong language turns "Привет" into
/// "IIPl/lBeT", mixing scripts, digits and slashes inside a word. Each word counts its letters when they are all of one
/// script (or its digits when it is a number) and costs them otherwise; the reading with the higher score wins.
/// </summary>
internal static class TextPlausibility
{
    private const string Edges = ".,;:!?\"'«»„“”‘’()[]{}<>—–-…*";

    public static int Score(IEnumerable<string> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        var score = 0;
        foreach (var line in lines)
        {
            foreach (var word in line.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                var core = word.Trim(Edges.ToCharArray());
                if (core.Length == 0)
                {
                    continue;
                }
                score += IsWord(core) || IsNumber(core) ? core.Length : -core.Length;
            }
        }
        return score;
    }

    /// <summary>Letters of one script, with an apostrophe or hyphen inside ("don't", "Санкт-Петербург").</summary>
    private static bool IsWord(string core)
    {
        Script? script = null;
        foreach (var c in core)
        {
            if (c is '\'' or '’' or '-')
            {
                continue;
            }
            if (!char.IsLetter(c))
            {
                return false;
            }
            var of = ScriptOf(c);
            if (script is { } seen && seen != of)
            {
                return false;
            }
            script = of;
        }
        return script is not null;
    }

    /// <summary>Digits, with separators inside (10:32, 2024-05-17, 3.5, 1/2).</summary>
    private static bool IsNumber(string core) =>
        char.IsDigit(core[0]) && char.IsDigit(core[^1]) && core.All(c => char.IsDigit(c) || c is '.' or ',' or ':' or '/' or '-');

    private enum Script
    {
        Latin,
        Cyrillic,
        Greek,
        Other,
    }

    private static Script ScriptOf(char c) => c switch
    {
        <= '\u024F' => Script.Latin,
        >= '\u0370' and <= '\u03FF' => Script.Greek,
        >= '\u0400' and <= '\u052F' => Script.Cyrillic,
        _ => Script.Other,
    };
}
