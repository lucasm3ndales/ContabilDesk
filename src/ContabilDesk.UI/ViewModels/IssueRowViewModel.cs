using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ContabilDesk.Core.Entities;
using ContabilDesk.UI.Controls;

namespace ContabilDesk.UI.ViewModels;

public sealed partial class IssueRowViewModel(Issue issue, Action<IssueRowViewModel> open, Func<IssueRowViewModel, Task> toggle) : ObservableObject
{
    public Issue Issue { get; } = issue;

    public bool IsReviewed => Issue.IsReviewed;

    public string SeverityText => SeverityOption.Describe(Issue.Severity);

    public NoticeKind SeverityKind => Issue.Severity switch
    {
        IssueSeverity.High => NoticeKind.Error,
        IssueSeverity.Medium => NoticeKind.Warning,
        _ => NoticeKind.Info
    };

    public string AreaText => AreaOption.Describe(Issue.Area);

    public string Description => Issue.Description;

    public string Note => Issue.Note;

    public string SituationText => Issue.IsReviewed ? "Revisada" : "Em aberto";

    public void Mark(bool isReviewed)
    {
        Issue.IsReviewed = isReviewed;
        OnPropertyChanged(nameof(IsReviewed));
        OnPropertyChanged(nameof(SituationText));
    }

    [RelayCommand]
    private void Open() => open(this);

    [RelayCommand]
    private Task Toggle() => toggle(this);
}
