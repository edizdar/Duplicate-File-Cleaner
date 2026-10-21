using System.Globalization;
using System.IO;
using System.Windows.Data;
using System.Windows.Media;
using DuplicateSlayer.App.Services;
using DuplicateSlayer.Core.Models;

namespace DuplicateSlayer.App.Converters;

/// <summary>
/// Converts a file path or <see cref="ScannedFile"/> into an asynchronous, cached <see cref="ImageSource"/> thumbnail.
/// </summary>
public class FileToThumbnailConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        string? path = value switch
        {
            ScannedFile sf => sf.FullPath,
            string s => s,
            _ => null
        };

        if (string.IsNullOrWhiteSpace(path)) return null;

        int size = 240;
        if (parameter is int pInt) size = pInt;
        else if (parameter is string pStr && int.TryParse(pStr, out int parsed)) size = parsed;

        return ThumbnailService.GetThumbnail(path, size);
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

/// <summary>
/// Returns true if the file is an image or video file.
/// </summary>
public class FileToIsMediaConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        string? path = value switch
        {
            ScannedFile sf => sf.FullPath,
            string s => s,
            _ => null
        };

        return ThumbnailService.IsMediaFile(path);
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

/// <summary>
/// Returns true if the file is a video.
/// </summary>
public class FileToIsVideoConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        string? path = value switch
        {
            ScannedFile sf => sf.FullPath,
            string s => s,
            _ => null
        };

        return ThumbnailService.IsVideoFile(path);
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

/// <summary>
/// Returns true if the file is an image.
/// </summary>
public class FileToIsImageConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        string? path = value switch
        {
            ScannedFile sf => sf.FullPath,
            string s => s,
            _ => null
        };

        return ThumbnailService.IsImageFile(path);
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
