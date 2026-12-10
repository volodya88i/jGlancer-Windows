using JGlancer.Core.Actions;
using JGlancer.Core.Conversion;
using JGlancer.Core.Model;

namespace JGlancer.Core.Tests.Conversion;

public sealed class ConversionsTests
{
    private static readonly ConvertChoice Choice = new();

    [Fact]
    public void ACopyGetsTheNewExtensionBesideTheOriginal() =>
        Assert.Equal(Path.Combine(@"C:\Photos", "IMG_1.jpg"),
            Conversions.Target(@"C:\Photos\IMG_1.heic", MediaKind.Photo, Choice, null, _ => false));

    [Fact]
    public void TheOriginalIsNeverReplaced()
    {
        // JPEG to a smaller JPEG: same name, so the copy takes the next free one.
        var target = Conversions.Target(@"C:\Photos\IMG_1.jpg", MediaKind.Photo, Choice, null, _ => false);
        Assert.Equal(Path.Combine(@"C:\Photos", "IMG_1 2.jpg"), target);
    }

    [Fact]
    public void ATakenNameMovesOn()
    {
        var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { @"C:\Music\Song.mp3", @"C:\Music\Song 2.mp3" };
        Assert.Equal(Path.Combine(@"C:\Music", "Song 3.mp3"),
            Conversions.Target(@"C:\Music\Song.flac", MediaKind.Audio, Choice, null, taken.Contains));
    }

    [Fact]
    public void AChosenFolderTakesTheCopies() =>
        Assert.Equal(Path.Combine(@"D:\Out", "clip.mp4"),
            Conversions.Target(@"C:\Videos\clip.mkv", MediaKind.Video, Choice, @"D:\Out", _ => false));

    [Fact]
    public void SoundOnlyMakesAVideoASong()
    {
        var choice = Choice with { Video = VideoTarget.SoundOnly, Audio = AudioTarget.Opus };
        Assert.Equal("opus", Conversions.Extension(MediaKind.Video, choice));
        Assert.Equal("mp4", Conversions.Extension(MediaKind.Video, Choice));
    }

    [Theory]
    [InlineData(4032, 3024, 0, 4032, 3024)]
    [InlineData(4032, 3024, 1920, 1920, 1440)]
    [InlineData(3024, 4032, 1920, 1440, 1920)]
    [InlineData(800, 600, 1920, 800, 600)]
    public void PhotosShrinkToTheLongestSideAndNeverGrow(int width, int height, int maxSide, int expectedWidth, int expectedHeight) =>
        Assert.Equal((expectedWidth, expectedHeight), Conversions.PhotoSize(width, height, maxSide));

    [Theory]
    [InlineData(3840, 2160, 1080, 1920, 1080)]
    [InlineData(2160, 3840, 1080, 1080, 1920)]
    [InlineData(1280, 720, 1080, 1280, 720)]
    [InlineData(1918, 1080, 0, 1918, 1080)]
    [InlineData(853, 480, 0, 854, 480)]
    [InlineData(1440, 1080, 720, 960, 720)]
    public void VideosShrinkByTheShorterSideToEvenSizes(int width, int height, int maxShortSide, int expectedWidth, int expectedHeight) =>
        Assert.Equal((expectedWidth, expectedHeight), Conversions.VideoSize(width, height, maxShortSide));

    [Fact]
    public void VideoBitRatesFollowTheFrameAndNeverPassTheOriginal()
    {
        Assert.Equal(6221, Conversions.VideoKilobits(VideoTarget.H264, ConvertQuality.High, 1920, 1080, 30, null));
        Assert.Equal(3732, Conversions.VideoKilobits(VideoTarget.Hevc, ConvertQuality.High, 1920, 1080, 30, null));
        Assert.Equal(2000, Conversions.VideoKilobits(VideoTarget.H264, ConvertQuality.High, 1920, 1080, 30, 2000));
        // An unknown frame rate counts as 30; tiny videos still get a usable rate.
        Assert.Equal(6221, Conversions.VideoKilobits(VideoTarget.H264, ConvertQuality.High, 1920, 1080, 0, null));
        Assert.Equal(200, Conversions.VideoKilobits(VideoTarget.Av1, ConvertQuality.Small, 160, 90, 30, null));
    }

    [Fact]
    public void LosslessFormatsHaveNoBitRate()
    {
        Assert.Null(Conversions.AudioKilobits(AudioTarget.Flac, ConvertQuality.Small, 2));
        Assert.Equal(320, Conversions.AudioKilobits(AudioTarget.Mp3, ConvertQuality.High, 2));
        Assert.Equal(384, Conversions.AudioKilobits(AudioTarget.M4a, ConvertQuality.High, 6));
        Assert.True(Conversions.IsLossless(PhotoTarget.Png));
        Assert.False(Conversions.IsLossless(PhotoTarget.Avif));
    }

    [Fact]
    public void HardwareEncodersComeFirstAndWindowsLast()
    {
        Assert.Equal("h264_nvenc", Conversions.VideoEncoders(VideoTarget.H264)[0]);
        Assert.Equal("h264_mf", Conversions.VideoEncoders(VideoTarget.H264)[^1]);
        Assert.Equal("libsvtav1", Conversions.VideoEncoders(VideoTarget.Av1)[^1]);
    }

    [Fact]
    public void ConvertTakesAnyFilesButNotTheCompareView()
    {
        var features = new HashSet<ActionFeature> { ActionFeature.FileOperations };
        var mixed = new HashSet<MediaKind> { MediaKind.Photo, MediaKind.Video, MediaKind.Audio };
        ActionAvailability For(int count, ActionPlace place, IReadOnlySet<ActionFeature>? with = null) =>
            ActionRegistry.Availability(ActionId.Convert, new ActionSelection(count, mixed, place), with ?? features, new HashSet<MediaKind>());
        Assert.Equal(ActionAvailability.Enabled, For(12, ActionPlace.Library));
        Assert.Equal(ActionAvailability.Enabled, For(1, ActionPlace.Viewer));
        Assert.Equal(ActionAvailability.Enabled, For(3, ActionPlace.Album));
        Assert.Equal(ActionAvailability.Hidden, For(2, ActionPlace.Compare));
        Assert.Equal(ActionAvailability.Hidden, For(1, ActionPlace.Library, new HashSet<ActionFeature>()));
    }
}
