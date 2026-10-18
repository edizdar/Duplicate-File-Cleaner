using System.Diagnostics;
using DuplicateSlayer.Core.Helpers;
using Microsoft.Toolkit.Uwp.Notifications;

namespace DuplicateSlayer.Monitor;

/// <summary>
/// Implements <see cref="INotificationService"/> using Windows native interactive toast notifications
/// via Microsoft.Toolkit.Uwp.Notifications with resilient error fallback.
/// </summary>
public sealed class NotificationService : INotificationService
{
    /// <inheritdoc/>
    public event Action<string, string>? NotificationDispatched;

    /// <inheritdoc/>
    public void ShowDuplicateFoundNotification(string file1, string file2, long size)
    {
        string name1 = Path.GetFileName(file1);
        string name2 = Path.GetFileName(file2);
        string formattedSize = ByteSizeFormatter.Format(size);

        string title = "Duplicate File Detected";
        string message = $"'{name1}' matches existing '{name2}' ({formattedSize}).";

        NotificationDispatched?.Invoke(title, message);

        try
        {
            new ToastContentBuilder()
                .AddText(title)
                .AddText(message)
                .AddText($"Location: {file1}")
                .Show();
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[NotificationService] Toast notification dispatch failed: {ex.Message}");
        }
    }

    /// <inheritdoc/>
    public void ShowScanCompleteNotification(int duplicatesFound, long spaceSaveable)
    {
        string formattedSpace = ByteSizeFormatter.Format(spaceSaveable);
        string title = "DuplicateSlayer Scan Complete";
        string message = duplicatesFound > 0
            ? $"Found {duplicatesFound:N0} duplicate files. Reclaimable space: {formattedSpace}."
            : "Scan completed: No duplicates found. Your storage is clean!";

        NotificationDispatched?.Invoke(title, message);

        try
        {
            new ToastContentBuilder()
                .AddText(title)
                .AddText(message)
                .Show();
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[NotificationService] Toast notification dispatch failed: {ex.Message}");
        }
    }
}
