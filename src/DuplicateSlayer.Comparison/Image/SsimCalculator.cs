using ImageMagick;

namespace DuplicateSlayer.Comparison.Image;

/// <summary>
/// Calculates the Structural Similarity Index Measure (SSIM) between images.
/// </summary>
public static class SsimCalculator
{
    private const int StandardSize = 256;
    private const int WindowSize = 16;
    private const double K1 = 0.01;
    private const double K2 = 0.03;
    private const double L = 255.0; // Dynamic range for 8-bit grayscale pixels
    private const double C1 = (K1 * L) * (K1 * L); // 6.5025
    private const double C2 = (K2 * L) * (K2 * L); // 58.5225

    /// <summary>
    /// Calculates the SSIM index between two image files.
    /// </summary>
    /// <param name="imagePath1">The file path to the reference image.</param>
    /// <param name="imagePath2">The file path to the target image.</param>
    /// <returns>A score from 0.0 (completely dissimilar) to 1.0 (identical structure).</returns>
    public static double CalculateSsim(string imagePath1, string imagePath2)
    {
        ArgumentException.ThrowIfNullOrEmpty(imagePath1);
        ArgumentException.ThrowIfNullOrEmpty(imagePath2);

        using var img1 = new MagickImage(imagePath1);
        using var img2 = new MagickImage(imagePath2);

        return CalculateSsim(img1, img2);
    }

    /// <summary>
    /// Calculates the SSIM index between two <see cref="MagickImage"/> instances.
    /// </summary>
    /// <param name="image1">The first image.</param>
    /// <param name="image2">The second image.</param>
    /// <returns>A score from 0.0 to 1.0.</returns>
    public static double CalculateSsim(MagickImage image1, MagickImage image2)
    {
        ArgumentNullException.ThrowIfNull(image1);
        ArgumentNullException.ThrowIfNull(image2);

        byte[] bytes1 = PrepareGrayscaleBuffer(image1);
        byte[] bytes2 = PrepareGrayscaleBuffer(image2);

        return CalculateMeanSsim(bytes1, bytes2, StandardSize, StandardSize, WindowSize);
    }

    private static byte[] PrepareGrayscaleBuffer(MagickImage source)
    {
        using var clone = source.Clone();
        clone.AutoOrient();
        clone.ColorSpace = ColorSpace.Gray;
        clone.Resize(new MagickGeometry(StandardSize, StandardSize) { IgnoreAspectRatio = true });

        var buffer = new byte[StandardSize * StandardSize];
        double scale = 255.0 / Quantum.Max;
        using var pixels = clone.GetPixels();

        for (int y = 0; y < StandardSize; y++)
        {
            for (int x = 0; x < StandardSize; x++)
            {
                var color = pixels.GetPixel(x, y).ToColor();
                // Normalize accurately for both Q8 (Quantum.Max=255) and Q16 (Quantum.Max=65535)
                byte gray = color != null ? (byte)Math.Clamp(Math.Round(color.R * scale), 0, 255) : (byte)0;
                buffer[y * StandardSize + x] = gray;
            }
        }

        return buffer;
    }

    private static double CalculateMeanSsim(byte[] img1, byte[] img2, int width, int height, int windowSize)
    {
        int blocksX = width / windowSize;
        int blocksY = height / windowSize;
        int totalBlocks = blocksX * blocksY;
        int windowPixels = windowSize * windowSize;

        if (totalBlocks == 0)
        {
            return 0.0;
        }

        double totalSsim = 0.0;

        for (int by = 0; by < blocksY; by++)
        {
            int startY = by * windowSize;

            for (int bx = 0; bx < blocksX; bx++)
            {
                int startX = bx * windowSize;

                double sumX = 0.0;
                double sumY = 0.0;

                // Calculate means
                for (int y = 0; y < windowSize; y++)
                {
                    int rowOffset = (startY + y) * width + startX;
                    for (int x = 0; x < windowSize; x++)
                    {
                        sumX += img1[rowOffset + x];
                        sumY += img2[rowOffset + x];
                    }
                }

                double meanX = sumX / windowPixels;
                double meanY = sumY / windowPixels;

                // Calculate variances and covariance
                double varX = 0.0;
                double varY = 0.0;
                double covXY = 0.0;

                for (int y = 0; y < windowSize; y++)
                {
                    int rowOffset = (startY + y) * width + startX;
                    for (int x = 0; x < windowSize; x++)
                    {
                        double diffX = img1[rowOffset + x] - meanX;
                        double diffY = img2[rowOffset + x] - meanY;

                        varX += diffX * diffX;
                        varY += diffY * diffY;
                        covXY += diffX * diffY;
                    }
                }

                varX /= (windowPixels - 1);
                varY /= (windowPixels - 1);
                covXY /= (windowPixels - 1);

                // Standard SSIM formula
                double numerator = (2.0 * meanX * meanY + C1) * (2.0 * covXY + C2);
                double denominator = (meanX * meanX + meanY * meanY + C1) * (varX + varY + C2);

                double blockSsim = denominator != 0.0 ? (numerator / denominator) : 1.0;
                totalSsim += blockSsim;
            }
        }

        double mssim = totalSsim / totalBlocks;
        return Math.Clamp(mssim, 0.0, 1.0);
    }
}
