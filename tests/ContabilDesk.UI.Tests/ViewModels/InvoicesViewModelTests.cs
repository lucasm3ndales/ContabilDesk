using AwesomeAssertions;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Periods;
using ContabilDesk.Tests.Shared;
using ContabilDesk.UI.ViewModels;

namespace ContabilDesk.UI.Tests.ViewModels;

public sealed class InvoicesViewModelTests : IDisposable
{
    private readonly TestContext _context = new();
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"contabildesk-inv-{Guid.NewGuid():N}");

    public InvoicesViewModelTests()
    {
        Directory.CreateDirectory(_folder);
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private InvoicesViewModel ViewModel => _context.Invoices;

    private async Task OpenAsync(params string[] xmls)
    {
        var company = await _context.AddCompanyAsync();
        await _context.Selection.InitializeAsync();
        await _context.Selection.SelectCompanyAsync(company);
        await _context.Documents.ActivateAsync();
        var index = 0;
        await _context.Documents.AddFilesAsync(xmls.Select(xml =>
        {
            var path = Path.Combine(_folder, $"nota{++index}.xml");
            File.WriteAllText(path, xml);
            return path;
        }).ToList());
        await ViewModel.ActivateAsync();
    }

    [Fact]
    public void Page_IsInvoicesAndNeedsSelection()
    {
        ViewModel.Title.Should().Be("Notas fiscais");
        ViewModel.RequiresSelection.Should().BeTrue();
    }

    [Fact]
    public async Task WithoutCompany_ShowsOnlyTheSelectNotice()
    {
        await _context.Selection.InitializeAsync();

        await ViewModel.ActivateAsync();

        ViewModel.HasNoCompany.Should().BeTrue();
        ViewModel.ShowEmptyNotice.Should().BeFalse();
        ViewModel.Rows.Should().BeEmpty();
    }

    [Fact]
    public async Task WithoutInvoices_ShowsTheEmptyNotice()
    {
        await OpenAsync();

        ViewModel.ShowEmptyNotice.Should().BeTrue();
        ViewModel.HasRows.Should().BeFalse();
        ViewModel.Summary.Should().BeEmpty();
        ViewModel.HasIssues.Should().BeFalse();
        ViewModel.Subtitle.Should().Be("Padaria Pão Quente Ltda · 11/2026");
    }

    [Fact]
    public async Task Rows_ShowDirectionPartiesAndFormattedValues()
    {
        await OpenAsync(
            InvoiceSamples.Nfe(number: 5, total: "1234.50"),
            InvoiceSamples.Nfe(number: 77, issuerCnpj: InvoiceSamples.OtherCnpj, recipientCnpj: InvoiceSamples.CompanyCnpj, series: "3"));

        ViewModel.Rows.Should().HaveCount(2);
        var outgoing = ViewModel.Rows.Single(row => row.DirectionText == "Saída");
        outgoing.KindText.Should().Be("NF-e");
        outgoing.NumberText.Should().Be("5 / 1");
        outgoing.IssuedText.Should().Be("10/11/2026");
        outgoing.IssuerText.Should().Be("Emitente Ltda · 11.222.333/0001-81");
        outgoing.RecipientText.Should().Be("Destinatario Ltda · 90.000.101/0001-55");
        outgoing.TotalText.Should().Be("R$ 1.234,50");
        outgoing.TaxText.Should().Be("R$ 23,48");
        outgoing.ItemsText.Should().Be("2");
        ViewModel.Rows.Single(row => row.DirectionText == "Entrada").NumberText.Should().Be("77 / 3");
    }

    [Fact]
    public async Task Summary_SumsIncomingAndOutgoingSeparately()
    {
        await OpenAsync(
            InvoiceSamples.Nfe(number: 1, total: "100.00"),
            InvoiceSamples.Nfe(number: 2, total: "50.00"),
            InvoiceSamples.Nfe(number: 3, issuerCnpj: InvoiceSamples.OtherCnpj, recipientCnpj: InvoiceSamples.CompanyCnpj, total: "10.50"));

        ViewModel.Summary.Should().Be("1 entrada(s): R$ 10,50 · 2 saída(s): R$ 150,00");
    }

    [Fact]
    public async Task Filter_ShowsOnlyTheChosenDirectionButKeepsTheTotals()
    {
        await OpenAsync(
            InvoiceSamples.Nfe(number: 1),
            InvoiceSamples.Nfe(number: 2, issuerCnpj: InvoiceSamples.OtherCnpj, recipientCnpj: InvoiceSamples.CompanyCnpj));

        ViewModel.SelectedDirectionFilter = ViewModel.DirectionFilters[1];
        await ViewModel.RefreshAsync();

        ViewModel.Rows.Should().ContainSingle().Which.DirectionText.Should().Be("Entrada");
        ViewModel.Summary.Should().StartWith("1 entrada(s)").And.Contain("1 saída(s)");
        ViewModel.ShowNoResultsNotice.Should().BeFalse();
    }

    [Fact]
    public async Task Filter_WithNoMatchShowsTheNoResultsNotice()
    {
        await OpenAsync(InvoiceSamples.Nfe(number: 1));

        ViewModel.SelectedDirectionFilter = ViewModel.DirectionFilters[1];
        await ViewModel.RefreshAsync();

        ViewModel.Rows.Should().BeEmpty();
        ViewModel.ShowNoResultsNotice.Should().BeTrue();
        ViewModel.ShowEmptyNotice.Should().BeFalse();
    }

    [Fact]
    public async Task ConsumerWithoutCnpj_ShowsAGenericLabelInsteadOfPersonalData()
    {
        await OpenAsync(InvoiceSamples.Nfe(model: "65", recipientDocument: "CPF"));

        ViewModel.Rows.Single().RecipientText.Should().Be("Pessoa física ou consumidor");
        ViewModel.Rows.Single().KindText.Should().Be("NFC-e");
    }

    [Fact]
    public async Task Issues_AreSummarizedWithTheFirstThreeAndTheRest()
    {
        await OpenAsync(
            InvoiceSamples.Nfe(number: 1, issuedAt: "2026-10-01T10:00:00-03:00"),
            InvoiceSamples.Nfe(number: 2, issuedAt: "2026-10-02T10:00:00-03:00"),
            InvoiceSamples.Nfe(number: 3, issuedAt: "2026-10-03T10:00:00-03:00"),
            InvoiceSamples.Nfe(number: 4, issuedAt: "2026-10-04T10:00:00-03:00"),
            InvoiceSamples.Nfe(number: 5, issuedAt: "2026-10-05T10:00:00-03:00"));

        ViewModel.HasIssues.Should().BeTrue();
        ViewModel.IssuesTitle.Should().Be("5 pendências fiscais nesta competência");
        ViewModel.IssuesMessage.Split('\n').Should().HaveCount(4);
        ViewModel.IssuesMessage.Should().EndWith("e mais 2.");
    }

    [Fact]
    public async Task Issues_SingleUsesTheSingularTitle()
    {
        await OpenAsync(InvoiceSamples.Nfe(number: 1, issuedAt: "2026-10-01T10:00:00-03:00"));

        ViewModel.IssuesTitle.Should().Be("1 pendência fiscal nesta competência");
    }

    [Fact]
    public async Task Issues_IgnoreTheAccountingArea()
    {
        await OpenAsync(InvoiceSamples.Nfe(number: 1));
        var period = await _context.PeriodRepository.FindAsync(_context.Selection.Company!.Id, _context.Selection.Period);
        await _context.IssueRepository.AddAsync(new Issue { PeriodId = period!.Id, Area = IssueArea.Accounting, Description = "Extrato" });

        await ViewModel.RefreshAsync();

        ViewModel.HasIssues.Should().BeFalse();
    }

    [Fact]
    public async Task TrashedDocument_LeavesTheInvoiceList()
    {
        await OpenAsync(InvoiceSamples.Nfe(number: 1));
        await _context.Documents.Rows.Single().TrashCommand.ExecuteAsync(null);

        await ViewModel.RefreshAsync();

        ViewModel.Rows.Should().BeEmpty();
        ViewModel.ShowEmptyNotice.Should().BeTrue();
    }

    [Fact]
    public async Task PeriodChange_ReloadsWhileActiveAndStopsAfterDeactivate()
    {
        await OpenAsync(InvoiceSamples.Nfe(number: 1));

        await _context.Selection.SelectPeriodAsync(new YearMonth(2026, 10));
        await WaitAsync(() => ViewModel.Rows.Count == 0);
        ViewModel.Subtitle.Should().EndWith("10/2026");

        ViewModel.Deactivate();
        await _context.Selection.SelectPeriodAsync(new YearMonth(2026, 11));
        await Task.Delay(100, Xunit.TestContext.Current.CancellationToken);

        ViewModel.Rows.Should().BeEmpty();
    }

    [Fact]
    public async Task LoadFailure_ShowsErrorModal()
    {
        var company = await _context.AddCompanyAsync();
        await _context.Selection.InitializeAsync();
        await _context.Selection.SelectCompanyAsync(company);
        _context.PeriodRepository.FailWith = new InvalidOperationException("banco");

        await ViewModel.ActivateAsync();

        _context.Dialogs.Errors.Should().ContainSingle();
    }

    [Fact]
    public async Task Navigation_OpensTheInvoicesPageFromTheMainWindow()
    {
        await _context.AddCompanyAsync();
        await _context.MainWindow.StartAsync();

        await _context.MainWindow.NavigateAsync(PageKeys.Invoices, "Notas fiscais");

        _context.MainWindow.CurrentPage.Should().BeSameAs(ViewModel);
        _context.MainWindow.ShowSelectionBar.Should().BeTrue();
    }

    private static async Task WaitAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(3);

        while (!condition() && DateTime.UtcNow < deadline)
        {
            await Task.Delay(20, Xunit.TestContext.Current.CancellationToken);
        }

        condition().Should().BeTrue();
    }
}
