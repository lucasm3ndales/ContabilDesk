using CommunityToolkit.Mvvm.Input;
using ContabilDesk.Core.Entities;

namespace ContabilDesk.UI.ViewModels;

public sealed partial class RuleRowViewModel(KeywordRule rule, string accountText, Action<RuleRowViewModel> edit, Func<RuleRowViewModel, Task> toggleActive)
{
    public KeywordRule Rule { get; } = rule;

    public string Keyword => Rule.Keyword;

    public string DirectionText => RuleDirectionOption.Find(Rule.Direction).ShortLabel;

    public string AccountText { get; } = accountText;

    public bool IsActive => Rule.IsActive;

    [RelayCommand]
    private void Edit() => edit(this);

    [RelayCommand]
    private Task ToggleActive() => toggleActive(this);
}
