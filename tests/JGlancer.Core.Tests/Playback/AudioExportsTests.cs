using JGlancer.Core.Actions;
using JGlancer.Core.Model;
using JGlancer.Core.Playback;

namespace JGlancer.Core.Tests.Playback;

public sealed class AudioExportsTests
{
    private static readonly AudioTrackInfo Main = new(1, 1, "Main", "eng", "aac", 6, IsDefault: false);
    private static readonly AudioTrackInfo Commentary = new(2, 2, "Director: \"Notes\"", null, "aac", 2, IsDefault: true);

    [Fact]
    public void OneTrackKeepsTheVideosNameAndSeveralAreNumbered()
    {
        Assert.Equal("Film.m4a", AudioExports.FileName(@"C:\Videos\Film.mkv", Main, 1, AudioExportFormat.M4a));
        Assert.Equal("Film - Audio 1 (eng, Main).flac", AudioExports.FileName(@"C:\Videos\Film.mkv", Main, 2, AudioExportFormat.Flac));
        // Characters Windows refuses become "_".
        Assert.Equal("Film - Audio 2 (Director_ _Notes_).wav", AudioExports.FileName(@"C:\Videos\Film.mkv", Commentary, 2, AudioExportFormat.Wav));
    }

    [Fact]
    public void TheDefaultTrackIsTheFirstChoice()
    {
        Assert.Equal(new HashSet<long> { 2 }, AudioExports.FirstChoice([Main, Commentary]));
        Assert.Equal(new HashSet<long> { 1 }, AudioExports.FirstChoice([Main, Commentary with { IsDefault = false }]));
        Assert.Empty(AudioExports.FirstChoice([]));
        Assert.Equal(256, AudioExports.AacKilobits(2));
        Assert.Equal(384, AudioExports.AacKilobits(6));
    }

    [Fact]
    public void ExportAudioIsForOneVideo()
    {
        var features = new HashSet<ActionFeature> { ActionFeature.FileOperations };
        ActionAvailability For(int count, MediaKind kind, ActionPlace place = ActionPlace.Library) =>
            ActionRegistry.Availability(ActionId.ExportAudio, new ActionSelection(count, new HashSet<MediaKind> { kind }, place), features, new HashSet<MediaKind>());
        Assert.Equal(ActionAvailability.Enabled, For(1, MediaKind.Video));
        Assert.Equal(ActionAvailability.Enabled, For(1, MediaKind.Video, ActionPlace.Viewer));
        Assert.Equal(ActionAvailability.Disabled, For(3, MediaKind.Video));
        Assert.Equal(ActionAvailability.Hidden, For(1, MediaKind.Audio));
        Assert.Equal(ActionAvailability.Hidden, For(1, MediaKind.Photo));
    }
}
