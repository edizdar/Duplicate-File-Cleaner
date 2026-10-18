using System.Collections.ObjectModel;
using System.Collections.Specialized;
using CommunityToolkit.Mvvm.ComponentModel;
using DuplicateSlayer.Core.Enums;
using DuplicateSlayer.Core.Helpers;

namespace DuplicateSlayer.Core.Models;

/// <summary>
/// Represents a cluster of detected duplicate or similar files.
/// </summary>
public partial class DuplicateGroup : ObservableObject
{
    /// <summary>
    /// Backing field for <see cref="Id"/>.
    /// </summary>
    [ObservableProperty]
    private Guid _id = Guid.NewGuid();

    /// <summary>
    /// Backing field for <see cref="ComparisonMethod"/>.
    /// </summary>
    [ObservableProperty]
    private ComparisonMethod _comparisonMethod = ComparisonMethod.Content;

    /// <summary>
    /// Backing field for <see cref="SimilarityScore"/>.
    /// </summary>
    [ObservableProperty]
    private double _similarityScore = 100.0;

    /// <summary>
    /// Backing field for <see cref="Representative"/>.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SpaceSaveable))]
    [NotifyPropertyChangedFor(nameof(FormattedSpaceSaveable))]
    private ScannedFile? _representative;

    private ObservableCollection<ScannedFile> _files;

    /// <summary>
    /// Gets the collection of candidate duplicate files belonging to this group.
    /// </summary>
    public ObservableCollection<ScannedFile> Files
    {
        get => _files;
        set
        {
            if (_files != null)
            {
                _files.CollectionChanged -= OnFilesCollectionChanged;
            }

            _files = value;

            if (_files != null)
            {
                _files.CollectionChanged += OnFilesCollectionChanged;
            }

            OnPropertyChanged();
            NotifyCalculatedProperties();
        }
    }

    /// <summary>
    /// Gets the total size in bytes of all files in this group.
    /// </summary>
    public long GroupSize => Files.Sum(static f => f.FileSize);

    /// <summary>
    /// Gets the total number of files in this group.
    /// </summary>
    public int FileCount => Files.Count;

    /// <summary>
    /// Gets the disk space in bytes that would be reclaimed if only the representative file is kept.
    /// </summary>
    public long SpaceSaveable
    {
        get
        {
            if (Files.Count <= 1)
            {
                return 0;
            }

            long preservedSize = Representative?.FileSize ?? Files[0].FileSize;
            long saveable = GroupSize - preservedSize;
            return saveable > 0 ? saveable : 0;
        }
    }

    /// <summary>
    /// Gets a human-readable representation of total group size.
    /// </summary>
    public string FormattedGroupSize => ByteSizeFormatter.Format(GroupSize);

    /// <summary>
    /// Gets a human-readable representation of recoverable disk space.
    /// </summary>
    public string FormattedSpaceSaveable => ByteSizeFormatter.Format(SpaceSaveable);

    /// <summary>
    /// Initializes a new instance of the <see cref="DuplicateGroup"/> class.
    /// </summary>
    public DuplicateGroup()
    {
        _files = [];
        _files.CollectionChanged += OnFilesCollectionChanged;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="DuplicateGroup"/> class with an initial file collection.
    /// </summary>
    /// <param name="files">The initial collection of duplicate files.</param>
    /// <param name="method">The comparison method that identified the group.</param>
    /// <param name="similarityScore">The similarity confidence score (0-100).</param>
    public DuplicateGroup(IEnumerable<ScannedFile> files, ComparisonMethod method = ComparisonMethod.Content, double similarityScore = 100.0)
    {
        _comparisonMethod = method;
        _similarityScore = similarityScore;
        _files = new ObservableCollection<ScannedFile>(files);
        _files.CollectionChanged += OnFilesCollectionChanged;

        foreach (var file in _files)
        {
            file.GroupId = Id;
        }

        if (_files.Count > 0)
        {
            Representative = _files[0];
        }

        NotifyCalculatedProperties();
    }

    /// <summary>
    /// Adds a file to this duplicate group and binds its GroupId.
    /// </summary>
    /// <param name="file">The scanned file to add.</param>
    public void AddFile(ScannedFile file)
    {
        file.GroupId = Id;
        Files.Add(file);
        if (Representative is null)
        {
            Representative = file;
        }
    }

    /// <summary>
    /// Removes a file from this duplicate group and clears its GroupId.
    /// </summary>
    /// <param name="file">The scanned file to remove.</param>
    /// <returns>True if the file was removed; otherwise, false.</returns>
    public bool RemoveFile(ScannedFile file)
    {
        bool removed = Files.Remove(file);
        if (removed)
        {
            file.GroupId = null;
            if (Representative == file)
            {
                Representative = Files.FirstOrDefault();
            }
        }
        return removed;
    }

    /// <summary>
    /// Raises change notifications for all computed properties derived from the file list.
    /// </summary>
    public void NotifyCalculatedProperties()
    {
        OnPropertyChanged(nameof(GroupSize));
        OnPropertyChanged(nameof(FileCount));
        OnPropertyChanged(nameof(SpaceSaveable));
        OnPropertyChanged(nameof(FormattedGroupSize));
        OnPropertyChanged(nameof(FormattedSpaceSaveable));
    }

    private void OnFilesCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.NewItems != null)
        {
            foreach (ScannedFile file in e.NewItems)
            {
                file.GroupId = Id;
            }
        }

        if (e.OldItems != null)
        {
            foreach (ScannedFile file in e.OldItems)
            {
                if (file.GroupId == Id)
                {
                    file.GroupId = null;
                }
            }
        }

        NotifyCalculatedProperties();
    }
}
