using System.Collections.Concurrent;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DuplicateSlayer.App.Services;

/// <summary>
/// Provides fast, memory-efficient, non-locking thumbnail generation and caching
/// for photos and videos (utilizing Windows Shell APIs and WPF imaging).
/// </summary>
public static class ThumbnailService
{
    private const int MaxCacheEntries = 1000;
    private static readonly ConcurrentDictionary<string, ImageSource?> _cache = new(StringComparer.OrdinalIgnoreCase);

    public static void ClearCache()
    {
        _cache.Clear();
    }

    private static readonly HashSet<string> ImageExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".bmp", ".gif", ".webp", ".ico", ".tiff", ".tif"
    };

    private static readonly HashSet<string> VideoExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".mp4", ".mkv", ".avi", ".mov", ".wmv", ".flv", ".webm", ".m4v", ".3gp", ".ts", ".mpeg", ".mpg"
    };

    public static bool IsImageFile(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return false;
        var ext = Path.GetExtension(path);
        return ImageExtensions.Contains(ext);
    }

    public static bool IsVideoFile(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return false;
        var ext = Path.GetExtension(path);
        return VideoExtensions.Contains(ext);
    }

    public static bool IsMediaFile(string? path)
    {
        return IsImageFile(path) || IsVideoFile(path);
    }

    /// <summary>
    /// Retrieves or generates a cached thumbnail for the specified file.
    /// Returns null if thumbnail generation fails or file is not found.
    /// </summary>
    public static ImageSource? GetThumbnail(string? filePath, int targetSize = 240)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            return null;

        var cacheKey = $"{filePath}_{targetSize}";
        if (_cache.TryGetValue(cacheKey, out var cached))
            return cached;

        try
        {
            ImageSource? thumbnail = null;

            if (IsImageFile(filePath))
            {
                thumbnail = LoadImageThumbnail(filePath, targetSize);
            }

            // If image loader returned null or if it's a video, attempt Windows Shell extraction
            if (thumbnail == null && (IsVideoFile(filePath) || IsImageFile(filePath)))
            {
                thumbnail = LoadShellThumbnail(filePath, targetSize);
            }

            if (thumbnail != null)
            {
                if (_cache.Count >= MaxCacheEntries)
                {
                    _cache.Clear();
                }
                _cache[cacheKey] = thumbnail;
            }

            return thumbnail;
        }
        catch
        {
            return null;
        }
    }

    private static ImageSource? LoadImageThumbnail(string filePath, int targetSize)
    {
        try
        {
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.UriSource = new Uri(filePath, UriKind.Absolute);
            bitmap.DecodePixelWidth = targetSize;
            bitmap.CacheOption = BitmapCacheOption.OnLoad; // Crucial: releases disk lock!
            bitmap.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
            bitmap.EndInit();
            bitmap.Freeze();
            return bitmap;
        }
        catch
        {
            return null;
        }
    }

    private static ImageSource? LoadShellThumbnail(string filePath, int targetSize)
    {
        IntPtr hBitmap = IntPtr.Zero;
        IShellItemImageFactory? factory = null;
        try
        {
            var riid = new Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"); // IShellItemImageFactory
            int hr = SHCreateItemFromParsingName(filePath, IntPtr.Zero, ref riid, out factory);
            if (hr != 0 || factory == null)
                return null;

            var size = new SIZE(targetSize, targetSize);
            hr = factory.GetImage(size, SIIGBF.SIIGBF_BIGGERSIZEOK | SIIGBF.SIIGBF_THUMBNAILONLY, out hBitmap);
            if (hr != 0 && hr != 1) // S_OK or S_FALSE
            {
                // Try fallback with RESIZETOFIT
                hr = factory.GetImage(size, SIIGBF.SIIGBF_RESIZETOFIT, out hBitmap);
            }

            if (hBitmap != IntPtr.Zero)
            {
                var source = Imaging.CreateBitmapSourceFromHBitmap(
                    hBitmap,
                    IntPtr.Zero,
                    Int32Rect.Empty,
                    BitmapSizeOptions.FromEmptyOptions());
                source.Freeze();
                return source;
            }

            return null;
        }
        catch
        {
            return null;
        }
        finally
        {
            if (hBitmap != IntPtr.Zero)
            {
                DeleteObject(hBitmap);
            }
            if (factory != null)
            {
                Marshal.ReleaseComObject(factory);
            }
        }
    }

    #region Win32 Shell API Interop

    [ComImport]
    [Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItemImageFactory
    {
        [PreserveSig]
        int GetImage(
            [In, MarshalAs(UnmanagedType.Struct)] SIZE size,
            [In] SIIGBF flags,
            [Out] out IntPtr phbm);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SIZE
    {
        public int cx;
        public int cy;
        public SIZE(int cx, int cy) { this.cx = cx; this.cy = cy; }
    }

    [Flags]
    private enum SIIGBF
    {
        SIIGBF_RESIZETOFIT = 0x00,
        SIIGBF_BIGGERSIZEOK = 0x01,
        SIIGBF_MEMORYONLY = 0x02,
        SIIGBF_ICONONLY = 0x04,
        SIIGBF_THUMBNAILONLY = 0x08,
        SIIGBF_INCACHEONLY = 0x10
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int SHCreateItemFromParsingName(
        [MarshalAs(UnmanagedType.LPWStr)] string pszPath,
        IntPtr pbc,
        ref Guid riid,
        [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory ppv);

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeleteObject(IntPtr hObject);

    #endregion
}
