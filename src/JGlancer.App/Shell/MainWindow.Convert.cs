using JGlancer.App.Conversion;
using JGlancer.App.FileOps;
using JGlancer.App.Settings;
using JGlancer.Core.FileOps;

namespace JGlancer.App.Shell;

/// <summary>
/// Convert… (W-125): the window asks what the files become, then they go to the window's queue
/// (<see cref="ConvertJobs"/>) with the card at the bottom. When a run ends a toast says what it made, with Show in
/// Explorer; Ctrl+Z moves the new files to the Recycle Bin. The originals are only read.
/// </summary>
internal sealed partial class MainWindow
{
    private ConvertJobs? _conversions;

    private void AttachConversions(FileOperationsModel fileOps)
    {
        _conversions = new ConvertJobs((_, result) => fileOps.RegisterCreated(UndoKind.Convert, result.Made, result.Toast));
        ConvertProgress.Jobs = _conversions;
    }

    void Actions.IActionHost.Convert(IReadOnlyList<string> files) => _ = ConvertAsync(files);

    private async Task ConvertAsync(IReadOnlyList<string> files)
    {
        if (_conversions is not { } jobs || files.Count == 0)
        {
            return;
        }
        if (await ConvertWindow.AskAsync(this, files, SettingsStore.Current.Settings.Convert) is not { } run)
        {
            return;
        }
        SettingsStore.Current.Update(s => s with { Convert = run.Choice });
        jobs.Enqueue(run);
    }
}
