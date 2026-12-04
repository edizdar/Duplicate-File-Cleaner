using System.Buffers.Binary;
using DuplicateSlayer.Comparison.Audio;
using DuplicateSlayer.Comparison.Image;
using DuplicateSlayer.Comparison.Video;
using DuplicateSlayer.Core.Models;
using ImageMagick;
using Xunit;

namespace DuplicateSlayer.Tests;

public class MediaComparisonTests : IDisposable
{
    private readonly string _tempDir;

    public MediaComparisonTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"DuplicateFileCleaner_Tests_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_tempDir))
                Directory.Delete(_tempDir, recursive: true);
        }
        catch { }
    }

    [Fact]
    public void SsimCalculator_DistinguishesDifferentImages_AndMatchesResizedJpeg()
    {
        string pngA = Path.Combine(_tempDir, "scene_a.png");
        string jpgAResized = Path.Combine(_tempDir, "scene_a_small.jpg");
        string pngB = Path.Combine(_tempDir, "scene_b.png");

        CreatePatternImage(pngA, 320, 240, patternType: 1);
        using (var resized = new MagickImage(pngA))
        {
            resized.Resize(160, 120);
            resized.Quality = 75;
            resized.Write(jpgAResized);
        }
        CreatePatternImage(pngB, 320, 240, patternType: 2);

        double ssimSameResized = SsimCalculator.CalculateSsim(pngA, jpgAResized);
        double ssimDifferent = SsimCalculator.CalculateSsim(pngA, pngB);

        Assert.True(ssimSameResized >= 0.80, $"Expected resized JPEG SSIM >= 0.80, got {ssimSameResized:F3}");
        Assert.True(ssimDifferent < 0.65, $"Expected different images SSIM < 0.65 (proving Q8 buffer fix), got {ssimDifferent:F3}");
    }

    [Fact]
    public async Task ImageCompareService_MatchesCrossFormatResizedAndRotated_RejectsDifferent()
    {
        string origPng = Path.Combine(_tempDir, "photo_orig.png");
        string smallJpg = Path.Combine(_tempDir, "photo_whatsapp.jpg");
        string rotatedPng = Path.Combine(_tempDir, "photo_rot90.png");
        string otherPng = Path.Combine(_tempDir, "totally_different.png");

        CreatePatternImage(origPng, 320, 240, patternType: 1);

        using (var img = new MagickImage(origPng))
        {
            img.Resize(160, 120);
            img.Quality = 72;
            img.Write(smallJpg);
        }

        using (var img = new MagickImage(origPng))
        {
            img.Rotate(90);
            img.Write(rotatedPng);
        }

        CreatePatternImage(otherPng, 320, 240, patternType: 2);

        var files = new[] { origPng, smallJpg, rotatedPng, otherPng }
            .Select(p =>
            {
                var fi = new FileInfo(p);
                return new ScannedFile(fi.FullName, fi.Length, fi.CreationTimeUtc, fi.LastWriteTimeUtc)
                {
                    FileName = fi.Name,
                    Extension = fi.Extension,
                    DirectoryPath = fi.DirectoryName ?? string.Empty
                };
            })
            .ToList();

        var comparer = new ImageCompareService(maxDegreeOfParallelism: 2, useSsimVerification: true);
        var profile = new ScanProfile { ImageSimilarityThreshold = 85.0 };

        var groups = (await comparer.CompareAsync(files, profile, null, CancellationToken.None)).ToList();

        Assert.Single(groups);
        var matchedNames = groups[0].Files.Select(f => f.FileName).ToHashSet();
        Assert.Contains("photo_orig.png", matchedNames);
        Assert.Contains("photo_whatsapp.jpg", matchedNames);
        Assert.Contains("photo_rot90.png", matchedNames);
        Assert.DoesNotContain("totally_different.png", matchedNames);
    }

    [Fact]
    public void TagCompareService_UntaggedFiles_DoNotFalselyMatch()
    {
        var svc = new TagCompareService();
        var untaggedA = new AudioTagInfo("", "", "", TimeSpan.FromSeconds(180), 320);
        var untaggedB = new AudioTagInfo("", "", "", TimeSpan.FromSeconds(182), 128);

        double score = svc.CompareTags(untaggedA, untaggedB);

        Assert.Equal(0.0, score);
    }

    [Fact]
    public void AcousticFingerprintService_MatchesDifferentSampleRateAndVolume_RejectsDifferentAudio()
    {
        string wavHiRes = Path.Combine(_tempDir, "song_44k.wav");
        string wavLowResQuiet = Path.Combine(_tempDir, "song_16k_quiet.wav");
        string wavDifferent = Path.Combine(_tempDir, "other_song.wav");

        CreateSyntheticWav(wavHiRes, sampleRate: 44100, durationSeconds: 4.0, volume: 0.9f, melodyVariant: 1);
        CreateSyntheticWav(wavLowResQuiet, sampleRate: 16000, durationSeconds: 4.0, volume: 0.35f, melodyVariant: 1);
        CreateSyntheticWav(wavDifferent, sampleRate: 44100, durationSeconds: 4.0, volume: 0.9f, melodyVariant: 2);

        var fpHi = AcousticFingerprintService.ComputeFingerprint(wavHiRes);
        var fpLow = AcousticFingerprintService.ComputeFingerprint(wavLowResQuiet);
        var fpDiff = AcousticFingerprintService.ComputeFingerprint(wavDifferent);

        Assert.NotNull(fpHi);
        Assert.NotNull(fpLow);
        Assert.NotNull(fpDiff);

        double simSame = AcousticFingerprintService.Compare(fpHi!, fpLow!);
        double simDiff = AcousticFingerprintService.Compare(fpHi!, fpDiff!);

        Assert.True(simSame >= 78.0, $"Expected same melody across sample rates/volumes >= 78%, got {simSame:F1}%");
        Assert.True(simDiff < 70.0, $"Expected different melodies < 70%, got {simDiff:F1}%");
    }

    [Fact]
    public void VideoCompareService_KeyframeHashComparison_MatchesIdenticalAndRejectsDifferent()
    {
        (ulong, ulong)[] framesA = [(0x0F0F_F0F0_1234_5678UL, 0xAAAA_5555_1111_2222UL), (0x1122_3344_5566_7788UL, 0x99AA_BBCC_DDEE_FF00UL)];
        (ulong, ulong)[] framesSimilar = [(0x0F0F_F0F0_1234_5679UL, 0xAAAA_5555_1111_2223UL), (0x1122_3344_5566_7789UL, 0x99AA_BBCC_DDEE_FF01UL)];
        (ulong, ulong)[] framesOpposite = [(~0x0F0F_F0F0_1234_5678UL, ~0xAAAA_5555_1111_2222UL), (~0x1122_3344_5566_7788UL, ~0x99AA_BBCC_DDEE_FF00UL)];

        double simHigh = VideoCompareService.CompareKeyframeHashes(framesA, framesSimilar);
        double simLow = VideoCompareService.CompareKeyframeHashes(framesA, framesOpposite);

        Assert.True(simHigh > 95.0, $"Expected similar keyframes > 95%, got {simHigh:F1}%");
        Assert.True(simLow < 5.0, $"Expected opposite keyframes < 5%, got {simLow:F1}%");
    }

    private static void CreatePatternImage(string path, uint width, uint height, int patternType)
    {
        using var img = new MagickImage(MagickColors.Black, width, height);
        using var pixels = img.GetPixels();

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                byte r, g, b;
                if (patternType == 1)
                {
                    // Distinct asymmetric landscape-like gradient + bright sun + dark foreground block
                    double nx = (double)x / width;
                    double ny = (double)y / height;
                    bool inSun = ((nx - 0.25) * (nx - 0.25) + (ny - 0.25) * (ny - 0.25)) < 0.015;
                    bool inMountain = ny > (0.55 + 0.2 * Math.Sin(nx * 5.0));
                    if (inSun) { r = 250; g = 240; b = 120; }
                    else if (inMountain) { r = 30; g = 45; b = 35; }
                    else { r = (byte)(80 + nx * 120); g = (byte)(120 + ny * 80); b = (byte)(220 - ny * 100); }
                }
                else
                {
                    // Completely different high-contrast vertical stripes + right-side dark box
                    bool stripe = ((x / 20) % 2) == 0;
                    bool box = x > width * 0.55 && y < height * 0.6;
                    if (box) { r = 15; g = 15; b = 15; }
                    else if (stripe) { r = 240; g = 60; b = 60; }
                    else { r = 20; g = 220; b = 200; }
                }

                pixels.SetPixel(x, y, [r, g, b]);
            }
        }

        img.Write(path);
    }

    private static void CreateSyntheticWav(string path, int sampleRate, double durationSeconds, float volume, int melodyVariant)
    {
        int totalSamples = (int)(sampleRate * durationSeconds);
        using var fs = File.Create(path);
        using var bw = new BinaryWriter(fs);

        int dataBytes = totalSamples * 2; // 16-bit mono PCM
        bw.Write("RIFF"u8);
        bw.Write(36 + dataBytes);
        bw.Write("WAVE"u8);
        bw.Write("fmt "u8);
        bw.Write(16);
        bw.Write((short)1); // PCM
        bw.Write((short)1); // Mono
        bw.Write(sampleRate);
        bw.Write(sampleRate * 2);
        bw.Write((short)2);
        bw.Write((short)16);
        bw.Write("data"u8);
        bw.Write(dataBytes);

        double[] notes = melodyVariant == 1
            ? [440.0, 554.37, 659.25, 880.0, 783.99, 659.25, 587.33, 493.88]
            : [1200.0, 350.0, 1650.0, 420.0, 2100.0, 510.0, 950.0, 1800.0];

        for (int i = 0; i < totalSamples; i++)
        {
            double t = (double)i / sampleRate;
            int noteIdx = (int)(t * 2.0) % notes.Length;
            double freq = notes[noteIdx];
            double env = 0.5 + 0.5 * Math.Sin(2.0 * Math.PI * 3.0 * t);
            double sample = volume * env * (0.65 * Math.Sin(2.0 * Math.PI * freq * t) +
                                            0.35 * Math.Sin(2.0 * Math.PI * (freq * 1.5) * t));
            short pcm = (short)Math.Clamp(sample * 32767.0, short.MinValue, short.MaxValue);
            bw.Write(pcm);
        }
    }
}
