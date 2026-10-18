using System.Numerics;
using ImageMagick;

namespace DuplicateSlayer.Comparison.Image;

/// <summary>
/// Implements Perceptual Hashing (pHash) for images using Discrete Cosine Transform (DCT) on 32x32 grayscale representations.
/// </summary>
public static class PerceptualHasher
{
    private const int SampleSize = 32;
    private const int DctSize = 8;
    private static readonly double[,] CosineLookup = InitializeCosineLookup();

    private static double[,] InitializeCosineLookup()
    {
        var lookup = new double[DctSize, SampleSize];
        for (int u = 0; u < DctSize; u++)
        {
            for (int x = 0; x < SampleSize; x++)
            {
                lookup[u, x] = Math.Cos((2 * x + 1) * u * Math.PI / (2.0 * SampleSize));
            }
        }
        return lookup;
    }

    /// <summary>
    /// Computes a 64-bit perceptual hash (pHash) for the image at the given file path.
    /// </summary>
    /// <param name="imagePath">The absolute path to the image file.</param>
    /// <returns>A 64-bit unsigned integer representing the perceptual hash.</returns>
    public static ulong ComputeHash(string imagePath)
    {
        ArgumentException.ThrowIfNullOrEmpty(imagePath);

        using var image = new MagickImage(imagePath);
        return ComputeHash(image);
    }

    /// <summary>
    /// Computes a 64-bit perceptual hash (pHash) for the specified <see cref="MagickImage"/>.
    /// </summary>
    /// <param name="image">The MagickImage instance to process.</param>
    /// <returns>A 64-bit unsigned integer representing the perceptual hash.</returns>
    public static ulong ComputeHash(MagickImage image)
    {
        ArgumentNullException.ThrowIfNull(image);

        // Clone to avoid mutating caller's instance
        using var clone = image.Clone();
        clone.ColorSpace = ColorSpace.Gray;
        clone.Resize(new MagickGeometry(SampleSize, SampleSize) { IgnoreAspectRatio = true });

        var matrix = new double[SampleSize, SampleSize];
        using (var pixels = clone.GetPixels())
        {
            for (int y = 0; y < SampleSize; y++)
            {
                for (int x = 0; x < SampleSize; x++)
                {
                    var color = pixels.GetPixel(x, y).ToColor();
                    matrix[x, y] = color != null ? color.R : 0.0;
                }
            }
        }

        // Compute 8x8 DCT coefficients from 32x32 luminance matrix
        var dct = new double[DctSize, DctSize];
        var values = new List<double>(DctSize * DctSize - 1);

        for (int u = 0; u < DctSize; u++)
        {
            double cu = (u == 0) ? (1.0 / Math.Sqrt(2.0)) : 1.0;

            for (int v = 0; v < DctSize; v++)
            {
                double cv = (v == 0) ? (1.0 / Math.Sqrt(2.0)) : 1.0;

                double sum = 0.0;
                for (int x = 0; x < SampleSize; x++)
                {
                    double cosX = CosineLookup[u, x];
                    for (int y = 0; y < SampleSize; y++)
                    {
                        sum += matrix[x, y] * cosX * CosineLookup[v, y];
                    }
                }

                double coeff = (2.0 / SampleSize) * cu * cv * sum;
                dct[u, v] = coeff;

                // Exclude DC component (u == 0 && v == 0) from median calculation
                if (u != 0 || v != 0)
                {
                    values.Add(coeff);
                }
            }
        }

        // Calculate median of AC coefficients
        values.Sort();
        double median = values.Count % 2 == 0
            ? (values[values.Count / 2 - 1] + values[values.Count / 2]) / 2.0
            : values[values.Count / 2];

        // Construct 64-bit hash
        ulong hash = 0UL;
        int bitIndex = 0;

        for (int u = 0; u < DctSize; u++)
        {
            for (int v = 0; v < DctSize; v++)
            {
                if (dct[u, v] > median)
                {
                    hash |= (1UL << bitIndex);
                }
                bitIndex++;
            }
        }

        return hash;
    }

    /// <summary>
    /// Computes the Hamming distance between two 64-bit hashes (number of differing bits).
    /// </summary>
    /// <param name="hash1">The first 64-bit hash.</param>
    /// <param name="hash2">The second 64-bit hash.</param>
    /// <returns>An integer between 0 and 64 representing bit differences.</returns>
    public static int HammingDistance(ulong hash1, ulong hash2)
    {
        return BitOperations.PopCount(hash1 ^ hash2);
    }

    /// <summary>
    /// Calculates the perceptual similarity percentage between two 64-bit hashes.
    /// </summary>
    /// <param name="hash1">The first hash.</param>
    /// <param name="hash2">The second hash.</param>
    /// <returns>A percentage value between 0.0% and 100.0%.</returns>
    public static double Similarity(ulong hash1, ulong hash2)
    {
        int distance = HammingDistance(hash1, hash2);
        return Math.Max(0.0, (1.0 - (double)distance / 64.0) * 100.0);
    }
}
