using CommunityToolkit.Mvvm.ComponentModel;
using DuplicateSlayer.Core.Enums;

namespace DuplicateSlayer.Core.Models;

/// <summary>
/// Defines a rule for automatically selecting or preserving files within duplicate groups.
/// </summary>
public partial class SelectionRule : ObservableObject
{
    /// <summary>
    /// Backing field for <see cref="Id"/>.
    /// </summary>
    [ObservableProperty]
    private Guid _id = Guid.NewGuid();

    /// <summary>
    /// Backing field for <see cref="Name"/>.
    /// </summary>
    [ObservableProperty]
    private string _name = string.Empty;

    /// <summary>
    /// Backing field for <see cref="Description"/>.
    /// </summary>
    [ObservableProperty]
    private string _description = string.Empty;

    /// <summary>
    /// Backing field for <see cref="Priority"/>. Higher values indicate higher precedence.
    /// </summary>
    [ObservableProperty]
    private int _priority;

    /// <summary>
    /// Backing field for <see cref="RuleType"/>.
    /// </summary>
    [ObservableProperty]
    private SelectionRuleType _ruleType = SelectionRuleType.KeepNewest;

    /// <summary>
    /// Backing field for <see cref="PathPattern"/>. Regular expression or wildcard pattern for matching file paths.
    /// </summary>
    [ObservableProperty]
    private string? _pathPattern;

    /// <summary>
    /// Backing field for <see cref="NamePattern"/>. Regular expression or wildcard pattern for matching filenames.
    /// </summary>
    [ObservableProperty]
    private string? _namePattern;

    /// <summary>
    /// Backing field for <see cref="IsEnabled"/>.
    /// </summary>
    [ObservableProperty]
    private bool _isEnabled = true;

    /// <summary>
    /// Initializes a new instance of the <see cref="SelectionRule"/> class.
    /// </summary>
    public SelectionRule()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="SelectionRule"/> class with basic configuration.
    /// </summary>
    /// <param name="name">The rule display name.</param>
    /// <param name="description">The rule purpose explanation.</param>
    /// <param name="ruleType">The selection rule strategy.</param>
    /// <param name="priority">The execution precedence level.</param>
    public SelectionRule(string name, string description, SelectionRuleType ruleType, int priority = 0)
    {
        Id = Guid.NewGuid();
        Name = name;
        Description = description;
        RuleType = ruleType;
        Priority = priority;
        IsEnabled = true;
    }
}
