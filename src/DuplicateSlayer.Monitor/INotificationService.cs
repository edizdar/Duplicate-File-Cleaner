namespace DuplicateSlayer.Monitor;

/// <summary>
/// Provides system notification capabilities informing users about detected duplicates and completed scans.
/// </summary>
public interface INotificationService
{
    /// <summary>
    /// Occurs when a notification is dispatched, providing title and message body for in-app or diagnostic logging.
    /// </summary>
    event Action<string, string>? NotificationDispatched;

    /// <summary>
    /// Displays a notification alerting the user that a new duplicate file has been detected.
    /// </summary>
    /// <param name="file1">The newly created or modified file path.</param>
    /// <param name="file2">The existing matching duplicate file path.</param>
    /// <param name="size">The size in bytes of the duplicate file.</param>
    void ShowDuplicateFoundNotification(string file1, string file2, long size);

    /// <summary>
    /// Displays a notification indicating that an automated or scheduled scan session has finished.
    /// </summary>
    /// <param name="duplicatesFound">The count of duplicate files detected.</param>
    /// <param name="spaceSaveable">The total reclaimable disk space in bytes.</param>
    void ShowScanCompleteNotification(int duplicatesFound, long spaceSaveable);
}
