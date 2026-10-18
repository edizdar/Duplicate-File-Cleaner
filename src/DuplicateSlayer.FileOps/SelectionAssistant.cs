using System.Text.RegularExpressions;
using DuplicateSlayer.Core.Enums;
using DuplicateSlayer.Core.Interfaces;
using DuplicateSlayer.Core.Models;

namespace DuplicateSlayer.FileOps;

/// <summary>
/// Implements <see cref="ISelectionAssistant"/> to automate file selection within duplicate groups
/// based on configurable rules such as timestamp, size, media resolution, bitrate, or path patterns.
/// </summary>
public sealed class SelectionAssistant : ISelectionAssistant
{
    /// <inheritdoc/>
    public void ApplyRules(IEnumerable<DuplicateGroup> groups, IEnumerable<SelectionRule> rules)
    {
        ArgumentNullException.ThrowIfNull(groups);
        ArgumentNullException.ThrowIfNull(rules);

        var activeRules = rules
            .Where(static r => r.IsEnabled)
            .OrderByDescending(static r => r.Priority)
            .ToList();

        if (activeRules.Count == 0)
        {
            return;
        }

        foreach (var group in groups)
        {
            if (group.Files.Count <= 1)
            {
                continue;
            }

            ScannedFile? bestFile = DetermineBestFile(group.Files, activeRules);

            if (bestFile != null)
            {
                SelectAllExceptBest(group, bestFile);
            }
        }
    }

    /// <summary>
    /// Selects all files in the group for action except the designated best file, which is kept as representative.
    /// </summary>
    /// <param name="group">The duplicate group to update.</param>
    /// <param name="bestFile">The file to preserve (unselected).</param>
    public void SelectAllExceptBest(DuplicateGroup group, ScannedFile bestFile)
    {
        ArgumentNullException.ThrowIfNull(group);
        ArgumentNullException.ThrowIfNull(bestFile);

        group.Representative = bestFile;

        foreach (var file in group.Files)
        {
            if (ReferenceEquals(file, bestFile) || file.Id == bestFile.Id)
            {
                file.IsSelected = false;
            }
            else
            {
                file.IsSelected = true;
            }
        }

        group.NotifyCalculatedProperties();
    }

    /// <inheritdoc/>
    public IEnumerable<SelectionRule> GetDefaultRules()
    {
        return
        [
            new SelectionRule(
                name: "Keep Newest File",
                description: "Preserve the duplicate with the most recent modification timestamp.",
                ruleType: SelectionRuleType.KeepNewest,
                priority: 100)
            {
                IsEnabled = true
            },
            new SelectionRule(
                name: "Keep Oldest File",
                description: "Preserve the original duplicate with the oldest creation/modification timestamp.",
                ruleType: SelectionRuleType.KeepOldest,
                priority: 90)
            {
                IsEnabled = false
            },
            new SelectionRule(
                name: "Keep Highest Resolution",
                description: "Preserve the image or video with the highest visual pixel count.",
                ruleType: SelectionRuleType.KeepHighestResolution,
                priority: 80)
            {
                IsEnabled = false
            },
            new SelectionRule(
                name: "Keep Highest Audio Bitrate",
                description: "Preserve the media track with the highest acoustic fidelity bitrate.",
                ruleType: SelectionRuleType.KeepHighestBitrate,
                priority: 70)
            {
                IsEnabled = false
            },
            new SelectionRule(
                name: "Keep Largest File",
                description: "Preserve the file with the largest byte size.",
                ruleType: SelectionRuleType.KeepLargest,
                priority: 60)
            {
                IsEnabled = false
            },
            new SelectionRule(
                name: "Keep Smallest File",
                description: "Preserve the file with the smallest byte size.",
                ruleType: SelectionRuleType.KeepSmallest,
                priority: 50)
            {
                IsEnabled = false
            },
            new SelectionRule(
                name: "Keep Preferred Path",
                description: "Preserve files whose paths match a preferred directory or glob pattern.",
                ruleType: SelectionRuleType.KeepByPath,
                priority: 40)
            {
                IsEnabled = false,
                PathPattern = "*/Master/*"
            },
            new SelectionRule(
                name: "Keep Clean Filename",
                description: "Preserve files with shorter filenames without copy suffixes.",
                ruleType: SelectionRuleType.KeepByName,
                priority: 30)
            {
                IsEnabled = false
            }
        ];
    }

