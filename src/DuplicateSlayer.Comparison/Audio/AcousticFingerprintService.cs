using System.Buffers.Binary;
using System.Diagnostics;
using System.Numerics;

namespace DuplicateSlayer.Comparison.Audio;

/// <summary>
/// Represents a format-, bitrate-, and volume-invariant acoustic fingerprint extracted from an audio waveform.
/// </summary>
public sealed record AcousticFingerprint(ushort[] SubFingerprints, double DurationSeconds);

/// <summary>
/// Extracts spectral energy delta fingerprints (Haitsma-Kalker style) from audio files,
/// supporting cross-format (FLAC/MP3/WAV/M4A/OGG), cross-bitrate, and untagged audio matching.
/// </summary>
public static class AcousticFingerprintService
{
    private const int TargetSampleRate = 8000;
    private const int MaxDecodeSeconds = 45;
    private const int FrameSize = 512;
    private const int HopSize = 256;
    private const int NumBands = 17; // Yields 16 spectral-delta bits per frame

    private static readonly float[] HannWindow = CreateHannWindow(FrameSize);
    private static readonly int[] BandBinEdges = CreateLogBandEdges(FrameSize, TargetSampleRate, 300.0, 3400.0, NumBands);

    /// <summary>
    /// Locates an available ffmpeg executable on the machine (app dir, tools dir, or PATH).
    /// </summary>
    public static string? FindFfmpegPath()
    {
        string baseDir = AppContext.BaseDirectory;
        string[] candidates =
        [
            Path.Combine(baseDir, "ffmpeg.exe"),
            Path.Combine(baseDir, "tools", "ffmpeg.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DuplicateSlayer", "ffmpeg.exe")
        ];

        foreach (var candidate in candidates)
        {
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        string? pathEnv = Environment.GetEnvironmentVariable("PATH");
        if (!string.IsNullOrEmpty(pathEnv))
        {
            foreach (var dir in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
            {
                try
                {
                    string full = Path.Combine(dir.Trim(), "ffmpeg.exe");
                    if (File.Exists(full))
                    {
                        return full;
                    }
                }
                catch
                {
                    // Ignore malformed PATH entries
                }
            }
        }

        return null;
    }

    /// <summary>
    /// Computes an acoustic fingerprint for the given audio file.
    /// Uses built-in PCM decoding for WAV files and FFmpeg (when available) for MP3/FLAC/M4A/OGG/etc.
    /// </summary>
    public static AcousticFingerprint? ComputeFingerprint(string filePath, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
        {
            return null;
        }

        float[]? monoSamples = null;
        string ext = Path.GetExtension(filePath);

        if (ext.Equals(".wav", StringComparison.OrdinalIgnoreCase))
        {
            monoSamples = TryReadWavAsMono8k(filePath);
        }

        if (monoSamples == null)
        {
            string? ffmpeg = FindFfmpegPath();
            if (ffmpeg != null)
            {
                monoSamples = TryDecodeWithFfmpeg(ffmpeg, filePath, ct);
            }
        }

        if (monoSamples == null || monoSamples.Length < FrameSize * 4)
        {
            return null;
        }

        return ComputeFromMono8kSamples(monoSamples);
    }

    /// <summary>
    /// Computes an acoustic fingerprint directly from 8 kHz mono normalized PCM samples.
    /// </summary>
    public static AcousticFingerprint? ComputeFromMono8kSamples(float[] samples)
    {
        if (samples == null || samples.Length < FrameSize * 4)
        {
            return null;
        }

        int frameCount = (samples.Length - FrameSize) / HopSize + 1;
        if (frameCount < 4)
        {
            return null;
        }

        var bandEnergies = new double[frameCount][];
        var fftBuffer = new Complex[FrameSize];

        for (int f = 0; f < frameCount; f++)
        {
            int offset = f * HopSize;
            for (int i = 0; i < FrameSize; i++)
            {
                fftBuffer[i] = new Complex(samples[offset + i] * HannWindow[i], 0.0);
            }

            FftInPlace(fftBuffer);

            var energies = new double[NumBands];
            for (int b = 0; b < NumBands; b++)
            {
                int startBin = BandBinEdges[b];
                int endBin = Math.Max(startBin + 1, BandBinEdges[b + 1]);
                double sum = 0.0;
                for (int bin = startBin; bin < endBin && bin < FrameSize / 2; bin++)
                {
                    double mag = fftBuffer[bin].Magnitude;
                    sum += mag * mag;
                }
                energies[b] = Math.Log10(1.0 + sum);
            }
            bandEnergies[f] = energies;
        }

        // Haitsma-Kalker temporal-spectral difference bits
        var subFingerprints = new ushort[frameCount - 1];
        for (int f = 1; f < frameCount; f++)
        {
            ushort hash = 0;
            for (int b = 0; b < NumBands - 1; b++)
            {
                double diff = (bandEnergies[f][b] - bandEnergies[f][b + 1]) -
                              (bandEnergies[f - 1][b] - bandEnergies[f - 1][b + 1]);
                if (diff > 0.0)
                {
                    hash |= (ushort)(1 << b);
                }
            }
            subFingerprints[f - 1] = hash;
        }

        double durationSec = (double)samples.Length / TargetSampleRate;
        return new AcousticFingerprint(subFingerprints, durationSec);
    }

    /// <summary>
    /// Compares two acoustic fingerprints with small time-shift tolerance (handles MP3 encoder padding/trimming).
    /// Returns a similarity percentage from 0.0 to 100.0.
    /// </summary>
    public static double Compare(AcousticFingerprint fpA, AcousticFingerprint fpB)
    {
        var a = fpA.SubFingerprints;
        var b = fpB.SubFingerprints;
        if (a.Length < 4 || b.Length < 4)
        {
            return 0.0;
        }

        // Allow up to ±25 frames (~0.8s) shift to absorb MP3/AAC encoder padding differences
        const int maxLag = 25;
        double bestSim = 0.0;

        for (int lag = -maxLag; lag <= maxLag; lag++)
        {
            int startA = Math.Max(0, lag);
            int startB = Math.Max(0, -lag);
            int overlap = Math.Min(a.Length - startA, b.Length - startB);
            if (overlap < Math.Min(16, Math.Min(a.Length, b.Length) / 2))
            {
                continue;
            }

            int matchingBits = 0;
            int totalBits = overlap * 16;

            for (int i = 0; i < overlap; i++)
            {
                uint xor = (uint)(a[startA + i] ^ b[startB + i]);
                matchingBits += 16 - BitOperations.PopCount(xor);
            }

            double sim = (double)matchingBits / totalBits * 100.0;
            if (sim > bestSim)
            {
                bestSim = sim;
            }
        }

        return bestSim;
    }

    private static float[]? TryReadWavAsMono8k(string filePath)
    {
        try
        {
            using var fs = File.OpenRead(filePath);
            using var br = new BinaryReader(fs);

            if (fs.Length < 44) return null;
            if (new string(br.ReadChars(4)) != "RIFF") return null;
            br.ReadInt32(); // file size
            if (new string(br.ReadChars(4)) != "WAVE") return null;

            short audioFormat = 0;
            short channels = 0;
            int sampleRate = 0;
            short bitsPerSample = 0;
            byte[]? dataBytes = null;

            while (fs.Position + 8 <= fs.Length)
            {
                string chunkId = new(br.ReadChars(4));
                int chunkSize = br.ReadInt32();
                if (chunkSize < 0 || fs.Position + chunkSize > fs.Length) break;

                if (chunkId == "fmt ")
                {
                    audioFormat = br.ReadInt16();
                    channels = br.ReadInt16();
                    sampleRate = br.ReadInt32();
                    br.ReadInt32(); // byteRate
                    br.ReadInt16(); // blockAlign
                    bitsPerSample = br.ReadInt16();
                    if (chunkSize > 16) fs.Seek(chunkSize - 16, SeekOrigin.Current);
                }
                else if (chunkId == "data")
                {
                    int maxBytesToRead = sampleRate > 0 && channels > 0 && bitsPerSample > 0
                        ? Math.Min(chunkSize, sampleRate * channels * (bitsPerSample / 8) * MaxDecodeSeconds)
                        : Math.Min(chunkSize, 16 * 1024 * 1024);
                    dataBytes = br.ReadBytes(maxBytesToRead);
                    break;
                }
                else
                {
                    fs.Seek(chunkSize, SeekOrigin.Current);
                }
            }

            if (dataBytes == null || channels <= 0 || sampleRate <= 0 || bitsPerSample <= 0)
            {
                return null;
            }

            int bytesPerSample = bitsPerSample / 8;
            int frameBytes = bytesPerSample * channels;
            int totalFrames = dataBytes.Length / frameBytes;
            if (totalFrames < 100) return null;

            var mono = new float[totalFrames];
            for (int i = 0; i < totalFrames; i++)
            {
                float sum = 0f;
                int baseIdx = i * frameBytes;
                for (int ch = 0; ch < channels; ch++)
                {
                    int idx = baseIdx + ch * bytesPerSample;
                    float sample = (audioFormat, bitsPerSample) switch
                    {
                        (1, 8) => (dataBytes[idx] - 128) / 128f,
                        (1, 16) => BinaryPrimitives.ReadInt16LittleEndian(dataBytes.AsSpan(idx, 2)) / 32768f,
                        (1, 24) => ((dataBytes[idx] | (dataBytes[idx + 1] << 8) | ((sbyte)dataBytes[idx + 2] << 16))) / 8388608f,
                        (3, 32) => BinaryPrimitives.ReadSingleLittleEndian(dataBytes.AsSpan(idx, 4)),
                        _ => 0f
                    };
                    sum += sample;
                }
                mono[i] = sum / channels;
            }

            return ResampleLinear(mono, sampleRate, TargetSampleRate);
        }
        catch
        {
            return null;
        }
    }

    private static float[]? TryDecodeWithFfmpeg(string ffmpegPath, string filePath, CancellationToken ct)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = ffmpegPath,
                Arguments = $"-v error -i \"{filePath}\" -t {MaxDecodeSeconds} -ac 1 -ar {TargetSampleRate} -f f32le pipe:1",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using var process = Process.Start(psi);
            if (process == null) return null;

            using var ms = new MemoryStream();
            process.StandardOutput.BaseStream.CopyTo(ms);
            if (!process.WaitForExit(15000))
            {
                try { process.Kill(true); } catch { }
                return null;
            }

            ct.ThrowIfCancellationRequested();

            byte[] raw = ms.ToArray();
            int sampleCount = raw.Length / 4;
            if (sampleCount < FrameSize * 4) return null;

            var samples = new float[sampleCount];
            Buffer.BlockCopy(raw, 0, samples, 0, sampleCount * 4);
            return samples;
        }
        catch
        {
            return null;
        }
    }

