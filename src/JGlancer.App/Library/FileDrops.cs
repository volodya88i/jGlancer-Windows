using Avalonia.Input;
using Avalonia.Platform.Storage;

namespace JGlancer.App.Library;

/// <summary>
/// Files dropped on a library folder (a sidebar row, a folder row of the list): which files, and whether they are moved
/// or copied there, as Explorer decides.
/// </summary>
internal static class FileDrops
{
    /// <summary>The files (not folders) a drag carries, by their paths on disk.</summary>
    public static List<string> Files(DragEventArgs e) =>
        e.DataTransfer.TryGetFiles()?.OfType<IStorageFile>()
            .Select(file => file.TryGetLocalPath())
            .OfType<string>()
            .ToList() ?? [];

    /// <summary>As Explorer: Ctrl copies, Shift moves; otherwise a move on the same drive and a copy to another.</summary>
    public static bool Copies(DragEventArgs e, IReadOnlyList<string> files, string folder) =>
        e.KeyModifiers.HasFlag(KeyModifiers.Control)
        || (!e.KeyModifiers.HasFlag(KeyModifiers.Shift)
            && !string.Equals(Path.GetPathRoot(files[0]), Path.GetPathRoot(folder), StringComparison.OrdinalIgnoreCase));
}
