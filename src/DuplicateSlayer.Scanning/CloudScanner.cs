using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using DuplicateSlayer.Core.Interfaces;
using DuplicateSlayer.Core.Models;
using Microsoft.Win32;

namespace DuplicateSlayer.Scanning;

/// <summary>
/// Detects local synchronization folders for prominent cloud storage providers (OneDrive, Google Drive, Dropbox, iCloud, Box)
/// and delegates file discovery to the underlying <see cref="IFileScanner"/>.
/// </summary>
public class CloudScanner : ICloudScanner
{
    private readonly IFileScanner _fileScanner;

    /// <summary>
    /// Initializes a new instance of the <see cref="CloudScanner"/> class.
    /// </summary>
    /// <param name="fileScanner">Optional custom file scanner instance. If null, a default <see cref="FileScanner"/> is created.</param>
    public CloudScanner(IFileScanner? fileScanner = null)
    {
        _fileScanner = fileScanner ?? new FileScanner();
    }

    /// <summary>
    /// Detects locally synchronized cloud storage folders across common environment variables, user directories, and registry settings.
    /// </summary>
    /// <returns>A list of tuples containing the provider name and the verified local directory path.</returns>
    public List<(string Provider, string Path)> DetectCloudFolders()
    {
        var discovered = new List<(string Provider, string Path)>();
        var seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void AddIfValid(string provider, string? path)
        {
            if (string.IsNullOrWhiteSpace(path)) return;

            try
            {
                string fullPath = Path.GetFullPath(path);
                if (Directory.Exists(fullPath) && seenPaths.Add(fullPath))
                {
                    discovered.Add((provider, fullPath));
                }
            }
            catch
            {
                // Ignore invalid path formats
            }
        }

        string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

        // -------------------------------------------------------------
        // 1. Microsoft OneDrive Detection
        // -------------------------------------------------------------
        AddIfValid("OneDrive", Environment.GetEnvironmentVariable("OneDrive"));
        AddIfValid("OneDrive (Consumer)", Environment.GetEnvironmentVariable("OneDriveConsumer"));
        AddIfValid("OneDrive (Commercial)", Environment.GetEnvironmentVariable("OneDriveCommercial"));

        if (!string.IsNullOrEmpty(userProfile))
        {
            AddIfValid("OneDrive", Path.Combine(userProfile, "OneDrive"));
        }

        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            DetectOneDriveFromRegistry(AddIfValid);
        }

        // -------------------------------------------------------------
        // 2. Google Drive Detection
        // -------------------------------------------------------------
        if (!string.IsNullOrEmpty(userProfile))
        {
            AddIfValid("Google Drive", Path.Combine(userProfile, "Google Drive"));
            AddIfValid("Google Drive", Path.Combine(userProfile, "GoogleDrive"));
        }

