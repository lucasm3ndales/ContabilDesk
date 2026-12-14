using CommunityToolkit.Mvvm.ComponentModel;
using ContabilDesk.Core.Entities;

namespace ContabilDesk.UI.ViewModels;

public sealed partial class IssueFormViewModel : ObservableObject, IEditForm
{
    private readonly Issue _issue;

    public IssueFormViewModel(Issue issue, string context)
    {
        _issue = issue;
        Context = context;
        _isReviewed = issue.IsReviewed;
        _note = issue.Note;
    }

    public int Id => _issue.Id;

    public string Title => "Pendência";

    public string Context { get; }

    public string Description => _issue.Description;

    public string Classification => $"Gravidade {SeverityOption.Describe(_issue.Severity).ToLowerInvariant()} · Área {AreaOption.Describe(_issue.Area).ToLowerInvariant()}";

    public bool IsDirty => IsReviewed != _issue.IsReviewed || Note.Trim() != _issue.Note;

    [ObservableProperty]
    private bool _isReviewed;

    [ObservableProperty]
    private string _note;

    [ObservableProperty]
    private string? _noteError;

    partial void OnNoteChanged(string value) => NoteError = null;
}
