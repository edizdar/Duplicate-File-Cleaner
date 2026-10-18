using System.Collections.ObjectModel;
using DuplicateSlayer.Core.Enums;
using DuplicateSlayer.Core.Models;
using DuplicateSlayer.FileOps;

namespace DuplicateSlayer.Tests;

public class SelectionAssistantTests
{
    [Fact]
    public void ApplyRules_KeepNewest_SelectsOlderFilesForDeletion()
    {
        var assistant = new SelectionAssistant();

        var olderFile = new ScannedFile
        {
            Id = Guid.NewGuid(),
            FullPath = @"C:\folder\old.txt",
            FileSize = 1000,
            ModifiedDate = DateTime.UtcNow.AddDays(-10)
        };

        var newerFile = new ScannedFile
        {
            Id = Guid.NewGuid(),
            FullPath = @"C:\folder\new.txt",
            FileSize = 1000,
            ModifiedDate = DateTime.UtcNow
        };

        var group = new DuplicateGroup
        {
            Id = Guid.NewGuid(),
            Files = new ObservableCollection<ScannedFile> { olderFile, newerFile }
        };

        var rule = new SelectionRule
        {
            RuleType = SelectionRuleType.KeepNewest,
            IsEnabled = true
        };

        assistant.ApplyRules(new[] { group }, new[] { rule });

        // Newer file should be preserved (Representative / not selected)
        // Older file should be marked for action (IsSelected = true)
        Assert.True(olderFile.IsSelected);
        Assert.False(newerFile.IsSelected);
        Assert.Equal(newerFile, group.Representative);
    }

    [Fact]
    public void ApplyRules_KeepOldest_SelectsNewerFilesForDeletion()
    {
        var assistant = new SelectionAssistant();

        var olderFile = new ScannedFile
        {
            Id = Guid.NewGuid(),
            FullPath = @"C:\folder\old.txt",
            FileSize = 1000,
            ModifiedDate = DateTime.UtcNow.AddDays(-10)
        };

        var newerFile = new ScannedFile
        {
            Id = Guid.NewGuid(),
            FullPath = @"C:\folder\new.txt",
            FileSize = 1000,
            ModifiedDate = DateTime.UtcNow
        };

        var group = new DuplicateGroup
        {
            Id = Guid.NewGuid(),
            Files = new ObservableCollection<ScannedFile> { olderFile, newerFile }
        };

        var rule = new SelectionRule
        {
            RuleType = SelectionRuleType.KeepOldest,
            IsEnabled = true
        };

        assistant.ApplyRules(new[] { group }, new[] { rule });

        Assert.False(olderFile.IsSelected);
        Assert.True(newerFile.IsSelected);
        Assert.Equal(olderFile, group.Representative);
    }
}