    private static ScannedFile? DetermineBestFile(IEnumerable<ScannedFile> files, List<SelectionRule> sortedRules)
    {
        List<ScannedFile> candidates = files.ToList();
        if (candidates.Count <= 1)
        {
            return candidates.FirstOrDefault();
        }

        foreach (var rule in sortedRules)
        {
            candidates = FilterBestByRule(candidates, rule);
            if (candidates.Count == 1)
            {
                return candidates[0];
            }
        }

        return candidates.FirstOrDefault();
    }

    private static List<ScannedFile> FilterBestByRule(List<ScannedFile> candidates, SelectionRule rule)
    {
        if (candidates.Count <= 1)
        {
            return candidates;
        }

        switch (rule.RuleType)
        {
            case SelectionRuleType.KeepNewest:
            {
                DateTime maxDate = candidates.Max(static f => f.ModifiedDate > f.CreatedDate ? f.ModifiedDate : f.CreatedDate);
                var matches = candidates.Where(f => (f.ModifiedDate > f.CreatedDate ? f.ModifiedDate : f.CreatedDate) == maxDate).ToList();
                return matches.Count > 0 ? matches : candidates;
            }

            case SelectionRuleType.KeepOldest:
            {
                DateTime minDate = candidates.Min(static f => f.CreatedDate != default ? f.CreatedDate : f.ModifiedDate);
                var matches = candidates.Where(f => (f.CreatedDate != default ? f.CreatedDate : f.ModifiedDate) == minDate).ToList();
                return matches.Count > 0 ? matches : candidates;
            }

            case SelectionRuleType.KeepLargest:
            {
                long maxSize = candidates.Max(static f => f.FileSize);
                var matches = candidates.Where(f => f.FileSize == maxSize).ToList();
                return matches.Count > 0 ? matches : candidates;
            }

            case SelectionRuleType.KeepSmallest:
            {
                long minSize = candidates.Min(static f => f.FileSize);
                var matches = candidates.Where(f => f.FileSize == minSize).ToList();
                return matches.Count > 0 ? matches : candidates;
            }

            case SelectionRuleType.KeepHighestResolution:
            {
                var withResolution = candidates
                    .Where(static f => f.ImageWidth.HasValue && f.ImageHeight.HasValue)
                    .ToList();

                if (withResolution.Count > 0)
                {
                    long maxPixels = withResolution.Max(static f => (long)f.ImageWidth!.Value * f.ImageHeight!.Value);
                    var matches = withResolution.Where(f => (long)f.ImageWidth!.Value * f.ImageHeight!.Value == maxPixels).ToList();
                    return matches.Count > 0 ? matches : candidates;
                }
                return candidates;
            }

            case SelectionRuleType.KeepHighestBitrate:
            {
                var withBitrate = candidates
                    .Where(static f => f.AudioBitrate.HasValue && f.AudioBitrate.Value > 0)
                    .ToList();

                if (withBitrate.Count > 0)
                {
                    int maxBitrate = withBitrate.Max(static f => f.AudioBitrate!.Value);
                    var matches = withBitrate.Where(f => f.AudioBitrate!.Value == maxBitrate).ToList();
                    return matches.Count > 0 ? matches : candidates;
                }
                return candidates;
            }

            case SelectionRuleType.KeepByPath:
            {
                if (string.IsNullOrWhiteSpace(rule.PathPattern))
                {
                    return candidates;
                }

                Regex regex = CreateRegexFromPattern(rule.PathPattern);
                var matches = candidates.Where(f => regex.IsMatch(f.FullPath)).ToList();
                return matches.Count > 0 ? matches : candidates;
            }

            case SelectionRuleType.KeepByName:
            {
                if (!string.IsNullOrWhiteSpace(rule.NamePattern))
                {
                    Regex regex = CreateRegexFromPattern(rule.NamePattern);
                    var matches = candidates.Where(f => regex.IsMatch(f.FileName)).ToList();
                    if (matches.Count > 0)
                    {
                        return matches;
                    }
                }

                // Default heuristic: prefer filenames without copy tags and shortest length
                int minLen = candidates.Min(static f => f.FileName.Length);
                var shortest = candidates.Where(f => f.FileName.Length == minLen).ToList();
                return shortest.Count > 0 ? shortest : candidates;
            }

            default:
                return candidates;
        }
    }

    private static Regex CreateRegexFromPattern(string pattern)
    {
        // If the pattern already looks like a valid regular expression, compile directly
        if (pattern.StartsWith('^') || pattern.EndsWith('$'))
        {
            try
            {
                return new Regex(pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            }
            catch
            {
                // Fall back to wildcard
            }
        }

        // Convert standard glob wildcards (*, ?) into regex syntax
        string escaped = Regex.Escape(pattern)
            .Replace(@"\*", ".*")
            .Replace(@"\?", ".");

        return new Regex(escaped, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }
}
