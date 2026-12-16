using AwesomeAssertions;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Periods;
using ContabilDesk.Tests.Shared;
using ContabilDesk.UI.ViewModels;

namespace ContabilDesk.UI.Tests.ViewModels;

public sealed class HistoryExportViewModelTests : IDisposable
{
    private readonly TestContext _context = new();
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"contabildesk-historyvm-{Guid.NewGuid():N}");

    public HistoryExportViewModelTests() => Directory.CreateDirectory(_folder);

    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);

        if (Directory.Exists(_context.OutputFolder))
        {
            Directory.Delete(_context.OutputFolder, recursive: true);
        }
    }

    private async Task<Company> ImportInvoiceAsync()
    {
        var company = await _context.AddCompanyAsync();
        await _context.Selection.InitializeAsync();
        await _context.Selection.SelectCompanyAsync(company);
        await _context.Documents.ActivateAsync();
        var path = Path.Combine(_folder, "nota.xml");
        await File.WriteAllTextAsync(path, InvoiceSamples.Nfe());
        await _context.Documents.AddFilesAsync([path]);

        return company;
    }

    [Fact]
    public async Task ExportReview_SavesTheSpreadsheetOpensItAndNotifies()
    {
        await ImportInvoiceAsync();

        await _context.Documents.ExportReviewCommand.ExecuteAsync(null);

        var path = Directory.GetFiles(_context.OutputFolder, "REVISAO_*.xlsx").Should().ContainSingle().Subject;
        _context.Launcher.Opened.Should().Equal(path);
        _context.NotificationRepository.Stored.Should().ContainSingle(item => item.Title == "Planilha de revisão gerada" && item.Message == path);
        _context.Documents.IsExporting.Should().BeFalse();
    }

    [Fact]
    public async Task ExportReview_ShowsAModalWhenTheFolderCannotBeUsed()
    {
        await ImportInvoiceAsync();
        var blocker = Path.Combine(_folder, "arquivo");
        File.WriteAllText(blocker, "x");
        await _context.Settings.SetAsync(ContabilDesk.Core.Settings.SettingKeys.OutputFolder, Path.Combine(blocker, "dentro"));

        await _context.Documents.ExportReviewCommand.ExecuteAsync(null);

        _context.Dialogs.Errors.Should().ContainSingle();
        _context.Launcher.Opened.Should().BeEmpty();
        _context.Documents.IsExporting.Should().BeFalse();
    }

    [Fact]
    public async Task History_ListsWhatHappenedAndRestoresFromTheTrash()
    {
        var company = await ImportInvoiceAsync();
        await _context.Documents.Rows[0].TrashCommand.ExecuteAsync(null);

        await _context.HistoryPage.ActivateAsync();
        var actions = _context.HistoryPage.RunRows.Select(row => row.ActionText).ToList();
        var trashed = _context.HistoryPage.TrashRows.Should().ContainSingle().Subject;
        (trashed.Name, trashed.KindText, trashed.CompanyName).Should().Be(("nota.xml", "NF-e", company.LegalName));
        await trashed.RestoreCommand.ExecuteAsync(null);

        actions.Should().Equal("Lixeira", "Envio");
        _context.HistoryPage.TrashRows.Should().BeEmpty();
        _context.HistoryPage.ShowEmptyTrashNotice.Should().BeTrue();
        _context.HistoryPage.RunRows[0].ActionText.Should().Be("Restauração");
    }

    [Fact]
    public async Task History_ShowsAModalWhenItCannotLoad()
    {
        _context.RunRepository.FailWith = new InvalidOperationException("banco");

        await _context.HistoryPage.ActivateAsync();

        _context.Dialogs.Errors.Should().ContainSingle();
    }

    [Fact]
    public async Task OpenPeriodFromTheCompanyList_SelectsTheCompanyAndNavigates()
    {
        await _context.AddCompanyAsync();
        var other = await _context.AddCompanyAsync("12ABC34501DE35", "Segunda Ltda");
        await _context.MainWindow.StartAsync();

        await _context.Companies.Rows.Single(row => row.Id == other.Id).OpenPeriodCommand.ExecuteAsync(null);

        _context.MainWindow.CurrentPage.Should().BeSameAs(_context.Documents);
        _context.Selection.Company!.Id.Should().Be(other.Id);
    }
}
