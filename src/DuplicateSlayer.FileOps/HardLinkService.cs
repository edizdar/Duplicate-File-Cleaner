using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace DuplicateSlayer.FileOps;

/// <summary>
/// Provides NTFS hard link manipulation and inspection services using Windows native APIs.
/// </summary>
public sealed class HardLinkService : IHardLinkService
{
    private const uint GenericRead = 0x80000000;
    private const uint FileShareRead = 0x00000001;
    private const uint FileShareWrite = 0x00000002;
    private const uint FileShareDelete = 0x00000004;
    private const uint OpenExisting = 3;
    private const uint FileFlagBackupSemantics = 0x02000000;

    [StructLayout(LayoutKind.Sequential)]
    private struct ByHandleFileInformation
    {
        public uint dwFileAttributes;
        public System.Runtime.InteropServices.ComTypes.FILETIME ftCreationTime;
        public System.Runtime.InteropServices.ComTypes.FILETIME ftLastAccessTime;
        public System.Runtime.InteropServices.ComTypes.FILETIME ftLastWriteTime;
        public uint dwVolumeSerialNumber;
        public uint nFileSizeHigh;
        public uint nFileSizeLow;
        public uint nNumberOfLinks;
        public uint nFileIndexHigh;
        public uint nFileIndexLow;
    }

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode, EntryPoint = "CreateHardLinkW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CreateHardLinkNative(
        string lpFileName,
        string lpExistingFileName,
        IntPtr lpSecurityAttributes);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode, EntryPoint = "CreateFileW")]
    private static extern SafeFileHandle CreateFileNative(
        string lpFileName,
        uint dwDesiredAccess,
        uint dwShareMode,
        IntPtr lpSecurityAttributes,
        uint dwCreationDisposition,
        uint dwFlagsAndAttributes,
        IntPtr hTemplateFile);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetFileInformationByHandle(
        SafeFileHandle hFile,
        out ByHandleFileInformation lpFileInformation);

    /// <inheritdoc/>
    public bool CanCreateHardLink(string sourceFile, string targetFile, out string? reason)
    {
        if (string.IsNullOrWhiteSpace(sourceFile))
        {
            reason = "Source file path is null or empty.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(targetFile))
        {
            reason = "Target file path is null or empty.";
            return false;
        }

        string fullSource;
        string fullTarget;
        try
        {
            fullSource = Path.GetFullPath(sourceFile);
            fullTarget = Path.GetFullPath(targetFile);
        }
        catch (Exception ex)
        {
            reason = $"Invalid path format: {ex.Message}";
            return false;
        }

        if (string.Equals(fullSource, fullTarget, StringComparison.OrdinalIgnoreCase))
        {
            reason = "Source and target paths refer to the exact same file path.";
            return false;
        }

        if (!File.Exists(fullSource))
        {
            reason = $"Source file '{fullSource}' does not exist.";
            return false;
        }

        string? sourceRoot = Path.GetPathRoot(fullSource);
        string? targetRoot = Path.GetPathRoot(fullTarget);

        if (string.IsNullOrEmpty(sourceRoot) || string.IsNullOrEmpty(targetRoot))
        {
            reason = "Could not determine volume root for one or both paths.";
            return false;
        }

        if (!string.Equals(sourceRoot, targetRoot, StringComparison.OrdinalIgnoreCase))
        {
            reason = $"Hard links cannot span different volumes (Source root: '{sourceRoot}', Target root: '{targetRoot}').";
            return false;
        }

        try
        {
            var driveInfo = new DriveInfo(sourceRoot);
            if (!string.Equals(driveInfo.DriveFormat, "NTFS", StringComparison.OrdinalIgnoreCase))
            {
                reason = $"Filesystem '{driveInfo.DriveFormat}' on volume '{sourceRoot}' does not support NTFS hard links.";
                return false;
            }
        }
        catch (Exception ex)
        {
            reason = $"Failed to query drive properties for '{sourceRoot}': {ex.Message}";
            return false;
        }

        reason = null;
        return true;
    }

    /// <inheritdoc/>
    public bool CreateHardLink(string linkPath, string existingFilePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(linkPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(existingFilePath);

        string? dir = Path.GetDirectoryName(linkPath);
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
        {
            Directory.CreateDirectory(dir);
        }

        if (!CreateHardLinkNative(linkPath, existingFilePath, IntPtr.Zero))
        {
            int errorCode = Marshal.GetLastWin32Error();
            throw new Win32Exception(errorCode, $"Failed to create hard link '{linkPath}' -> '{existingFilePath}'. Error {errorCode}.");
        }

        return true;
    }

    /// <inheritdoc/>
    public Task<bool> CreateHardLinkAsync(string linkPath, string existingFilePath, CancellationToken ct = default)
    {
        return Task.Run(() =>
        {
            ct.ThrowIfCancellationRequested();
            return CreateHardLink(linkPath, existingFilePath);
        }, ct);
    }

    /// <inheritdoc/>
    public bool ReplaceWithHardLink(string sourceFile, string targetFile)
    {
        if (!CanCreateHardLink(sourceFile, targetFile, out string? reason))
        {
            throw new InvalidOperationException($"Cannot replace '{targetFile}' with hard link to '{sourceFile}': {reason}");
        }

        string fullSource = Path.GetFullPath(sourceFile);
        string fullTarget = Path.GetFullPath(targetFile);

        string? targetDir = Path.GetDirectoryName(fullTarget);
        if (!string.IsNullOrEmpty(targetDir) && !Directory.Exists(targetDir))
        {
            Directory.CreateDirectory(targetDir);
        }

        if (!File.Exists(fullTarget))
        {
            return CreateHardLink(fullTarget, fullSource);
        }

        // Safe replacement strategy: move target to temp backup, create hard link, delete backup.
        string tempBackup = Path.Combine(
            targetDir ?? string.Empty,
            $".hlink_bak_{Guid.NewGuid():N}_{Path.GetFileName(fullTarget)}");

        File.Move(fullTarget, tempBackup);

        try
        {
            bool success = CreateHardLinkNative(fullTarget, fullSource, IntPtr.Zero);
            if (!success)
            {
                int errorCode = Marshal.GetLastWin32Error();
                throw new Win32Exception(errorCode, $"Native CreateHardLinkW failed with error code {errorCode}.");
            }

            // Successfully linked; delete the temp backup file
            File.Delete(tempBackup);
            return true;
        }
        catch
        {
            // If creation failed and target was removed, restore the original file from temp backup
            if (File.Exists(tempBackup) && !File.Exists(fullTarget))
            {
                try
                {
                    File.Move(tempBackup, fullTarget);
                }
                catch
                {
                    // Preserve original exception
                }
            }
            throw;
        }
    }

    /// <inheritdoc/>
    public Task<bool> ReplaceWithHardLinkAsync(string sourceFile, string targetFile, CancellationToken ct = default)
    {
        return Task.Run(() =>
        {
            ct.ThrowIfCancellationRequested();
            return ReplaceWithHardLink(sourceFile, targetFile);
        }, ct);
    }

    /// <inheritdoc/>
    public int GetHardLinkCount(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

        using SafeFileHandle handle = CreateFileNative(
            filePath,
            GenericRead,
            FileShareRead | FileShareWrite | FileShareDelete,
            IntPtr.Zero,
            OpenExisting,
            FileFlagBackupSemantics,
            IntPtr.Zero);

        if (handle.IsInvalid)
        {
            int errorCode = Marshal.GetLastWin32Error();
            throw new Win32Exception(errorCode, $"Failed to open handle to file '{filePath}'. Error code: {errorCode}.");
        }

        if (!GetFileInformationByHandle(handle, out ByHandleFileInformation info))
        {
            int errorCode = Marshal.GetLastWin32Error();
            throw new Win32Exception(errorCode, $"Failed to retrieve file information for '{filePath}'. Error code: {errorCode}.");
        }

        return (int)info.nNumberOfLinks;
    }

    /// <inheritdoc/>
    public Task<int> GetHardLinkCountAsync(string filePath, CancellationToken ct = default)
    {
        return Task.Run(() =>
        {
            ct.ThrowIfCancellationRequested();
            return GetHardLinkCount(filePath);
        }, ct);
    }
}