        // Google Drive for Desktop commonly maps a virtual drive or volume
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            DetectGoogleDriveDrives(AddIfValid);
        }

        // -------------------------------------------------------------
        // 3. Dropbox Detection
        // -------------------------------------------------------------
        if (!string.IsNullOrEmpty(userProfile))
        {
            AddIfValid("Dropbox", Path.Combine(userProfile, "Dropbox"));
        }

        DetectDropboxFromHostDb(localAppData, appData, AddIfValid);
        DetectDropboxFromInfoJson(localAppData, appData, AddIfValid);

        // -------------------------------------------------------------
        // 4. Other Cloud Providers (iCloud, Box, Nextcloud)
        // -------------------------------------------------------------
        if (!string.IsNullOrEmpty(userProfile))
        {
            AddIfValid("iCloud Drive", Path.Combine(userProfile, "iCloudDrive"));
            AddIfValid("Box", Path.Combine(userProfile, "Box"));
            AddIfValid("Box Sync", Path.Combine(userProfile, "Box Sync"));
            AddIfValid("Nextcloud", Path.Combine(userProfile, "Nextcloud"));
            AddIfValid("ownCloud", Path.Combine(userProfile, "ownCloud"));
        }

        return discovered;
    }

    /// <inheritdoc/>
    IReadOnlyList<(string Provider, string Path)> ICloudScanner.DetectCloudFolders()
    {
        return DetectCloudFolders();
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<ScannedFile>> ScanCloudFolderAsync(
        string provider,
        string path,
        ScanProfile? baseProfile = null,
        IProgress<ScanProgress>? progress = null,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path))
        {
            return [];
        }

        ScanProfile profile = baseProfile?.Clone() ?? ScanProfile.CreateDefault();
        profile.Name = $"{provider} Cloud Scan";
        profile.SearchPaths = [path];

        progress?.Report(new ScanProgress(
            CurrentFile: path,
            CurrentPhase: $"Starting cloud scan for {provider}",
            PercentComplete: 0.0));

        return await _fileScanner.ScanAsync(profile, progress, ct).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<ScannedFile>> ScanAllDetectedCloudFoldersAsync(
        ScanProfile? baseProfile = null,
        IProgress<ScanProgress>? progress = null,
        CancellationToken ct = default)
    {
        var folders = DetectCloudFolders();
        if (folders.Count == 0)
        {
            return [];
        }

        ScanProfile profile = baseProfile?.Clone() ?? ScanProfile.CreateDefault();
        profile.Name = "All Cloud Storage Scan";
        profile.SearchPaths = folders.Select(static f => f.Path).Distinct().ToList();

        progress?.Report(new ScanProgress(
            CurrentFile: string.Empty,
            CurrentPhase: $"Scanning {folders.Count} detected cloud folders",
            PercentComplete: 0.0));

        return await _fileScanner.ScanAsync(profile, progress, ct).ConfigureAwait(false);
    }

    private static void DetectOneDriveFromRegistry(Action<string, string?> addAction)
    {
        if (!OperatingSystem.IsWindows())
            return;

        try
        {
            using var baseKey = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\OneDrive\Accounts");
            if (baseKey == null) return;

            foreach (var subKeyName in baseKey.GetSubKeyNames())
            {
                using var accountKey = baseKey.OpenSubKey(subKeyName);
                if (accountKey?.GetValue("UserFolder") is string folder && !string.IsNullOrWhiteSpace(folder))
                {
                    string provider = subKeyName.Contains("Business", StringComparison.OrdinalIgnoreCase)
                        ? "OneDrive (Business)"
                        : "OneDrive";
                    addAction(provider, folder);
                }
            }
        }
        catch
        {
            // Ignore registry permission limitations
        }
    }

    private static void DetectGoogleDriveDrives(Action<string, string?> addAction)
    {
        try
        {
            foreach (var drive in DriveInfo.GetDrives())
            {
                if (drive.IsReady && drive.DriveType is DriveType.Network or DriveType.Fixed or DriveType.Removable)
                {
                    if (drive.VolumeLabel.Contains("Google", StringComparison.OrdinalIgnoreCase))
                    {
                        string myDrive = Path.Combine(drive.RootDirectory.FullName, "My Drive");
                        if (Directory.Exists(myDrive))
                        {
                            addAction("Google Drive", myDrive);
                        }
                        else
                        {
                            addAction("Google Drive", drive.RootDirectory.FullName);
                        }
                    }
                }
            }
        }
        catch
        {
            // Ignore drive enumeration errors
        }
    }

    private static void DetectDropboxFromHostDb(string localAppData, string appData, Action<string, string?> addAction)
    {
        string[] candidateHostDbPaths =
        [
            Path.Combine(localAppData, "Dropbox", "host.db"),
            Path.Combine(appData, "Dropbox", "host.db")
        ];

        foreach (var hostDb in candidateHostDbPaths)
        {
            if (File.Exists(hostDb))
            {
                try
                {
                    var lines = File.ReadAllLines(hostDb);
                    if (lines.Length >= 2)
                    {
                        // Second line contains base64 encoded path to Dropbox folder
                        byte[] pathBytes = Convert.FromBase64String(lines[1]);
                        string dropboxPath = Encoding.UTF8.GetString(pathBytes);
                        addAction("Dropbox", dropboxPath);
                        break;
                    }
                }
                catch
                {
                    // Ignore decoding failures
                }
            }
        }
    }

    private static void DetectDropboxFromInfoJson(string localAppData, string appData, Action<string, string?> addAction)
    {
        string[] candidateJsonPaths =
        [
            Path.Combine(localAppData, "Dropbox", "info.json"),
            Path.Combine(appData, "Dropbox", "info.json")
        ];

        foreach (var infoJson in candidateJsonPaths)
        {
            if (File.Exists(infoJson))
            {
                try
                {
                    string json = File.ReadAllText(infoJson);
                    using var doc = JsonDocument.Parse(json);
                    var root = doc.RootElement;

                    if (root.TryGetProperty("personal", out var personal) &&
                        personal.TryGetProperty("path", out var personalPath))
                    {
                        addAction("Dropbox (Personal)", personalPath.GetString());
                    }

                    if (root.TryGetProperty("business", out var business) &&
                        business.TryGetProperty("path", out var businessPath))
                    {
                        addAction("Dropbox (Business)", businessPath.GetString());
                    }
                }
                catch
                {
                    // Ignore JSON parse errors
                }
            }
        }
    }
}
