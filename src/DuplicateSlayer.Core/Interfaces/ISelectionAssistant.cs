using DuplicateSlayer.Core.Models;

namespace DuplicateSlayer.Core.Interfaces;

/// <summary>
/// Provides intelligent automated selection and preservation rules for files in duplicate groups.
/// </summary>
public interface ISelectionAssistant
{
    /// <summary>
    /// Applies an ordered sequence of selection rules to mark duplicates for action and designate representative files to keep.
    /// </summary>
    /// <param name="groups">The duplicate groups to evaluate and select files in.</param>
    /// <param name="rules">The rules defining priority and selection criteria.</param>
    void ApplyRules(IEnumerable<DuplicateGroup> groups, IEnumerable<SelectionRule> rules);

    /// <summary>
    /// Retrieves the standard set of default selection rules provided out of the box.
    /// </summary>
    /// <returns>A collection of default <see cref="SelectionRule"/> definitions.</returns>
    IEnumerable<SelectionRule> GetDefaultRules();
}
