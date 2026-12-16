using AwesomeAssertions;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Obligations;
using ContabilDesk.UI.ViewModels;

namespace ContabilDesk.UI.Tests.ViewModels;

public sealed class ObligationsViewModelTests : IDisposable
{
    private readonly TestContext _context = new();
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"contabildesk-obligationsvm-{Guid.NewGuid():N}");

    public ObligationsViewModelTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private ObligationsViewModel Page => _context.ObligationsPage;

    private async Task OpenAsync()
    {
        var company = await _context.AddCompanyAsync();
        await _context.Selection.InitializeAsync();
        await _context.Selection.SelectCompanyAsync(company);
        await Page.ActivateAsync();
    }

    private ObligationRowViewModel Row(string name) => Page.Rows.Single(row => row.Name == name);

    [Fact]
    public async Task Activate_ListsTheObligationsAndTheSummary()
    {
        await OpenAsync();

        Page.Rows.Select(row => row.Name).Should().Equal("PGDAS-D", "eSocial");
        Page.Summary.Should().Be("2 obrigação(ões) · 0 entregue(s) · 2 pendente(s)");
        Page.ShowExampleNotice.Should().BeFalse();
    }

    [Fact]
    public async Task ExampleList_ShowsAWarning()
    {
        _context.ObligationCatalog.Catalog = _context.ObligationCatalog.Catalog with { IsExample = true };

        await OpenAsync();

        Page.ShowExampleNotice.Should().BeTrue();
    }

    [Fact]
    public async Task ToggleAndStatusFilter_UpdateTheList()
    {
        await OpenAsync();

        await Row("eSocial").ToggleCommand.ExecuteAsync(null);
        Page.SelectedStatusFilter = ObligationStatusOption.Filter[1];
        await Page.RefreshAsync();

        Page.Rows.Select(row => row.Name).Should().Equal("PGDAS-D");
        Page.Summary.Should().Contain("1 entregue(s)");
    }

    [Fact]
    public async Task Save_AttachesTheReceiptClosesTheFormAndNotifies()
    {
        await OpenAsync();
        var receipt = Path.Combine(_folder, "das.pdf");
        File.WriteAllText(receipt, "%PDF-recibo");
        _context.FilePicker.AttachmentAnswer = receipt;
        Row("PGDAS-D").OpenCommand.Execute(null);

        Page.Form!.SelectedStatus = ObligationStatusOption.Choices[1];
        await Page.AttachReceiptCommand.ExecuteAsync(null);
        var preview = (Page.Form.ReceiptText, Page.Form.DeliveredAt);
        await Page.SaveCommand.ExecuteAsync(null);

        preview.Should().Be(("das.pdf", TestContext.Now.Date));
        Page.IsListing.Should().BeTrue();
        Row("PGDAS-D").ReceiptName.Should().Be("das.pdf");
        _context.NotificationRepository.Stored.Should().ContainSingle(item => item.Title == "Obrigação atualizada");

        await Row("PGDAS-D").OpenReceiptCommand.ExecuteAsync(null);
        _context.Launcher.Opened.Should().ContainSingle().Which.Should().EndWith("das.pdf");
    }

    [Fact]
    public async Task Save_KeepsTheFormOpenWithTheErrorUnderTheDate()
    {
        await OpenAsync();
        Row("PGDAS-D").OpenCommand.Execute(null);
        Page.Form!.SelectedStatus = ObligationStatusOption.Choices[1];
        Page.Form.DeliveredAt = null;

        await Page.SaveCommand.ExecuteAsync(null);

        Page.IsEditing.Should().BeTrue();
        Page.Form.DeliveredAtError.Should().Be("Informe a data da entrega.");
    }

    [Fact]
    public async Task Back_AsksBeforeDiscardingChanges()
    {
        await OpenAsync();
        Row("PGDAS-D").OpenCommand.Execute(null);
        Page.Form!.Note = "algo";
        _context.Dialogs.ConfirmAnswer = false;

        await Page.BackCommand.ExecuteAsync(null);
        var stayed = Page.IsEditing;
        _context.Dialogs.ConfirmAnswer = true;
        await Page.BackCommand.ExecuteAsync(null);

        stayed.Should().BeTrue();
        Page.IsListing.Should().BeTrue();
    }

    [Fact]
    public async Task DatabaseFailure_ShowsAModalAndKeepsTheForm()
    {
        await OpenAsync();
        Row("PGDAS-D").OpenCommand.Execute(null);
        Page.Form!.Note = "algo";
        _context.ObligationRepository.FailWith = new InvalidOperationException("banco");

        await Page.SaveCommand.ExecuteAsync(null);

        _context.Dialogs.Errors.Should().ContainSingle();
        Page.IsEditing.Should().BeTrue();
    }

    [Fact]
    public async Task BadList_ShowsWhatToFix()
    {
        _context.ObligationCatalog.FailWith = new ObligationCatalogException("obligations.json: arquivo inválido.");

        await OpenAsync();

        _context.Dialogs.Errors.Should().ContainSingle().Which.ToString().Should().Contain("arquivo inválido");
    }

    [Fact]
    public async Task Import_AsksFirstAndUsesTheChosenFile()
    {
        await OpenAsync();
        _context.FilePicker.ParametersAnswer = ["/lista.json"];
        _context.Dialogs.ConfirmAnswer = false;

        await Page.ImportCatalogCommand.ExecuteAsync(null);
        var refused = _context.ObligationCatalog.Imported;
        _context.Dialogs.ConfirmAnswer = true;
        await Page.ImportCatalogCommand.ExecuteAsync(null);

        refused.Should().BeNull();
        _context.ObligationCatalog.Imported.Should().Be("/lista.json");
    }
}
