using AwesomeAssertions;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Payroll;
using ContabilDesk.Tests.Shared;

namespace ContabilDesk.UI.Tests.ViewModels;

public sealed class PayrollViewModelTests : IDisposable
{
    private readonly TestContext _context = new();
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"contabildesk-payvm-{Guid.NewGuid():N}");

    public PayrollViewModelTests()
    {
        Directory.CreateDirectory(_folder);
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private async Task SelectCompanyAsync()
    {
        var company = await _context.AddCompanyAsync();
        await _context.Selection.InitializeAsync();
        await _context.Selection.SelectCompanyAsync(company);
    }

    private async Task SendAsync(params object?[][] rows)
    {
        await _context.Documents.ActivateAsync();
        var path = Path.Combine(_folder, "folha.xlsx");
        await File.WriteAllBytesAsync(path, PayrollSamples.Spreadsheet(rows));
        await _context.Documents.AddFilesAsync([path]);
        _context.Documents.Deactivate();
    }

    private async Task OpenAsync(params object?[][] rows)
    {
        await SelectCompanyAsync();
        await SendAsync(rows);
        await _context.Payroll.ActivateAsync();
    }

    [Fact]
    public async Task Activate_WithoutSpreadsheetShowsTheEmptyNotice()
    {
        await SelectCompanyAsync();

        await _context.Payroll.ActivateAsync();

        _context.Payroll.ShowEmptyNotice.Should().BeTrue();
        _context.Payroll.CanRecalculate.Should().BeFalse();
    }

    [Fact]
    public async Task Activate_ListsTheEmployeesWithTotals()
    {
        await OpenAsync(["Bia", 3000], ["Ana", 2000]);

        _context.Payroll.Rows.Select(row => row.EmployeeName).Should().Equal("Ana", "Bia");
        _context.Payroll.Summary.Should().StartWith("2 funcionário(s) · Bruto R$").And.Contain("5.000,00").And.Contain("FGTS");
        _context.Payroll.CanRecalculate.Should().BeTrue();
        _context.Payroll.ShowOutsideValidityNotice.Should().BeFalse();
    }

    [Fact]
    public async Task Activate_WithAFailedSpreadsheetPointsToTheReason()
    {
        await OpenAsync(["Ana", "abc"]);

        _context.Payroll.ShowFailedNotice.Should().BeTrue();
        _context.Payroll.ShowEmptyNotice.Should().BeFalse();
        _context.Payroll.CanRecalculate.Should().BeTrue();
    }

    [Fact]
    public async Task Open_ShowsTheCalculationAndCloses()
    {
        await OpenAsync(["Ana", 6000]);

        _context.Payroll.Rows.Single().OpenCommand.Execute(null);

        var detail = _context.Payroll.Detail!;
        detail.Title.Should().Be("Ana");
        detail.Sections.Select(section => section.Title).Should().Equal("Proventos", "Imposto de renda", "Líquido", "Encargo da empresa");
        detail.TableText.Should().Contain("01/2026 a 12/2026");

        detail.CloseCommand.Execute(null);
        _context.Payroll.IsListing.Should().BeTrue();
    }

    [Fact]
    public async Task Recalculate_PublishesTheResult()
    {
        await OpenAsync(["Ana", 3000]);

        await _context.Payroll.RecalculateCommand.ExecuteAsync(null);

        var notification = _context.NotificationRepository.Stored.Last();
        (notification.Kind, notification.Title).Should().Be((NotificationKind.Success, "Folha recalculada"));
    }

    [Fact]
    public async Task Recalculate_ExplainsInvalidTablesInAModal()
    {
        await OpenAsync(["Ana", 3000]);
        _context.PayrollTablesProvider.FailWith = new PayrollTablesException("Tabelas inválidas.");

        await _context.Payroll.RecalculateCommand.ExecuteAsync(null);

        _context.Dialogs.Errors.Should().ContainSingle().Which.Should().Be(("Revise as tabelas da folha", "Tabelas inválidas."));
        _context.Payroll.Rows.Should().ContainSingle();
        _context.Payroll.IsRunning.Should().BeFalse();
    }

    [Fact]
    public async Task Activate_ShowsAModalWhenTheDatabaseFails()
    {
        await SelectCompanyAsync();
        _context.PayrollRepository.FailWith = new InvalidOperationException("banco");

        await _context.Payroll.ActivateAsync();

        _context.Dialogs.Errors.Should().ContainSingle().Which.Item1.Should().Be("Algo deu errado");
    }

    [Fact]
    public async Task SaveTemplate_WritesASpreadsheetWithThePeriodInTheName()
    {
        await SelectCompanyAsync();
        var path = Path.Combine(_folder, "modelo.xlsx");
        _context.FilePicker.SaveAnswer = path;

        await _context.Payroll.SaveTemplateCommand.ExecuteAsync(null);

        _context.FilePicker.SuggestedName.Should().Be($"lancamentos_folha_{_context.Selection.Period}.xlsx");
        PayrollReader.Read(File.OpenRead(path)).Error.Should().Be(PayrollReader.EmptyMessage);
        _context.NotificationRepository.Stored.Last().Title.Should().Be("Planilha modelo salva");
    }

    [Fact]
    public async Task SaveTemplate_DoesNothingWhenCancelled()
    {
        await SelectCompanyAsync();

        await _context.Payroll.SaveTemplateCommand.ExecuteAsync(null);

        _context.NotificationRepository.Stored.Should().BeEmpty();
    }

    [Fact]
    public async Task ImportTables_AsksFirstAndShowsTheValidities()
    {
        _context.FilePicker.ParametersAnswer = ["tabelas.json"];
        _context.Dialogs.ConfirmAnswer = true;

        await _context.PayrollTables.ImportCommand.ExecuteAsync(null);

        _context.PayrollTablesProvider.Imported.Should().Equal("tabelas.json");
        _context.PayrollTables.Tables.Should().ContainSingle().Which.Title.Should().Be("Vigência: 01/2026 a 12/2026");
        _context.NotificationRepository.Stored.Last().Title.Should().Be("Tabelas da folha importadas");
    }

    [Fact]
    public async Task ImportTables_KeepsEverythingWhenNotConfirmed()
    {
        _context.FilePicker.ParametersAnswer = ["tabelas.json"];
        _context.Dialogs.ConfirmAnswer = false;

        await _context.PayrollTables.ImportCommand.ExecuteAsync(null);

        _context.PayrollTablesProvider.Imported.Should().BeEmpty();
    }
}
