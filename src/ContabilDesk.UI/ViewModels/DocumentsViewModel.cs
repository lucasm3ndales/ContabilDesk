using System.Collections.ObjectModel;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ContabilDesk.Core.Documents;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Notifications;
using ContabilDesk.Core.Periods;
using ContabilDesk.Core.Selection;
using ContabilDesk.UI.Services;

namespace ContabilDesk.UI.ViewModels;

public sealed partial class DocumentsViewModel(
    WorkSelection selection,
    PeriodService periods,
    DocumentService documents,
    IFilePickerService filePicker,
    IDialogService dialogs,
    NotificationService notifications) : PageViewModel
{
    private const int MaxListedProblems = 3;

    private int _refreshVersion;
    private bool _isLoaded;
    private bool _isSubscribed;
    private bool _isSyncingSelection;
    private Period? _period;

    public override string Title => "Competência";

    public override bool RequiresSelection => true;

    public ObservableCollection<DocumentRowViewModel> Rows { get; } = [];

    public bool HasCompany => selection.Company is not null;

    public bool HasNoCompany => !HasCompany;

    public bool CanAddFiles => HasCompany && !ShowTrash && !IsImporting;

    public bool IsNotShowingTrash => !ShowTrash;

    public bool HasRows => Rows.Count > 0;

    public bool ShowTableNotice => _isLoaded && HasCompany && Rows.Count == 0;

    public bool ShowEmptyNotice => ShowTableNotice && !ShowTrash;

    public bool ShowEmptyTrashNotice => ShowTableNotice && ShowTrash;

    public string Subtitle => selection.Company is null
        ? string.Empty
        : $"{selection.Company.LegalName.Trim()} · {selection.Period.Month:00}/{selection.Period.Year}";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanAddFiles))]
    [NotifyPropertyChangedFor(nameof(IsNotShowingTrash))]
    [NotifyPropertyChangedFor(nameof(CanTrashSelection))]
    [NotifyPropertyChangedFor(nameof(CanRestoreSelection))]
    private bool _showTrash;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanAddFiles))]
    private bool _isImporting;

    public override Task ActivateAsync()
    {
        if (!_isSubscribed)
        {
            selection.Changed += OnSelectionChanged;
            _isSubscribed = true;
        }

        return RefreshAsync();
    }

    public override void Deactivate()
    {
        if (_isSubscribed)
        {
            selection.Changed -= OnSelectionChanged;
            _isSubscribed = false;
        }
    }

    public async Task RefreshAsync()
    {
        var version = ++_refreshVersion;
        var company = selection.Company;
        IReadOnlyList<Document> listed = [];
        Period? period = null;

        if (company is not null)
        {
            try
            {
                period = await periods.EnsureAsync(company.Id, selection.Period);
                listed = await documents.ListAsync(period.Id, ShowTrash);
            }
            catch (Exception exception)
            {
                if (version == _refreshVersion)
                {
                    await FailAsync(exception, "Não foi possível carregar os arquivos da competência.");
                }

                return;
            }
        }

        if (version != _refreshVersion)
        {
            return;
        }

        _period = period;
        _isLoaded = true;
        Rows.Clear();
        _isSyncingSelection = true;
        AllSelected = false;
        _isSyncingSelection = false;

        foreach (var document in listed)
        {
            Rows.Add(new DocumentRowViewModel(document, row => TrashAsync([row]), row => RestoreAsync([row]), row => MoveAsync([row]), OnRowSelectionChanged));
        }

        OnPropertyChanged(nameof(HasCompany));
        OnPropertyChanged(nameof(HasNoCompany));
        OnPropertyChanged(nameof(CanAddFiles));
        OnPropertyChanged(nameof(Subtitle));
        OnPropertyChanged(nameof(HasRows));
        OnPropertyChanged(nameof(ShowTableNotice));
        OnPropertyChanged(nameof(ShowEmptyNotice));
        OnPropertyChanged(nameof(ShowEmptyTrashNotice));
        OnRowSelectionChanged();
    }

    public async Task AddFilesAsync(IReadOnlyList<string> paths)
    {
        var company = selection.Company;

        if (company is null || _period is null || paths.Count == 0 || !CanAddFiles)
        {
            return;
        }

        IsImporting = true;
        IReadOnlyList<DocumentImportResult> results;

        try
        {
            results = await documents.ImportAsync(company, _period, paths);
        }
        catch (Exception exception)
        {
            await FailAsync(exception, "Não foi possível adicionar os arquivos.");
            await RefreshAsync();
            return;
        }
        finally
        {
            IsImporting = false;
        }

        await PublishResultsAsync(company, results);
        await RefreshAsync();
    }

    [RelayCommand]
    private async Task SelectFilesAsync()
    {
        if (!CanAddFiles)
        {
            return;
        }

        IReadOnlyList<string> paths;

        try
        {
            paths = await filePicker.PickFilesAsync("Selecionar os arquivos da competência");
        }
        catch (Exception exception)
        {
            await FailAsync(exception, "Não foi possível abrir a seleção de arquivos.");
            return;
        }

        await AddFilesAsync(paths);
    }

    [RelayCommand]
    private Task DropFiles(IReadOnlyList<string>? paths) => paths is null ? Task.CompletedTask : AddFilesAsync(paths);

    private async Task PublishResultsAsync(Company company, IReadOnlyList<DocumentImportResult> results)
    {
        var accepted = results.Count(result => !result.NeedsAttention);
        var problems = results.Where(result => result.NeedsAttention).ToList();
        var context = $"{company.LegalName.Trim()} · {selection.Period.Month:00}/{selection.Period.Year}";

        if (accepted > 0)
        {
            await notifications.PublishAsync(
                NotificationKind.Success,
                accepted == 1 ? "1 arquivo adicionado" : $"{accepted} arquivos adicionados",
                context);
        }

        if (problems.Count > 0)
        {
            var lines = problems.Take(MaxListedProblems).Select(problem => $"{problem.FileName}: {problem.Message}").ToList();

            if (problems.Count > MaxListedProblems)
            {
                lines.Add($"e mais {problems.Count - MaxListedProblems}.");
            }

            await notifications.PublishAsync(
                NotificationKind.Warning,
                problems.Count == 1 ? "1 arquivo precisa de atenção" : $"{problems.Count} arquivos precisam de atenção",
                string.Join('\n', lines));
        }
    }

    public IReadOnlyList<DocumentRowViewModel> SelectedRows => Rows.Where(row => row.IsSelected).ToList();

    public int SelectedCount => Rows.Count(row => row.IsSelected);

    public bool HasSelection => SelectedCount > 0;

    public bool CanTrashSelection => HasSelection && !ShowTrash;

    public bool CanRestoreSelection => HasSelection && ShowTrash;

    public string SelectionText => SelectedCount == 1 ? "1 arquivo selecionado" : $"{SelectedCount} arquivos selecionados";

    [ObservableProperty]
    private bool _allSelected;

    [RelayCommand]
    private Task TrashSelected() => TrashAsync(SelectedRows);

    [RelayCommand]
    private Task RestoreSelected() => RestoreAsync(SelectedRows);

    [RelayCommand]
    private Task MoveSelected() => MoveAsync(SelectedRows);

    [RelayCommand]
    private void ClearSelection() => SetAllSelected(false);

    partial void OnAllSelectedChanged(bool value)
    {
        if (!_isSyncingSelection)
        {
            SetAllSelected(value);
        }
    }

    private void SetAllSelected(bool value)
    {
        _isSyncingSelection = true;

        foreach (var row in Rows)
        {
            row.IsSelected = value;
        }

        _isSyncingSelection = false;
        OnRowSelectionChanged();
    }

    private void OnRowSelectionChanged()
    {
        if (_isSyncingSelection)
        {
            return;
        }

        _isSyncingSelection = true;
        AllSelected = Rows.Count > 0 && Rows.All(row => row.IsSelected);
        _isSyncingSelection = false;

        OnPropertyChanged(nameof(SelectedCount));
        OnPropertyChanged(nameof(HasSelection));
        OnPropertyChanged(nameof(CanTrashSelection));
        OnPropertyChanged(nameof(CanRestoreSelection));
        OnPropertyChanged(nameof(SelectionText));
    }

    private async Task TrashAsync(IReadOnlyList<DocumentRowViewModel> rows)
    {
        var done = await ApplyAsync(rows, row => documents.TrashAsync(row.Id), "Não foi possível mover o arquivo para a lixeira.");
        await PublishDoneAsync(done, "Arquivo movido para a lixeira", "arquivos movidos para a lixeira");
        if (done.Count > 0)
        {
            await RefreshAsync();
        }
    }

    private async Task RestoreAsync(IReadOnlyList<DocumentRowViewModel> rows)
    {
        var done = await ApplyAsync(rows, row => documents.RestoreAsync(row.Id), "Não foi possível restaurar o arquivo.");
        await PublishDoneAsync(done, "Arquivo restaurado", "arquivos restaurados");
        if (done.Count > 0)
        {
            await RefreshAsync();
        }
    }

    private async Task<List<DocumentRowViewModel>> ApplyAsync(IReadOnlyList<DocumentRowViewModel> rows, Func<DocumentRowViewModel, Task> action, string failureMessage)
    {
        var done = new List<DocumentRowViewModel>();

        foreach (var row in rows)
        {
            try
            {
                await action(row);
                done.Add(row);
            }
            catch (Exception exception)
            {
                await FailAsync(exception, failureMessage);
                break;
            }
        }

        return done;
    }

    private async Task PublishDoneAsync(IReadOnlyList<DocumentRowViewModel> done, string singularTitle, string pluralText)
    {
        if (done.Count == 0)
        {
            return;
        }

        var company = selection.Company;
        var context = company is null ? string.Empty : $"{company.LegalName.Trim()} · {selection.Period.Month:00}/{selection.Period.Year}";

        await notifications.PublishAsync(
            NotificationKind.Success,
            done.Count == 1 ? singularTitle : $"{done.Count} {pluralText}",
            done.Count == 1 ? done[0].Name : context);
    }

    private async Task MoveAsync(IReadOnlyList<DocumentRowViewModel> rows)
    {
        var company = selection.Company;

        if (company is null || _period is null || rows.Count == 0)
        {
            return;
        }

        var current = selection.Period;
        var subject = rows.Count == 1 ? $"\"{rows[0].Name}\"" : $"os {rows.Count} arquivos selecionados";
        var chosen = await dialogs.PickPeriodAsync(
            "Mover para outra competência",
            $"Escolha a competência correta para {subject}. Hoje {(rows.Count == 1 ? "o arquivo está" : "eles estão")} em {current.Month:00}/{current.Year}.",
            current.AddMonths(-1),
            "Mover",
            "Cancelar");

        if (chosen is not { } target)
        {
            return;
        }

        var moved = new List<(DocumentRowViewModel Row, DocumentMoveResult Result)>();
        var refused = new List<(DocumentRowViewModel Row, DocumentMoveResult Result)>();
        Exception? failure = null;

        try
        {
            var targetPeriod = await periods.EnsureAsync(company.Id, target);

            foreach (var row in rows)
            {
                var result = await documents.MoveAsync(company, _period, targetPeriod, row.Id);
                (result.IsMoved ? moved : refused).Add((row, result));
            }
        }
        catch (Exception exception)
        {
            failure = exception;
        }

        await PublishMoveAsync(moved, refused, target);

        if (failure is not null)
        {
            await FailAsync(failure, "Não foi possível mover o arquivo.");
        }

        await RefreshAsync();
    }

    private async Task PublishMoveAsync(
        IReadOnlyList<(DocumentRowViewModel Row, DocumentMoveResult Result)> moved,
        IReadOnlyList<(DocumentRowViewModel Row, DocumentMoveResult Result)> refused,
        YearMonth target)
    {
        const string reminder = "Se houver extrato ou notas, confira também a conciliação das duas competências.";

        if (moved.Count > 0)
        {
            await notifications.PublishAsync(
                NotificationKind.Success,
                moved.Count == 1 ? "Arquivo movido de competência" : $"{moved.Count} arquivos movidos de competência",
                moved.Count == 1 ? $"{moved[0].Result.Message} {reminder}" : $"Agora em {target.Month:00}/{target.Year}. {reminder}");
        }

        if (refused.Count > 0)
        {
            var lines = refused.Take(MaxListedProblems).Select(item => $"{item.Row.Name}: {item.Result.Message}").ToList();

            if (refused.Count > MaxListedProblems)
            {
                lines.Add($"e mais {refused.Count - MaxListedProblems}.");
            }

            await notifications.PublishAsync(
                NotificationKind.Warning,
                refused.Count == 1 ? "O arquivo não foi movido" : $"{refused.Count} arquivos não foram movidos",
                string.Join('\n', lines));
        }
    }

    private void OnSelectionChanged() => _ = RefreshAsync();

    private Task FailAsync(Exception exception, string message)
    {
        Trace.TraceError(exception.ToString());
        return dialogs.ShowErrorAsync("Algo deu errado", $"{message} Tente novamente; se o problema continuar, feche e abra o aplicativo.");
    }

    partial void OnShowTrashChanged(bool value) => _ = RefreshAsync();
}
