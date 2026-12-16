using System.Collections.ObjectModel;
using System.Diagnostics;
using ContabilDesk.Core.Documents;
using ContabilDesk.Core.History;
using ContabilDesk.Core.Notifications;
using ContabilDesk.Core.Entities;
using ContabilDesk.UI.Services;

namespace ContabilDesk.UI.ViewModels;

public sealed class HistoryViewModel(
    HistoryService history,
    DocumentService documents,
    IDialogService dialogs,
    NotificationService notifications) : PageViewModel
{
    private TableViewModel<HistoryRowViewModel>? _runs;
    private TableViewModel<TrashRowViewModel>? _trash;
    private int _refreshVersion;
    private bool _isLoaded;
    private int _runCount;
    private int _trashCount;

    public override string Title => "Histórico e lixeira";

    public TableViewModel<HistoryRowViewModel> Runs => _runs ??= CreateRuns();

    public TableViewModel<TrashRowViewModel> Trash => _trash ??= CreateTrash();

    public ObservableCollection<HistoryRowViewModel> RunRows => Runs.Rows;

    public ObservableCollection<TrashRowViewModel> TrashRows => Trash.Rows;

    public bool HasRunRows => RunRows.Count > 0;

    public bool HasTrashRows => TrashRows.Count > 0;

    public bool ShowNoRunsNotice => _isLoaded && _runCount == 0;

    public bool ShowEmptyTrashNotice => _isLoaded && _trashCount == 0;

    public bool ShowNoRunResultsNotice => _isLoaded && _runCount > 0 && Runs.TotalCount == 0;

    public bool ShowNoTrashResultsNotice => _isLoaded && _trashCount > 0 && Trash.TotalCount == 0;

    public override Task ActivateAsync() => RefreshAsync();

    public async Task RefreshAsync()
    {
        var version = ++_refreshVersion;
        IReadOnlyList<HistoryEntry> runs;
        IReadOnlyList<TrashEntry> trashed;

        try
        {
            runs = await history.ListAsync();
            trashed = await history.ListTrashAsync();
        }
        catch (Exception exception)
        {
            if (version == _refreshVersion)
            {
                await FailAsync(exception, "Não foi possível carregar o histórico.");
            }

            return;
        }

        if (version != _refreshVersion)
        {
            return;
        }

        _isLoaded = true;
        _runCount = runs.Count;
        _trashCount = trashed.Count;
        Runs.Load(runs.Select(entry => new HistoryRowViewModel(entry)));
        Trash.Load(trashed.Select(entry => new TrashRowViewModel(entry, RestoreAsync)));
        NotifyRuns();
        NotifyTrash();
    }

    private async Task RestoreAsync(TrashRowViewModel row)
    {
        try
        {
            await documents.RestoreAsync(row.Document.Id);
        }
        catch (Exception exception)
        {
            await FailAsync(exception, "Não foi possível restaurar o arquivo.");
            return;
        }

        await notifications.PublishAsync(NotificationKind.Success, "Arquivo restaurado", row.Name);
        await RefreshAsync();
    }

    private Task FailAsync(Exception exception, string message)
    {
        Trace.TraceError(exception.ToString());
        return dialogs.ShowErrorAsync("Algo deu errado", $"{message} Tente novamente; se o problema continuar, feche e abra o aplicativo.");
    }

    private void NotifyRuns()
    {
        OnPropertyChanged(nameof(HasRunRows));
        OnPropertyChanged(nameof(ShowNoRunsNotice));
        OnPropertyChanged(nameof(ShowNoRunResultsNotice));
    }

    private void NotifyTrash()
    {
        OnPropertyChanged(nameof(HasTrashRows));
        OnPropertyChanged(nameof(ShowEmptyTrashNotice));
        OnPropertyChanged(nameof(ShowNoTrashResultsNotice));
    }

    private TableViewModel<HistoryRowViewModel> CreateRuns()
    {
        var table = new TableViewModel<HistoryRowViewModel>(
            new Dictionary<string, Func<HistoryRowViewModel, object>>
            {
                ["Run.ExecutedAt"] = row => row.Run.ExecutedAt,
                [nameof(HistoryRowViewModel.CompanyName)] = row => row.CompanyName,
                [nameof(HistoryRowViewModel.PeriodText)] = row => row.PeriodText,
                [nameof(HistoryRowViewModel.ActionText)] = row => row.ActionText,
                [nameof(HistoryRowViewModel.OriginText)] = row => row.OriginText,
                [nameof(HistoryRowViewModel.ResultText)] = row => row.ResultText,
                [nameof(HistoryRowViewModel.Message)] = row => row.Message
            },
            row => [row.CompanyName, row.PeriodText, row.ActionText, row.OriginText, row.ResultText, row.Message],
            new DateColumn<HistoryRowViewModel>("Executado em", row => row.Run.ExecutedAt));
        table.Filtered += NotifyRuns;
        return table;
    }

    private TableViewModel<TrashRowViewModel> CreateTrash()
    {
        var table = new TableViewModel<TrashRowViewModel>(
            new Dictionary<string, Func<TrashRowViewModel, object>>
            {
                [nameof(TrashRowViewModel.Name)] = row => row.Name,
                [nameof(TrashRowViewModel.KindText)] = row => row.KindText,
                [nameof(TrashRowViewModel.CompanyName)] = row => row.CompanyName,
                [nameof(TrashRowViewModel.PeriodText)] = row => row.PeriodKey,
                ["Document.UploadedAt"] = row => row.Document.UploadedAt
            },
            row => [row.Name, row.KindText, row.CompanyName, row.PeriodText],
            new DateColumn<TrashRowViewModel>("Enviado em", row => row.Document.UploadedAt));
        table.Filtered += NotifyTrash;
        return table;
    }
}
