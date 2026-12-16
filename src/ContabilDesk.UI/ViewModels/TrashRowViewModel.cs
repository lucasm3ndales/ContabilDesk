using System.Globalization;
using CommunityToolkit.Mvvm.Input;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.History;

namespace ContabilDesk.UI.ViewModels;

public sealed partial class TrashRowViewModel(TrashEntry entry, Func<TrashRowViewModel, Task> restore)
{
    public Document Document { get; } = entry.Document;

    public string Name => Document.OriginalName;

    public string KindText => DocumentRowViewModel.Describe(Document.Kind);

    public string CompanyName { get; } = entry.Company.LegalName.Trim();

    public string PeriodText { get; } = $"{entry.Period.YearMonth.Month:00}/{entry.Period.YearMonth.Year}";

    public string PeriodKey { get; } = entry.Period.YearMonth.ToString();

    public string UploadedText => Document.UploadedAt.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);

    [RelayCommand]
    private Task Restore() => restore(this);
}
