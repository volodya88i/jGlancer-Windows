using JGlancer.Core.Conversion;
using JGlancer.Core.Model;
using JGlancer.Core.Tests.Support;
using JGlancer.Mpv;
using JGlancer.Platform.Windows;

namespace JGlancer.Platform.Tests;

/// <summary>Convert… (W-125) on copies of the fixtures: every format is written, read back and the original left alone.</summary>
public sealed class MediaConverterTests
{
    private static Task<string> ConvertAsync(TemporaryDirectory folder, string name, MediaKind kind, ConvertChoice choice, Action<double>? progress = null)
    {
        var source = folder.Full(name);
        var target = Conversions.Target(source, kind, choice, null, File.Exists);
        return MediaConverter.ConvertAsync(source, kind, choice, target, progress, TestContext.Current.CancellationToken);
    }

    [Theory]
    [InlineData(PhotoTarget.Jpeg, "photo.jpg")]
    [InlineData(PhotoTarget.Png, "photo.png")]
    [InlineData(PhotoTarget.Tiff, "photo.tif")]
    public async Task HeicBecomesWhatWindowsWrites(PhotoTarget target, string expected)
    {
        using var folder = new TemporaryDirectory();
        Fixtures.CopyTo(folder, "photo.heic");
        var original = File.ReadAllBytes(folder.Full("photo.heic"));
        var made = await ConvertAsync(folder, "photo.heic", MediaKind.Photo, new ConvertChoice { Photo = target });
        Assert.Equal(folder.Full(expected), made);
        var facts = WicPhotoReader.Read(made);
        Assert.NotNull(facts);
        var source = WicPhotoReader.Read(folder.Full("photo.heic"))!;
        Assert.Equal((source.PixelWidth, source.PixelHeight), (facts.PixelWidth, facts.PixelHeight));
        if (target != PhotoTarget.Png)
        {
            // The date taken and the camera come along (PNG carries no EXIF).
            Assert.Equal("2024:05:17 10:32:00", facts.DateText);
            Assert.Equal("jGlancer Fixture", MediaDetailsReader.Read(made, MediaKind.Photo).Camera);
        }
        Assert.Equal(original, File.ReadAllBytes(folder.Full("photo.heic")));
        Assert.Empty(Directory.GetFiles(folder.Path, "*.partial"));
    }

    [Fact]
    public async Task ATurnedPhotoIsWrittenUprightWithItsCameraFacts()
    {
        using var folder = new TemporaryDirectory();
        Fixtures.CopyTo(folder, "photo_orientation6.jpg");
        var source = WicPhotoReader.Read(folder.Full("photo_orientation6.jpg"))!;
        Assert.Equal(6, source.Orientation);
        var made = await ConvertAsync(folder, "photo_orientation6.jpg", MediaKind.Photo, new ConvertChoice { PhotoMaxSide = 100 });
        // The same name is taken by the original: the copy goes beside it.
        Assert.Equal(folder.Full("photo_orientation6 2.jpg"), made);
        var facts = WicPhotoReader.Read(made)!;
        Assert.Equal(1, facts.Orientation);
        Assert.True(facts.PixelHeight > facts.PixelWidth);
        Assert.Equal(100, Math.Max(facts.PixelWidth, facts.PixelHeight));
        Assert.NotNull(source.DateText);
        Assert.Equal(source.DateText, facts.DateText);
    }

    [Fact]
    public async Task TransparencyStaysInPngAndLiesOnWhiteInJpeg()
    {
        using var folder = new TemporaryDirectory();
        Fixtures.CopyTo(folder, "photo_alpha.png");
        var png = await ConvertAsync(folder, "photo_alpha.png", MediaKind.Photo, new ConvertChoice { Photo = PhotoTarget.Png });
        var jpeg = await ConvertAsync(folder, "photo_alpha.png", MediaKind.Photo, new ConvertChoice { Photo = PhotoTarget.Jpeg });
        var decoder = new WicPhotoDecoder();
        var kept = decoder.Decode(png, 4000, 4000, default)!.Image;
        Assert.Contains(Enumerable.Range(0, kept.Pixels.Length / 4), i => kept.Pixels[i * 4 + 3] < 255);
        var flat = decoder.Decode(jpeg, 4000, 4000, default)!.Image;
        Assert.All(Enumerable.Range(0, flat.Pixels.Length / 4), i => Assert.Equal(255, flat.Pixels[i * 4 + 3]));
    }

    [Theory]
    [InlineData(PhotoTarget.Webp, "RIFF", 8, "WEBP")]
    [InlineData(PhotoTarget.Avif, "ftyp", 8, "avif")]
    public async Task FfmpegWritesWebpAndAvif(PhotoTarget target, string magic, int brandAt, string brand)
    {
        Assert.SkipUnless(MpvPlayer.IsAvailable, "libmpv is not in build\\deps (run scripts\\deps.ps1)");
        using var folder = new TemporaryDirectory();
        Fixtures.CopyTo(folder, "photo_landscape.jpg");
        var made = await ConvertAsync(folder, "photo_landscape.jpg", MediaKind.Photo, new ConvertChoice { Photo = target, PhotoQuality = ConvertQuality.Small });
        var bytes = File.ReadAllBytes(made);
        Assert.Contains(magic, System.Text.Encoding.ASCII.GetString(bytes, 0, 12), StringComparison.Ordinal);
        Assert.Equal(brand, System.Text.Encoding.ASCII.GetString(bytes, brandAt, 4));
    }

