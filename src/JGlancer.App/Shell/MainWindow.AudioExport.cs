using System.Diagnostics;
using JGlancer.App.AudioExport;
using JGlancer.App.FileOps;
using JGlancer.App.Settings;
using JGlancer.Core.FileOps;
using JGlancer.Core.Localization;
using JGlancer.Core.Playback;
using JGlancer.Mpv;
using JGlancer.Platform.Windows;

namespace JGlancer.App.Shell;

/// <summary>
/// Export Audio… (W-121): the video's audio tracks are read, the window asks which and how, then each track is saved
/// in the background as its own file. A toast says when it is done, with Show in Explorer; Ctrl+Z moves the files to
/// the Recycle Bin. The video is only read.
/// </summary>
internal sealed partial class MainWindow
{
    void Actions.IActionHost.ExportAudio(string video) => _ = ExportAudioAsync(video);

    private async Task ExportAudioAsync(string video)
    {
        if (_fileOps is not { } fileOps)
        {
            return;
        }
        var name = Path.GetFileName(video);
        var listed = await MpvTrackProbe.AudioTracksAsync(video, CancellationToken.None);
        var tracks = listed.Select((t, i) => new AudioTrackInfo(t.Id, i + 1, t.Title, t.Language, t.Codec, t.Channels, t.IsDefault)).ToList();
        if (tracks.Count == 0)
        {
            fileOps.ShowMessage(L.T("“{0}” has no sound", name));
            return;
        }
        if (await AudioExportWindow.AskAsync(this, video, tracks, SettingsStore.Current.Settings.AudioExportFormat) is not { } request)
        {
            return;
        }
        SettingsStore.Current.Update(s => s with { AudioExportFormat = request.Format });
        fileOps.ShowMessage(L.T("Exporting the audio of “{0}”…", name));
        var made = new List<string>();
        try
        {
            foreach (var track in request.Tracks)
            {
                var target = Path.Combine(request.Folder, AudioExports.FileName(video, track, tracks.Count, request.Format));
                made.Add(await Task.Run(() => AudioTrackExporter.SaveAsync(video, track, request.Format, target, CancellationToken.None)));
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or NotSupportedException
            or System.Runtime.InteropServices.COMException)
        {
            Trace.TraceWarning($"Audio export of {video} failed: {error}");
            // What was saved before stays, and can be undone.
            if (made.Count > 0)
            {
                fileOps.RegisterCreated(UndoKind.ExportAudio, made, new Toast(L.T("Couldn't export the audio of “{0}”", name), CanUndo: true));
            }
            else
            {
                fileOps.ShowMessage(L.T("Couldn't export the audio of “{0}”", name));
            }
            return;
        }
        var message = made.Count == 1 ? L.T("Exported “{0}”", Path.GetFileName(made[0])) : L.T("Exported audio tracks: {0}", made.Count);
        fileOps.RegisterCreated(UndoKind.ExportAudio, made,
            new Toast(message, ActionLabel: L.T("Show in Explorer"), Action: () => ShellFiles.ShowInExplorer(made)));
    }
}
