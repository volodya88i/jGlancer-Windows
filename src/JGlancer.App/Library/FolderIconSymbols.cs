using JGlancer.Design;

namespace JGlancer.App.Library;

/// <summary>
/// The symbols a library folder's icon can be (macOS D-129): the icons closest to the Mac's 48 SF Symbols, in its order —
/// drives and folders, places, media, music, marks, nature, travel, people and things — drawn from the app's icons
/// (W-122). Stored by these names (Lucide's, the first set's), which stay so that chosen icons keep working.
/// </summary>
internal static class FolderIconSymbols
{
    public static IReadOnlyList<(string Name, string Data)> All { get; } =
    [
        ("hard-drive", JGGlyphs.HardDrive), ("server", JGGlyphs.Server), ("folder", JGGlyphs.Folder), ("inbox", JGGlyphs.Inbox),
        ("archive", JGGlyphs.Archive), ("package", JGGlyphs.Package), ("house", JGGlyphs.House), ("monitor", JGGlyphs.Monitor),
        ("laptop", JGGlyphs.Laptop), ("cloud", JGGlyphs.Cloud), ("image", JGGlyphs.Image), ("images", JGGlyphs.Images),
        ("camera", JGGlyphs.Camera), ("aperture", JGGlyphs.Aperture), ("film", JGGlyphs.Film), ("video", JGGlyphs.Video),
        ("tv", JGGlyphs.Tv), ("music", JGGlyphs.Music), ("list-music", JGGlyphs.ListMusic), ("headphones", JGGlyphs.Headphones),
        ("guitar", JGGlyphs.Guitar), ("piano", JGGlyphs.Piano), ("mic", JGGlyphs.Mic), ("audio-waveform", JGGlyphs.AudioWaveform),
        ("star", JGGlyphs.Star), ("heart", JGGlyphs.Heart), ("bookmark", JGGlyphs.Bookmark), ("tag", JGGlyphs.Tag),
        ("flag", JGGlyphs.Flag), ("zap", JGGlyphs.Zap), ("flame", JGGlyphs.Flame), ("sparkles", JGGlyphs.Sparkles),
        ("leaf", JGGlyphs.Leaf), ("sun", JGGlyphs.Sun), ("moon", JGGlyphs.Moon), ("cloud-sun", JGGlyphs.CloudSun),
        ("snowflake", JGGlyphs.Snowflake), ("plane", JGGlyphs.Plane), ("car", JGGlyphs.Car), ("globe", JGGlyphs.Globe),
        ("map", JGGlyphs.Map), ("user", JGGlyphs.User), ("users", JGGlyphs.Users), ("paw-print", JGGlyphs.PawPrint),
        ("gamepad-2", JGGlyphs.Gamepad2), ("palette", JGGlyphs.Palette), ("book", JGGlyphs.Book), ("gift", JGGlyphs.Gift),
    ];

    /// <summary>The path data of a stored symbol name; null for a name this app does not know.</summary>
    public static string? Data(string name) => All.FirstOrDefault(symbol => symbol.Name == name).Data;
}
