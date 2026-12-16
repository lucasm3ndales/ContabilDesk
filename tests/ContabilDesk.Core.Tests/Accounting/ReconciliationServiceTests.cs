using ContabilDesk.Core.History;
using AwesomeAssertions;
using ContabilDesk.Core.Accounting;
using ContabilDesk.Core.Documents;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Invoices;
using ContabilDesk.Core.Periods;
using ContabilDesk.Tests.Shared;

namespace ContabilDesk.Core.Tests.Accounting;

public sealed class ReconciliationServiceTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 11, 10, 30, 0, TimeSpan.FromHours(-3));

    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"contabildesk-rec-{Guid.NewGuid():N}");
    private readonly FakeDocumentRepository _documents = new();
    private readonly FakeInvoiceRepository _invoices = new();
    private readonly FakeStatementRepository _statements = new();
    private readonly FakeJournalRepository _journal = new();
    private readonly FakeIssueRepository _issues = new();
    private readonly FakeDocumentStorage _storage = new();
    private readonly FakeAccountingTablesProvider _tables = new();
    private readonly FakePeriodRepository _periods = new();
    private readonly FakeProcessingRunRepository _runs = new();
    private readonly ReconciliationService _reconciliation;
    private readonly DocumentService _service;
    private readonly Company _company = new() { Id = 1, Cnpj = InvoiceSamples.CompanyCnpj, LegalName = "Padaria" };
    private readonly Period _period = new() { Id = 10, CompanyId = 1, YearMonth = new YearMonth(2026, 11) };

    public ReconciliationServiceTests()
    {
        Directory.CreateDirectory(_folder);
        var time = new FixedTimeProvider(Now);
        var invoiceService = new InvoiceService(_invoices, _issues, _documents, _storage, time);
        var statementService = new StatementService(_statements, _journal, _issues, _documents, _storage, time);
        var history = new HistoryService(_runs, _periods, new FakeCompanyRepository(), _documents, time);
        _service = new DocumentService(_documents, _storage, [invoiceService, statementService], history, time);
        _reconciliation = new ReconciliationService(statementService, _statements, _journal, _issues, invoiceService, _tables, _periods, history, time);
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private int _fileCounter;

    private async Task ImportAsync(string content)
    {
        var path = Path.Combine(_folder, $"arquivo{++_fileCounter}.{(content.StartsWith("OFX", StringComparison.Ordinal) ? "ofx" : "xml")}");
        await File.WriteAllTextAsync(path, content);
        await _service.ImportAsync(_company, _period, [path]);
    }

    private Task<ReconciliationSummary> RunAsync() => _reconciliation.RunAsync(_company, _period);

    private StatementEntry Entry(string description) => _statements.Stored.Single(entry => entry.Description.Contains(description, StringComparison.Ordinal));

    [Fact]
    public async Task CreditEqualToAnOutgoingInvoice_IsACustomerReceipt()
    {
        await ImportAsync(InvoiceSamples.Nfe(number: 5, total: "1234.56"));
        await ImportAsync(InvoiceSamples.Ofx(("20261112", "1234.56", "A1", "PIX RECEBIDO CLIENTE")));

        var summary = await RunAsync();

        summary.CustomerReceipts.Should().Be(1);
        var entry = Entry("PIX RECEBIDO");
        entry.Classification.Should().Be(StatementClassification.CustomerReceipt);
        entry.Category.Should().Be(ReconciliationService.CustomerReceiptLabel);
        entry.AccountCode.Should().Be(FakeAccountingTablesProvider.Customers);
        entry.InvoiceId.Should().Be(_invoices.Stored.Single().Id);
        var journal = _journal.Stored.Should().ContainSingle().Subject;
        (journal.DebitAccount, journal.CreditAccount, journal.Amount).Should().Be((FakeAccountingTablesProvider.Bank, FakeAccountingTablesProvider.Customers, 1234.56m));
        journal.Description.Should().Be("Recebimento da nota nº 5 - Destinatario Ltda");
        journal.IsSuggested.Should().BeTrue();
        journal.IsReviewed.Should().BeFalse();
        journal.StatementEntryId.Should().Be(entry.Id);
        journal.Date.Should().Be(new DateTime(2026, 11, 12));
    }

    [Fact]
    public async Task CreditEqualToTheInvoiceNetOfRetainedIss_IsAlsoAReceipt()
    {
        await ImportAsync(InvoiceSamples.NfseAbrasf(number: 7, total: "1000.00", iss: "50.00", retained: "1"));
        await ImportAsync(InvoiceSamples.Ofx(("20261120", "950.00", "A1", "TED RECEBIDA")));

        (await RunAsync()).CustomerReceipts.Should().Be(1);
    }

    [Fact]
    public async Task CreditNetOfIss_DoesNotMatchWhenTheIssWasNotRetained()
    {
        await ImportAsync(InvoiceSamples.NfseAbrasf(number: 7, total: "1000.00", iss: "50.00", retained: "2"));
        await ImportAsync(InvoiceSamples.Ofx(("20261120", "950.00", "A1", "TED RECEBIDA")));

        (await RunAsync()).CustomerReceipts.Should().Be(0);
    }

    [Fact]
    public async Task DebitEqualToAnIncomingInvoice_IsASupplierPayment()
    {
        await ImportAsync(InvoiceSamples.Nfe(number: 9, issuerCnpj: InvoiceSamples.OtherCnpj, recipientCnpj: InvoiceSamples.CompanyCnpj, total: "800.00"));
        await ImportAsync(InvoiceSamples.Ofx(("20261118", "-800.00", "A1", "PAGAMENTO BOLETO")));

        var summary = await RunAsync();

        summary.SupplierPayments.Should().Be(1);
        var journal = _journal.Stored.Single();
        (journal.DebitAccount, journal.CreditAccount).Should().Be((FakeAccountingTablesProvider.Suppliers, FakeAccountingTablesProvider.Bank));
        journal.Description.Should().Be("Pagamento da nota nº 9 - Emitente Ltda");
    }

    [Fact]
    public async Task EachInvoiceIsMatchedOnlyOnce_TheClosestDateWins()
    {
        await ImportAsync(InvoiceSamples.Nfe(number: 1, total: "100.00", issuedAt: "2026-11-02T10:00:00-03:00"));
        await ImportAsync(InvoiceSamples.Nfe(number: 2, total: "100.00", issuedAt: "2026-11-20T10:00:00-03:00"));
        await ImportAsync(InvoiceSamples.Ofx(("20261121", "100.00", "A1", "PIX UM"), ("20261122", "100.00", "A2", "PIX DOIS"), ("20261123", "100.00", "A3", "PIX TRES")));

        var summary = await RunAsync();

        summary.CustomerReceipts.Should().Be(2);
        summary.Unclassified.Should().Be(1);
        Entry("PIX UM").InvoiceId.Should().Be(_invoices.Stored.Single(invoice => invoice.Number == "2").Id);
        Entry("PIX DOIS").InvoiceId.Should().Be(_invoices.Stored.Single(invoice => invoice.Number == "1").Id);
        Entry("PIX TRES").Classification.Should().Be(StatementClassification.None);
    }

    [Fact]
    public async Task ReceiptOnlyMatchesOutgoingAndPaymentOnlyMatchesIncoming()
    {
        await ImportAsync(InvoiceSamples.Nfe(number: 1, total: "100.00"));
        await ImportAsync(InvoiceSamples.Ofx(("20261121", "-100.00", "A1", "SAIDA IGUAL A NOTA DE SAIDA")));

        (await RunAsync()).SupplierPayments.Should().Be(0);
    }

    [Fact]
    public async Task Rules_ClassifyByKeywordIgnoringAccentsCaseAndDirection()
    {
        await ImportAsync(InvoiceSamples.Ofx(
            ("20261105", "-12.00", "A1", "Tarifa Mensal Pacote"),
            ("20261106", "-900.00", "A2", "PAGAMENTO ALUGUEL NOVEMBRO"),
            ("20261107", "50.00", "A3", "ALUGUEL RECEBIDO")));

        var summary = await RunAsync();

        summary.ByRule.Should().Be(2);
        summary.Unclassified.Should().Be(1);
        Entry("Tarifa").Category.Should().Be("TARIFA");
        Entry("Tarifa").AccountCode.Should().Be(FakeAccountingTablesProvider.BankFees);
        Entry("ALUGUEL NOVEMBRO").AccountCode.Should().Be(FakeAccountingTablesProvider.Rent);
        Entry("ALUGUEL RECEBIDO").Classification.Should().Be(StatementClassification.None);
        var fee = _journal.Stored.Single(entry => entry.Amount == 12m);
        (fee.DebitAccount, fee.CreditAccount).Should().Be((FakeAccountingTablesProvider.BankFees, FakeAccountingTablesProvider.Bank));
        fee.Description.Should().Be("TARIFA: Tarifa Mensal Pacote");
    }

    [Fact]
    public async Task Rules_LongestKeywordWinsAndKeywordsMustStartAWord()
    {
        await ImportAsync(InvoiceSamples.Ofx(
            ("20261105", "-12.00", "A1", "TARIFA ESPECIAL CONTA"),
            ("20261106", "-30.00", "A2", "PAGAMENTO DE TODAS AS CONTAS")));
        _tables.Tables = _tables.Tables with { Rules = [.. _tables.Tables.Rules, new ClassificationRule("DAS", RuleDirection.Debit, FakeAccountingTablesProvider.BankFees)] };

        await RunAsync();

        Entry("TARIFA ESPECIAL").AccountCode.Should().Be(FakeAccountingTablesProvider.Rent);
        Entry("TODAS").Classification.Should().Be(StatementClassification.None);
    }

    [Fact]
    public async Task InvoiceMatchWinsOverRules()
    {
        await ImportAsync(InvoiceSamples.Nfe(number: 5, issuerCnpj: InvoiceSamples.OtherCnpj, recipientCnpj: InvoiceSamples.CompanyCnpj, total: "300.00"));
        await ImportAsync(InvoiceSamples.Ofx(("20261118", "-300.00", "A1", "PAGAMENTO ALUGUEL")));

        await RunAsync();

        Entry("ALUGUEL").Classification.Should().Be(StatementClassification.SupplierPayment);
    }

    [Fact]
    public async Task Unclassified_RaiseOneMediumAccountingIssueEach()
    {
        await ImportAsync(InvoiceSamples.Ofx(("20261105", "-12.34", "A1", "TED PARA FULANO"), ("20261106", "99.00", "A2", "DEPOSITO MISTERIOSO")));

        var summary = await RunAsync();

        summary.Unclassified.Should().Be(2);
        summary.JournalEntries.Should().Be(0);
        var issues = _issues.Stored.Where(issue => issue.Code == StatementIssueCodes.Unclassified).ToList();
        issues.Should().HaveCount(2);
        issues.Should().OnlyContain(issue => issue.Area == IssueArea.Accounting && issue.Severity == IssueSeverity.Medium);
        issues.Select(issue => issue.Description).Should().Contain("SEM CLASSIFICACAO: 05/11/2026 · TED PARA FULANO · R$ 12,34 (débito).");
        Entry("TED").Category.Should().Be(ReconciliationService.UnclassifiedLabel);
    }

    [Fact]
    public async Task RunningAgain_DoesNotDuplicateJournalEntriesNorUnclassifiedIssues()
    {
        await ImportAsync(InvoiceSamples.Ofx(("20261105", "-12.00", "A1", "TARIFA"), ("20261106", "99.00", "A2", "MISTERIO")));

        await RunAsync();
        await RunAsync();
        var summary = await RunAsync();

        _journal.Stored.Should().ContainSingle();
        _issues.Stored.Count(issue => issue.Code == StatementIssueCodes.Unclassified).Should().Be(1);
        summary.JournalEntries.Should().Be(1);
    }

    [Fact]
    public async Task ClassifyingLater_RemovesTheStaleUnclassifiedIssueAndCreatesTheEntry()
    {
        await ImportAsync(InvoiceSamples.Ofx(("20261105", "-500.00", "A1", "CONDOMINIO")));
        await RunAsync();
        _issues.Stored.Should().ContainSingle(issue => issue.Code == StatementIssueCodes.Unclassified);

        _tables.Tables = _tables.Tables with { Rules = [.. _tables.Tables.Rules, new ClassificationRule("CONDOMINIO", RuleDirection.Debit, FakeAccountingTablesProvider.Rent)] };
        await RunAsync();

        _issues.Stored.Should().NotContain(issue => issue.Code == StatementIssueCodes.Unclassified);
        _journal.Stored.Should().ContainSingle();
    }

    [Fact]
    public async Task ReviewedJournalEntries_AreKeptAndNotRecreated()
    {
        await ImportAsync(InvoiceSamples.Ofx(("20261105", "-12.00", "A1", "TARIFA")));
        await RunAsync();
        var id = _journal.Stored.Single().Id;

        await _reconciliation.ConfirmAsync(id, true);
        var summary = await RunAsync();

        _journal.Stored.Should().ContainSingle().Which.IsReviewed.Should().BeTrue();
        summary.KeptReviewed.Should().Be(1);
        summary.JournalEntries.Should().Be(1);
    }

    [Fact]
    public async Task Confirm_TogglesAndIgnoresUnknownEntries()
    {
        await ImportAsync(InvoiceSamples.Ofx(("20261105", "-12.00", "A1", "TARIFA")));
        await RunAsync();
        var id = _journal.Stored.Single().Id;

        await _reconciliation.ConfirmAsync(id, true);
        _journal.Stored.Single().IsReviewed.Should().BeTrue();
        await _reconciliation.ConfirmAsync(id, false);
        _journal.Stored.Single().IsReviewed.Should().BeFalse();
        await _reconciliation.ConfirmAsync(999, true);
    }

    [Fact]
    public async Task TrashedStatementDocuments_AreIgnoredByTheReconciliation()
    {
        var path = Path.Combine(_folder, "e.ofx");
        await File.WriteAllTextAsync(path, InvoiceSamples.Ofx(("20261105", "-12.00", "A1", "TARIFA")));
        var imported = (await _service.ImportAsync(_company, _period, [path])).Single();
        await _service.TrashAsync(imported.Document!.Id);

        var summary = await RunAsync();

        summary.Total.Should().Be(0);
        _journal.Stored.Should().BeEmpty();
    }

    [Fact]
    public async Task InvalidTables_AbortBeforeChangingAnything()
    {
        await ImportAsync(InvoiceSamples.Ofx(("20261105", "-12.00", "A1", "TARIFA")));
        _tables.FailWith = new AccountingTablesException("tabela quebrada");

        var action = RunAsync;

        await action.Should().ThrowAsync<AccountingTablesException>();
        _statements.Stored.Single().Classification.Should().Be(StatementClassification.None);
        _journal.Stored.Should().BeEmpty();
    }

    [Fact]
    public async Task EmptyPeriod_ReturnsAnEmptySummary()
    {
        var summary = await RunAsync();

        summary.Should().Be(new ReconciliationSummary(0, 0, 0, 0, 0, 0, 0));
    }

    private async Task<StatementEntry> ImportUnknownAsync()
    {
        await ImportAsync(InvoiceSamples.Ofx(("20261110", "-90.00", "A1", "COMPRA AVULSA")));
        await RunAsync();
        return Entry("COMPRA AVULSA");
    }

    private Task<Core.Companies.SaveResult> ClassifyAsync(int entryId, string account = FakeAccountingTablesProvider.Rent) =>
        _reconciliation.ClassifyAsync(_company, _period, entryId, account);

    [Fact]
    public async Task Classify_ByHandCreatesTheEntryAndSettlesTheIssue()
    {
        var movement = await ImportUnknownAsync();
        _issues.Stored.Should().ContainSingle().Which.StatementEntryId.Should().Be(movement.Id);

        var result = await ClassifyAsync(movement.Id);

        result.IsSuccess.Should().BeTrue();
        var stored = Entry("COMPRA AVULSA");
        (stored.Classification, stored.Category, stored.AccountCode).Should().Be((StatementClassification.Manual, "Aluguel", FakeAccountingTablesProvider.Rent));
        var journal = _journal.Stored.Should().ContainSingle().Subject;
        (journal.DebitAccount, journal.CreditAccount, journal.Amount).Should().Be((FakeAccountingTablesProvider.Rent, FakeAccountingTablesProvider.Bank, 90m));
        _issues.Stored.Should().BeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData("9.9.9")]
    [InlineData(FakeAccountingTablesProvider.Bank)]
    public async Task Classify_RefusesAccountsThatCannotBeUsed(string account)
    {
        var movement = await ImportUnknownAsync();

        var result = await ClassifyAsync(movement.Id, account);

        result.Errors.Should().ContainSingle().Which.Field.Should().Be(nameof(StatementEntry.AccountCode));
        _journal.Stored.Should().BeEmpty();
    }

    [Fact]
    public async Task Run_KeepsWhatWasClassifiedByHand()
    {
        var movement = await ImportUnknownAsync();
        await ClassifyAsync(movement.Id);

        var summary = await RunAsync();

        summary.Unclassified.Should().Be(0);
        Entry("COMPRA AVULSA").Classification.Should().Be(StatementClassification.Manual);
        _journal.Stored.Should().ContainSingle();
        _issues.Stored.Should().BeEmpty();
    }

    [Fact]
    public async Task Unclassify_RemovesTheEntryAndRaisesTheIssueAgain()
    {
        var movement = await ImportUnknownAsync();
        await ClassifyAsync(movement.Id);

        var result = await _reconciliation.UnclassifyAsync(_period, movement.Id);

        result.IsSuccess.Should().BeTrue();
        Entry("COMPRA AVULSA").Classification.Should().Be(StatementClassification.None);
        _journal.Stored.Should().BeEmpty();
        _issues.Stored.Should().ContainSingle();
    }

    [Fact]
    public async Task Classify_AndUnclassifyRefuseWhileTheEntryIsConfirmed()
    {
        var movement = await ImportUnknownAsync();
        await ClassifyAsync(movement.Id);
        await _reconciliation.ConfirmAsync(_journal.Stored.Single().Id, true);

        var classified = await ClassifyAsync(movement.Id, FakeAccountingTablesProvider.BankFees);
        var unclassified = await _reconciliation.UnclassifyAsync(_period, movement.Id);

        classified.Errors.Should().ContainSingle().Which.Message.Should().Contain("confirmado");
        unclassified.IsSuccess.Should().BeFalse();
        Entry("COMPRA AVULSA").AccountCode.Should().Be(FakeAccountingTablesProvider.Rent);
    }

    [Theory]
    [InlineData(true, "")]
    [InlineData(false, "Falar com o cliente")]
    public async Task Run_DoesNotRepeatAnIssueThatWasAlreadyHandled(bool isReviewed, string note)
    {
        await ImportUnknownAsync();
        var issue = (await _issues.ListAsync(_period.Id)).Single();
        issue.IsReviewed = isReviewed;
        issue.Note = note;
        await _issues.UpdateAsync(issue);

        await RunAsync();

        _issues.Stored.Should().ContainSingle().Which.Note.Should().Be(note);
    }

    [Fact]
    public async Task Edit_MarksTheEntryAsAdjustedAndRunDoesNotDuplicateIt()
    {
        await ImportAsync(InvoiceSamples.Ofx(("20261105", "-25.00", "A1", "TARIFA MENSAL")));
        await RunAsync();
        var original = _journal.Stored.Single();

        var result = await _reconciliation.EditAsync(original.Id, FakeAccountingTablesProvider.Rent, FakeAccountingTablesProvider.Bank, " Tarifa do mês ", "conferido");
        await RunAsync();

        result.IsSuccess.Should().BeTrue();
        var entry = _journal.Stored.Should().ContainSingle().Subject;
        (entry.DebitAccount, entry.Description, entry.Note, entry.IsSuggested).Should().Be((FakeAccountingTablesProvider.Rent, "Tarifa do mês", "conferido", false));
    }

    [Fact]
    public async Task Edit_WithoutChangesKeepsTheSuggestion()
    {
        await ImportAsync(InvoiceSamples.Ofx(("20261105", "-25.00", "A1", "TARIFA MENSAL")));
        await RunAsync();
        var original = _journal.Stored.Single();

        await _reconciliation.EditAsync(original.Id, original.DebitAccount, original.CreditAccount, original.Description, original.Note);

        _journal.Stored.Single().IsSuggested.Should().BeTrue();
    }

    [Theory]
    [InlineData("", FakeAccountingTablesProvider.Bank, "x", nameof(JournalEntry.DebitAccount))]
    [InlineData(FakeAccountingTablesProvider.Rent, "9.9.9", "x", nameof(JournalEntry.CreditAccount))]
    [InlineData(FakeAccountingTablesProvider.Bank, FakeAccountingTablesProvider.Bank, "x", nameof(JournalEntry.CreditAccount))]
    [InlineData(FakeAccountingTablesProvider.Rent, FakeAccountingTablesProvider.Bank, " ", nameof(JournalEntry.Description))]
    public async Task Edit_ValidatesAccountsAndDescription(string debit, string credit, string description, string field)
    {
        await ImportAsync(InvoiceSamples.Ofx(("20261105", "-25.00", "A1", "TARIFA MENSAL")));
        await RunAsync();

        var result = await _reconciliation.EditAsync(_journal.Stored.Single().Id, debit, credit, description, string.Empty);

        result.Errors.Should().ContainSingle().Which.Field.Should().Be(field);
        _journal.Stored.Single().IsSuggested.Should().BeTrue();
    }

    [Fact]
    public async Task Restore_BringsTheSuggestionBack()
    {
        await ImportAsync(InvoiceSamples.Ofx(("20261105", "-25.00", "A1", "TARIFA MENSAL")));
        await RunAsync();
        await _reconciliation.EditAsync(_journal.Stored.Single().Id, FakeAccountingTablesProvider.Rent, FakeAccountingTablesProvider.Bank, "Outro", string.Empty);

        var result = await _reconciliation.RestoreAsync(_company, _period, _journal.Stored.Single().Id);

        result.IsSuccess.Should().BeTrue();
        var entry = _journal.Stored.Should().ContainSingle().Subject;
        (entry.DebitAccount, entry.IsSuggested).Should().Be((FakeAccountingTablesProvider.BankFees, true));
    }

    [Fact]
    public async Task Run_UsesTheBankAccountOfTheCompany()
    {
        _company.BankAccountCode = FakeAccountingTablesProvider.Customers;
        await ImportAsync(InvoiceSamples.Ofx(("20261105", "-25.00", "A1", "TARIFA MENSAL")));

        await RunAsync();

        _journal.Stored.Single().CreditAccount.Should().Be(FakeAccountingTablesProvider.Customers);
    }

    [Fact]
    public async Task Run_StopsWhenTheCompanyBankAccountCannotBeUsed()
    {
        _company.BankAccountCode = "9.9.9";
        await ImportAsync(InvoiceSamples.Ofx(("20261105", "-25.00", "A1", "TARIFA MENSAL")));

        var run = async () => await RunAsync();

        await run.Should().ThrowAsync<AccountingTablesException>().WithMessage("*cadastro da empresa*");
        _journal.Stored.Should().BeEmpty();
    }

    [Fact]
    public async Task Move_IsRefusedWhileThereIsManualWork()
    {
        var movement = await ImportUnknownAsync();
        var statementService = new StatementService(_statements, _journal, _issues, _documents, _storage, new FixedTimeProvider(Now));
        var document = (await _documents.ListAsync(_period.Id, trashedOnly: false)).Single();
        var free = await statementService.CheckMoveAsync(document);
        await ClassifyAsync(movement.Id);
        var classified = await statementService.CheckMoveAsync(document);
        await _reconciliation.EditAsync(_journal.Stored.Single().Id, FakeAccountingTablesProvider.Rent, FakeAccountingTablesProvider.Bank, "Ajuste", string.Empty);
        var adjusted = await statementService.CheckMoveAsync(document);

        free.Should().BeNull();
        classified.Should().Contain("classificado(s) à mão");
        adjusted.Should().Contain("ajustado(s) à mão");
    }

    [Fact]
    public async Task Classify_SettlesAnIssueRecordedBeforeItKnewTheMovement()
    {
        var movement = await ImportUnknownAsync();
        var issue = (await _issues.ListAsync(_period.Id)).Single();
        issue.StatementEntryId = null;
        await _issues.UpdateAsync(issue);

        await ClassifyAsync(movement.Id);

        _issues.Stored.Should().BeEmpty();
    }

    private async Task<Period> AddPeriodAsync(int month)
    {
        var period = new Period { CompanyId = _company.Id, YearMonth = new YearMonth(2026, month) };
        await _periods.AddAsync(period);
        return period;
    }

    private async Task ImportAsync(Period period, string content)
    {
        var path = Path.Combine(_folder, $"arquivo{++_fileCounter}.{(content.StartsWith("OFX", StringComparison.Ordinal) ? "ofx" : "xml")}");
        await File.WriteAllTextAsync(path, content);
        await _service.ImportAsync(_company, period, [path]);
    }

    [Fact]
    public async Task PaymentOfAnInvoiceFromThePreviousMonth_IsMatched()
    {
        var october = await AddPeriodAsync(10);
        var november = await AddPeriodAsync(11);
        await ImportAsync(october, InvoiceSamples.Nfe(number: 5, total: "700.00", issuedAt: "2026-10-28T10:00:00-03:00"));
        await ImportAsync(november, InvoiceSamples.Ofx(("20261103", "700.00", "A1", "PIX RECEBIDO CLIENTE")));

        var summary = await _reconciliation.RunAsync(_company, november);

        summary.CustomerReceipts.Should().Be(1);
        Entry("PIX RECEBIDO").InvoiceId.Should().Be(_invoices.Stored.Single().Id);
        _journal.Stored.Single().Description.Should().Be("Recebimento da nota nº 5 - Destinatario Ltda");
    }

    [Fact]
    public async Task InvoiceAlreadyPaidInItsOwnMonth_IsNotMatchedAgain()
    {
        var october = await AddPeriodAsync(10);
        var november = await AddPeriodAsync(11);
        await ImportAsync(october, InvoiceSamples.Nfe(number: 5, total: "700.00", issuedAt: "2026-10-05T10:00:00-03:00"));
        await ImportAsync(october, InvoiceSamples.Ofx(("20261010", "700.00", "A1", "PIX OUTUBRO")));
        await _reconciliation.RunAsync(_company, october);
        await ImportAsync(november, InvoiceSamples.Ofx(("20261103", "700.00", "B1", "PIX NOVEMBRO")));

        var summary = await _reconciliation.RunAsync(_company, november);

        summary.CustomerReceipts.Should().Be(0);
        Entry("PIX NOVEMBRO").Classification.Should().Be(StatementClassification.None);
    }

    [Fact]
    public async Task InvoiceOlderThanTheWindow_IsNotMatched()
    {
        var july = await AddPeriodAsync(7);
        var november = await AddPeriodAsync(11);
        await ImportAsync(july, InvoiceSamples.Nfe(number: 5, total: "700.00", issuedAt: "2026-07-05T10:00:00-03:00"));
        await ImportAsync(november, InvoiceSamples.Ofx(("20261103", "700.00", "A1", "PIX RECEBIDO CLIENTE")));

        var summary = await _reconciliation.RunAsync(_company, november);

        summary.CustomerReceipts.Should().Be(0);
    }

    [Fact]
    public async Task Run_RecordsTheReconciliationInTheHistory()
    {
        await ImportAsync(InvoiceSamples.Ofx(("20261103", "-10.00", "A1", "TARIFA")));

        await RunAsync();

        var run = _runs.Stored.Last();
        (run.Kind, run.PeriodId, run.IsSuccess, run.Origin).Should().Be((RunKind.Reconciliation, _period.Id, true, RunOrigin.User));
        run.Message.Should().StartWith("Conciliação: 1 movimento(s)");
    }
}