    private static float[] ResampleLinear(float[] input, int fromRate, int toRate)
    {
        if (fromRate == toRate) return input;
        double ratio = (double)fromRate / toRate;
        int outLen = (int)(input.Length / ratio);
        var output = new float[outLen];

        for (int i = 0; i < outLen; i++)
        {
            double srcPos = i * ratio;
            int idx = (int)srcPos;
            double frac = srcPos - idx;
            float s0 = input[Math.Min(idx, input.Length - 1)];
            float s1 = input[Math.Min(idx + 1, input.Length - 1)];
            output[i] = (float)(s0 + (s1 - s0) * frac);
        }

        return output;
    }

    private static float[] CreateHannWindow(int size)
    {
        var w = new float[size];
        for (int i = 0; i < size; i++)
        {
            w[i] = (float)(0.5 * (1.0 - Math.Cos(2.0 * Math.PI * i / (size - 1))));
        }
        return w;
    }

    private static int[] CreateLogBandEdges(int fftSize, int sampleRate, double minHz, double maxHz, int bands)
    {
        var edges = new int[bands + 1];
        double logMin = Math.Log10(minHz);
        double logMax = Math.Log10(maxHz);
        for (int i = 0; i <= bands; i++)
        {
            double hz = Math.Pow(10.0, logMin + (logMax - logMin) * i / bands);
            edges[i] = Math.Clamp((int)Math.Round(hz * fftSize / sampleRate), 1, fftSize / 2 - 1);
        }
        return edges;
    }

    private static void FftInPlace(Complex[] buffer)
    {
        int n = buffer.Length;
        int bits = BitOperations.Log2((uint)n);

        for (int i = 0; i < n; i++)
        {
            int j = ReverseBits(i, bits);
            if (j > i)
            {
                (buffer[i], buffer[j]) = (buffer[j], buffer[i]);
            }
        }

        for (int len = 2; len <= n; len <<= 1)
        {
            double angle = -2.0 * Math.PI / len;
            var wLen = new Complex(Math.Cos(angle), Math.Sin(angle));

            for (int i = 0; i < n; i += len)
            {
                var w = Complex.One;
                int half = len >> 1;
                for (int j = 0; j < half; j++)
                {
                    var u = buffer[i + j];
                    var v = buffer[i + j + half] * w;
                    buffer[i + j] = u + v;
                    buffer[i + j + half] = u - v;
                    w *= wLen;
                }
            }
        }
    }

    private static int ReverseBits(int value, int bitCount)
    {
        int result = 0;
        for (int i = 0; i < bitCount; i++)
        {
            result = (result << 1) | (value & 1);
            value >>= 1;
        }
        return result;
    }
}
