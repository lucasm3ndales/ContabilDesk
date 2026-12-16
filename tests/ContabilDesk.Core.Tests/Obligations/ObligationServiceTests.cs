using AwesomeAssertions;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.History;
using ContabilDesk.Core.Obligations;
using ContabilDesk.Core.Periods;
using ContabilDesk.Tests.Shared;

namespace ContabilDesk.Core.Tests.Obligations;

public sealed class ObligationServiceTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 11, 10, 30, 0, TimeSpan.FromHours(-3));

    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"contabildesk-obligations-{Guid.NewGuid():N}");
    private readonly FakeObligationCatalogProvider _catalog = new();
    private readonly FakeObligationRepository _deliveries = new();
    private readonly FakeDocumentStorage _storage = new();
    private readonly FakeProcessingRunRepository _runs = new();
    private readonly ObligationService _service;
    private readonly Company _company = new() { Id = 1, Cnpj = InvoiceSamples.CompanyCnpj, LegalName = "Padaria", TaxRegime = TaxRegime.SimplesNacional };
    private readonly Period _november = new() { Id = 10, CompanyId = 1, YearMonth = new YearMonth(2026, 11) };

    public ObligationServiceTests()
    {
        Directory.CreateDirectory(_folder);
        var time = new FixedTimeProvider(Now);
        var history = new HistoryService(_runs, new FakePeriodRepository(), new FakeCompanyRepository(), new FakeDocumentRepository(), time);
        _service = new ObligationService(_catalog, _deliveries, _storage, history, time);
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private static ObligationChange Delivered(DateTime? date, string note = "", string? receipt = null) =>
        new(ObligationStatus.Delivered, date, note, receipt);

    private async Task<ObligationDelivery> FindAsync(string code) =>
        (await _service.ListAsync(_company, _november)).Items.Single(item => item.Code == code);

    [Fact]
    public async Task List_ShowsOnlyTheObligationsOfTheRegimeAllPending()
    {
        var checklist = await _service.ListAsync(_company, _november);

        checklist.Items.Select(item => item.Code).Should().Equal("pgdas-d", "esocial");
        checklist.Items.Should().OnlyContain(item => item.Status == ObligationStatus.Pending);
        _deliveries.Stored.Should().BeEmpty();
    }

    [Fact]
    public async Task List_AddsTheAnnualObligationOnlyInItsMonth()
    {
        var december = new Period { Id = 11, CompanyId = 1, YearMonth = new YearMonth(2026, 12) };

        var checklist = await _service.ListAsync(_company, december);

        checklist.Items.Select(item => item.Code).Should().Contain("defis");
    }

    [Fact]
    public async Task List_FollowsTheRegimeOfTheCompany()
    {
        _company.TaxRegime = TaxRegime.LucroReal;

        var checklist = await _service.ListAsync(_company, _november);

        checklist.Items.Select(item => item.Code).Should().Equal("ecf", "esocial");
    }

    [Fact]
    public async Task List_KeepsAFilledRecordEvenAfterTheRegimeChanges()
    {
        await _service.SaveAsync(_company, _november, "pgdas-d", Delivered(new DateTime(2026, 12, 10)));
        _company.TaxRegime = TaxRegime.LucroPresumido;

        var checklist = await _service.ListAsync(_company, _november);

        checklist.Items.Select(item => item.Name).Should().Contain("PGDAS-D");
    }

    [Fact]
    public async Task Save_StoresTheDateTheNoteTheReceiptAndTheHistory()
    {
        var receipt = Path.Combine(_folder, "das.pdf");
        await File.WriteAllTextAsync(receipt, "%PDF-recibo");

        var result = await _service.SaveAsync(_company, _november, "pgdas-d", Delivered(new DateTime(2026, 12, 10, 9, 0, 0), "  pago  ", receipt));

        result.IsSuccess.Should().BeTrue();
        var saved = await FindAsync("pgdas-d");
        (saved.Status, saved.DeliveredAt, saved.Note, saved.ReceiptName).Should()
            .Be((ObligationStatus.Delivered, new DateTime(2026, 12, 10), "pago", "das.pdf"));
        _storage.Contains(saved.ReceiptPath).Should().BeTrue();
        _service.LocateReceipt(saved).Should().EndWith(saved.ReceiptPath);
        _runs.Stored.Single().Message.Should().Be("PGDAS-D: entregue");
    }

    [Theory]
    [InlineData(null, "Informe a data da entrega.")]
    [InlineData("2026-12-12", "A data da entrega não pode ser futura.")]
    public async Task Save_RefusesADeliveryWithoutAValidDate(string? date, string message)
    {
        var result = await _service.SaveAsync(_company, _november, "pgdas-d", Delivered(date is null ? null : DateTime.Parse(date, System.Globalization.CultureInfo.InvariantCulture)));

        result.Errors.Should().ContainSingle().Which.Message.Should().Be(message);
        _deliveries.Stored.Should().BeEmpty();
    }

    [Fact]
    public async Task Save_RefusesALongNoteAndAMissingReceipt()
    {
        var result = await _service.SaveAsync(_company, _november, "pgdas-d", Delivered(new DateTime(2026, 12, 1), new string('a', 501), Path.Combine(_folder, "sumiu.pdf")));

        result.Errors.Select(error => error.Field).Should().Equal(nameof(ObligationDelivery.Note), nameof(ObligationDelivery.ReceiptName));
    }

    [Fact]
    public async Task Save_ClearsTheDateWhenItIsNoLongerDeliveredAndRemovesTheAttachmentOnRequest()
    {
        var receipt = Path.Combine(_folder, "das.pdf");
        await File.WriteAllTextAsync(receipt, "%PDF-recibo");
        await _service.SaveAsync(_company, _november, "pgdas-d", Delivered(new DateTime(2026, 12, 10), receipt: receipt));

        await _service.SaveAsync(_company, _november, "pgdas-d", new ObligationChange(ObligationStatus.NotApplicable, new DateTime(2026, 12, 10), "", RemovesReceipt: true));

        var saved = await FindAsync("pgdas-d");
        (saved.Status, saved.DeliveredAt, saved.ReceiptPath).Should().Be((ObligationStatus.NotApplicable, null, ""));
        _deliveries.Stored.Should().ContainSingle();
    }

    [Fact]
    public async Task Toggle_MarksTodayAndThenGoesBackToPending()
    {
        await _service.ToggleAsync(_company, _november, "esocial");
        var first = await FindAsync("esocial");
        await _service.ToggleAsync(_company, _november, "esocial");
        var second = await FindAsync("esocial");

        (first.Status, first.DeliveredAt).Should().Be((ObligationStatus.Delivered, Now.Date));
        (second.Status, second.DeliveredAt).Should().Be((ObligationStatus.Pending, null));
    }

    [Fact]
    public async Task Save_RefusesACodeThatIsNotInTheList()
    {
        var result = await _service.SaveAsync(_company, _november, "nao-existe", Delivered(new DateTime(2026, 12, 1)));

        result.IsSuccess.Should().BeFalse();
    }
}
