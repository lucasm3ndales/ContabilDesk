using AwesomeAssertions;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Notifications;
using ContabilDesk.Tests.Shared;
using ContabilDesk.UI.ViewModels;

namespace ContabilDesk.UI.Tests.ViewModels;

public sealed class ManualAccountingViewModelTests : IDisposable
{
    private readonly TestContext _context = new();
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"contabildesk-man-{Guid.NewGuid():N}");

    public ManualAccountingViewModelTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private StatementViewModel Statement => _context.Statement;

    private JournalViewModel Journal => _context.Journal;

    private IssuesViewModel Issues => _context.Issues;

    private async Task FillAsync()
    {
        var company = await _context.AddCompanyAsync();
        await _context.Selection.InitializeAsync();
        await _context.Selection.SelectCompanyAsync(company);
        await _context.Documents.ActivateAsync();
        var path = Path.Combine(_folder, "extrato.ofx");
        await File.WriteAllTextAsync(path, InvoiceSamples.Ofx(("20261105", "-12.00", "A1", "TARIFA MENSAL"), ("20261110", "-90.00", "A2", "COMPRA AVULSA")));
        await _context.Documents.AddFilesAsync([path]);
        _context.Documents.Deactivate();
        await Statement.ActivateAsync();
        await Statement.ReconcileCommand.ExecuteAsync(null);
    }

    private async Task AddInvoiceAsync(string content)
    {
        var path = Path.Combine(_folder, "nota.xml");
        await File.WriteAllTextAsync(path, content);
        await _context.Documents.ActivateAsync();
        await _context.Documents.AddFilesAsync([path]);
    }

    private StatementRowViewModel Movement(string description) => Statement.Rows.Single(row => row.Description == description);

    private static AccountOption Option(IReadOnlyList<AccountOption> options, string code) => options.Single(option => option.Code == code);

    [Fact]
    public async Task Classify_SavesTheChosenAccountAndCloses()
    {
        await FillAsync();
        await Movement("COMPRA AVULSA").ClassifyCommand.ExecuteAsync(null);
        var form = Statement.Form!;
        form.SelectedAccount.Should().BeNull();
        await Statement.SaveCommand.ExecuteAsync(null);
        var missing = form.AccountError;
        form.SelectedAccount = Option(form.Accounts, FakeAccountingTablesProvider.Rent);

        await Statement.SaveCommand.ExecuteAsync(null);

        missing.Should().Be("Escolha a conta.");
        Statement.IsListing.Should().BeTrue();
        Movement("COMPRA AVULSA").IsManual.Should().BeTrue();
        Movement("COMPRA AVULSA").CategoryText.Should().Be("Aluguel");
        _context.NotificationRepository.Stored.Should().Contain(item => item.Title == "Movimento classificado" && item.Kind == NotificationKind.Success);
    }

    [Fact]
    public async Task Classify_BackAsksBeforeDiscarding()
    {
        await FillAsync();
        await Movement("COMPRA AVULSA").ClassifyCommand.ExecuteAsync(null);
        Statement.Form!.SelectedAccount = Option(Statement.Form.Accounts, FakeAccountingTablesProvider.Rent);

        await Statement.BackCommand.ExecuteAsync(null);
        var stayed = Statement.IsEditing;
        _context.Dialogs.ConfirmAnswer = true;
        await Statement.BackCommand.ExecuteAsync(null);

        stayed.Should().BeTrue();
        Statement.IsListing.Should().BeTrue();
        _context.Dialogs.Confirmations.Should().HaveCount(2);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task Unclassify_HappensOnlyAfterConfirmation(bool answer, bool stillManual)
    {
        await FillAsync();
        await Movement("COMPRA AVULSA").ClassifyCommand.ExecuteAsync(null);
        Statement.Form!.SelectedAccount = Option(Statement.Form.Accounts, FakeAccountingTablesProvider.Rent);
        await Statement.SaveCommand.ExecuteAsync(null);
        _context.Dialogs.ConfirmAnswer = answer;

        await Movement("COMPRA AVULSA").UnclassifyCommand.ExecuteAsync(null);

        Movement("COMPRA AVULSA").IsManual.Should().Be(stillManual);
    }

    [Fact]
    public async Task Journal_EditShowsAdjustedAndRestoreBringsTheSuggestionBack()
    {
        await FillAsync();
        await Journal.ActivateAsync();
        await Journal.Rows.Single().EditCommand.ExecuteAsync(null);
        var form = Journal.Form!;
        form.SelectedDebit = Option(form.Accounts, FakeAccountingTablesProvider.Rent);
        form.Description = "";
        await Journal.SaveCommand.ExecuteAsync(null);
        var missing = form.DescriptionError;
        form.Description = "Aluguel pago";

        await Journal.SaveCommand.ExecuteAsync(null);
        var adjusted = (Journal.Rows.Single().StatusText, Journal.Summary);
        _context.Dialogs.ConfirmAnswer = true;
        await Journal.Rows.Single().RestoreCommand.ExecuteAsync(null);

        missing.Should().Be("Informe o histórico.");
        adjusted.StatusText.Should().Be("Ajustado");
        adjusted.Summary.Should().Contain("1 ajustado(s)");
        Journal.Rows.Single().StatusText.Should().Be("Sugerido");
        Journal.Rows.Single().DebitText.Should().StartWith(FakeAccountingTablesProvider.BankFees);
    }

    [Fact]
    public async Task Issues_ListFilterReviewAndNote()
    {
        await FillAsync();
        await Issues.ActivateAsync();
        var row = Issues.Rows.Should().ContainSingle().Subject;
        Issues.Summary.Should().Be("1 pendência(s) · 1 em aberto · 0 revisada(s)");

        Issues.SelectedAreaFilter = AreaOption.Filter.Single(option => option.Value == IssueArea.Fiscal);
        var fiscal = (Issues.Rows.Count, Issues.ShowNoResultsNotice);
        Issues.Table.ClearFiltersCommand.Execute(null);
        row = Issues.Rows.Single();
        row.OpenCommand.Execute(null);
        Issues.Form!.Note = "Perguntar ao cliente";
        await Issues.SaveCommand.ExecuteAsync(null);
        await Issues.Rows.Single().ToggleCommand.ExecuteAsync(null);
        Issues.OnlyOpen = true;

        fiscal.Should().Be((0, true));
        _context.IssueRepository.Stored.Single().Note.Should().Be("Perguntar ao cliente");
        _context.IssueRepository.Stored.Single().IsReviewed.Should().BeTrue();
        Issues.Rows.Should().BeEmpty();
        Issues.SelectedAreaFilter.Should().Be(AreaOption.Any);
    }

    [Fact]
    public async Task Issues_ReviewingKeepsEveryRowInItsPlace()
    {
        await FillAsync();
        var period = _context.IssueRepository.Stored.Single().PeriodId;
        await _context.IssueRepository.AddAsync(new Issue { PeriodId = period, Code = "X", Severity = IssueSeverity.High, Description = "Alta" });
        await _context.IssueRepository.AddAsync(new Issue { PeriodId = period, Code = "X", Severity = IssueSeverity.Low, Description = "Baixa" });
        await Issues.ActivateAsync();
        var order = Issues.Rows.Select(row => row.Description).ToList();
        Issues.OnlyOpen = true;
        var first = Issues.Rows[0];

        await first.ToggleCommand.ExecuteAsync(null);
        var afterToggle = (Issues.Rows.Select(row => row.Description).ToList(), Issues.Summary);
        Issues.OnlyOpen = false;
        var afterReload = Issues.Rows.Select(row => row.Description).ToList();

        afterToggle.Item1.Should().Equal(order);
        afterToggle.Summary.Should().Be("3 pendência(s) · 2 em aberto · 1 revisada(s)");
        afterReload.Should().Equal(order);
        Issues.Rows[0].IsReviewed.Should().BeTrue();
    }

    [Fact]
    public async Task Invoices_ShowTheItemsAndComeBack()
    {
        await FillAsync();
        await AddInvoiceAsync(InvoiceSamples.Nfe());
        await _context.Invoices.ActivateAsync();

        _context.Invoices.Rows.Single().OpenCommand.Execute(null);
        var detail = _context.Invoices.Detail!;
        detail.Rows.Should().HaveCount(_context.InvoiceRepository.Stored.Single().Items.Count);
        detail.HasItems.Should().BeTrue();
        detail.LookupValue.Should().Be(_context.InvoiceRepository.Stored.Single().AccessKey).And.HaveLength(44);
        detail.LookupText.Should().StartWith("Chave de acesso: ");
        detail.CloseCommand.Execute(null);

        _context.Invoices.IsListing.Should().BeTrue();
    }

    [Fact]
    public async Task Invoices_WithoutARealKeyOfferTheNumber()
    {
        await FillAsync();
        await AddInvoiceAsync(InvoiceSamples.NfseAbrasf());
        await _context.Invoices.ActivateAsync();

        _context.Invoices.Rows.Single().OpenCommand.Execute(null);
        var detail = _context.Invoices.Detail!;

        detail.HasNoAccessKey.Should().BeTrue();
        detail.LookupValue.Should().Be(_context.InvoiceRepository.Stored.Single().Number);
        detail.CopyLabel.Should().Be("Copiar número da nota");
    }

    [Fact]
    public async Task Company_ChoosesItsBankAccount()
    {
        await _context.AddCompanyAsync();
        await _context.Companies.ActivateAsync();
        _context.Companies.Rows.Single().EditCommand.Execute(null);
        var form = _context.Companies.Form!;
        form.SelectedBankAccount.Should().Be(CompanyFormViewModel.DefaultBankAccount);
        form.BankAccountOptions.Count.Should().BeGreaterThan(1);
        var chosen = form.BankAccountOptions[1];
        form.SelectedBankAccount = chosen;

        await _context.Companies.SaveCommand.ExecuteAsync(null);

        (await _context.Repository.ListAsync()).Single().BankAccountCode.Should().Be(chosen.Code);
    }
}