    [Fact]
    public async Task AVideoShrinksAndKeepsItsSound()
    {
        Assert.SkipUnless(MpvPlayer.IsAvailable, "libmpv is not in build\\deps (run scripts\\deps.ps1)");
        using var folder = new TemporaryDirectory();
        Fixtures.CopyTo(folder, "clip_with_audio.mp4");
        var source = (await MpvDetailsProbe.VideoShapeAsync(folder.Full("clip_with_audio.mp4"), TestContext.Current.CancellationToken))!;
        var progress = 0d;
        var choice = new ConvertChoice { VideoMaxShortSide = Math.Min(source.Width, source.Height) / 2 };
        var made = await ConvertAsync(folder, "clip_with_audio.mp4", MediaKind.Video, choice, p => progress = Math.Max(progress, p));
        Assert.Equal(folder.Full("clip_with_audio 2.mp4"), made);
        var shape = (await MpvDetailsProbe.VideoShapeAsync(made, TestContext.Current.CancellationToken))!;
        Assert.Equal(Conversions.VideoSize(source.Width, source.Height, choice.VideoMaxShortSide), (shape.Width, shape.Height));
        Assert.True(shape.HasAudio);
        Assert.Equal(source.Duration, shape.Duration, 0.2);
        Assert.Equal(1, progress);
    }

    [Fact]
    public async Task ATurnedVideoStandsUp()
    {
        Assert.SkipUnless(MpvPlayer.IsAvailable, "libmpv is not in build\\deps (run scripts\\deps.ps1)");
        using var folder = new TemporaryDirectory();
        Fixtures.CopyTo(folder, "portrait_rotated.mov");
        var source = (await MpvDetailsProbe.VideoShapeAsync(folder.Full("portrait_rotated.mov"), TestContext.Current.CancellationToken))!;
        Assert.True(source.Width > source.Height);
        var made = await ConvertAsync(folder, "portrait_rotated.mov", MediaKind.Video, new ConvertChoice { Video = VideoTarget.Hevc });
        var shape = (await MpvDetailsProbe.VideoShapeAsync(made, TestContext.Current.CancellationToken))!;
        Assert.Equal((source.Height, source.Width), (shape.Width, shape.Height));
    }

    [Theory]
    [InlineData(AudioTarget.Mp3, "mp3")]
    [InlineData(AudioTarget.M4a, "aac")]
    [InlineData(AudioTarget.Opus, "opus")]
    [InlineData(AudioTarget.Flac, "flac")]
    [InlineData(AudioTarget.Wav, "pcm_s16le")]
    public async Task SongsBecomeEveryAudioFormat(AudioTarget target, string codec)
    {
        Assert.SkipUnless(MpvPlayer.IsAvailable, "libmpv is not in build\\deps (run scripts\\deps.ps1)");
        using var folder = new TemporaryDirectory();
        Fixtures.CopyTo(folder, "tone_440_mono.wav");
        var made = await ConvertAsync(folder, "tone_440_mono.wav", MediaKind.Audio, new ConvertChoice { Audio = target });
        Assert.Equal(Conversions.Extension(target), Path.GetExtension(made)[1..]);
        var facts = await MpvAudioDecoder.ProbeAsync(made, TestContext.Current.CancellationToken);
        Assert.Equal(codec, facts?.Codec);
    }

    [Fact]
    public async Task SoundOnlyTakesAVideosSound()
    {
        Assert.SkipUnless(MpvPlayer.IsAvailable, "libmpv is not in build\\deps (run scripts\\deps.ps1)");
        using var folder = new TemporaryDirectory();
        Fixtures.CopyTo(folder, "clip_with_audio.mp4");
        var made = await ConvertAsync(folder, "clip_with_audio.mp4", MediaKind.Video, new ConvertChoice { Video = VideoTarget.SoundOnly, Audio = AudioTarget.Flac });
        Assert.Equal(folder.Full("clip_with_audio.flac"), made);
        Assert.Null(await MpvDetailsProbe.VideoShapeAsync(made, TestContext.Current.CancellationToken));
        Assert.Equal("flac", (await MpvAudioDecoder.ProbeAsync(made, TestContext.Current.CancellationToken))?.Codec);
    }

    [Fact]
    public async Task AFileThatIsNotMediaLeavesNothingBehind()
    {
        Assert.SkipUnless(MpvPlayer.IsAvailable, "libmpv is not in build\\deps (run scripts\\deps.ps1)");
        using var folder = new TemporaryDirectory();
        Fixtures.CopyTo(folder, "corrupt_garbage.jpg");
        await Assert.ThrowsAnyAsync<Exception>(() => ConvertAsync(folder, "corrupt_garbage.jpg", MediaKind.Photo, new ConvertChoice { Photo = PhotoTarget.Png }));
        Assert.Equal(["corrupt_garbage.jpg"], Directory.GetFiles(folder.Path).Select(Path.GetFileName));
    }
}
