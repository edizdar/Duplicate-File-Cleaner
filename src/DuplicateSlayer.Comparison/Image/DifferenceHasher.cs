using System.Numerics;
using ImageMagick;

namespace DuplicateSlayer.Comparison.Image;

/// <summary>
/// Implements Difference Hashing (dHash) for fast visual comparison based on relative pixel gradient changes.
/// </summary>
public static class DifferenceHasher
{
    private const int Width = 9;
    private const int Height = 8;

    /// <summary>
    /// Computes a 64-bit difference hash (dHash) for the image at the given file path.
    /// </summary>
    /// <param name="imagePath">The absolute path to the image file.</param>
    /// <returns>A 64-bit unsigned integer representing the difference hash.</returns>
    public static ulong ComputeHash(string imagePath)
    {
        ArgumentException.ThrowIfNullOrEmpty(imagePath);

        using var image = new MagickImage(imagePath);
        return ComputeHash(image);
    }

    /// <summary>
    /// Computes a 64-bit difference hash (dHash) for the specified <see cref="MagickImage"/>.
    /// </summary>
    /// <param name="image">The MagickImage instance to process.</param>
    /// <returns>A 64-bit unsigned integer representing the difference hash.</returns>
    public static ulong ComputeHash(MagickImage image)
    {
        ArgumentNullException.ThrowIfNull(image);

        using var clone = image.Clone();
        clone.ColorSpace = ColorSpace.Gray;
        clone.Resize(new MagickGeometry(Width, Height) { IgnoreAspectRatio = true });

        var pixelsMatrix = new double[Width, Height];
        using (var pixels = clone.GetPixels())
        {
            for (int y = 0; y < Height; y++)
            {
                for (int x = 0; x < Width; x++)
                {
                    var color = pixels.GetPixel(x, y).ToColor();
                    pixelsMatrix[x, y] = color != null ? color.R : 0.0;
                }
            }
        }

        ulong hash = 0UL;
        int bitIndex = 0;

        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width - 1; x++)
            {
                // Set bit if left pixel is brighter than right pixel
                if (pixelsMatrix[x, y] > pixelsMatrix[x + 1, y])
                {
                    hash |= (1UL << bitIndex);
                }
                bitIndex++;
            }
        }

        return hash;
    }

    /// <summary>
    /// Computes the Hamming distance between two 64-bit difference hashes.
    /// </summary>
    /// <param name="hash1">The first 64-bit hash.</param>
    /// <param name="hash2">The second 64-bit hash.</param>
    /// <returns>An integer between 0 and 64 representing bit differences.</returns>
    public static int HammingDistance(ulong hash1, ulong hash2)
    {
        return BitOperations.PopCount(hash1 ^ hash2);
    }

    /// <summary>
    /// Calculates the visual similarity percentage between two 64-bit difference hashes.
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
