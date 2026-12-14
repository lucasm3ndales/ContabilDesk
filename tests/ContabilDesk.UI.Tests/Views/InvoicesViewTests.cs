using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AwesomeAssertions;
using ContabilDesk.Tests.Shared;
using ContabilDesk.UI.Controls;
using ContabilDesk.UI.ViewModels;
using ContabilDesk.UI.Views;
using FluentAvalonia.UI.Controls;

namespace ContabilDesk.UI.Tests.Views;

public sealed class InvoicesViewTests : IDisposable
{
    private readonly TestContext _context = new();
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"contabildesk-invview-{Guid.NewGuid():N}");

    public InvoicesViewTests()
    {
        Directory.CreateDirectory(_folder);
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private async Task<MainWindow> ShowAsync(params string[] xmls)
    {
        var company = await _context.AddCompanyAsync();
        var window = new MainWindow { DataContext = _context.MainWindow };
        window.Show();
        await _context.MainWindow.StartAsync();
        await _context.Selection.SelectCompanyAsync(company);
        await _context.Documents.ActivateAsync();
        var index = 0;
        await _context.Documents.AddFilesAsync(xmls.Select(xml =>
        {
            var path = Path.Combine(_folder, $"n{++index}.xml");
            File.WriteAllText(path, xml);
            return path;
        }).ToList());
        _context.Documents.Deactivate();
        await _context.MainWindow.NavigateAsync(PageKeys.Invoices, "Notas fiscais");
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    private static List<Notice> PageNotices(Window window) =>
        window.GetVisualDescendants().OfType<InvoicesView>().Single().GetVisualDescendants().OfType<Notice>().Where(notice => notice.IsEffectivelyVisible).ToList();

    [AvaloniaFact]
    public async Task MenuItem_SelectsTheInvoicesPage()
    {
        var window = await ShowAsync();

        window.GetVisualDescendants().OfType<InvoicesView>().Should().ContainSingle();
        window.GetVisualDescendants().OfType<FANavigationView>().Single()
            .SelectedItem.Should().BeOfType<FANavigationViewItem>().Which.Tag.Should().Be(PageKeys.Invoices);
        window.GetVisualDescendants().OfType<InvoicesView>().Single().GetVisualDescendants().OfType<PageContainer>().Where(page => page.IsEffectivelyVisible).Should().ContainSingle();
    }

    [AvaloniaFact]
    public async Task WithoutInvoices_ShowsTheEmptyInfoNotice()
    {
        var window = await ShowAsync();

        var notice = PageNotices(window).Should().ContainSingle().Subject;
        notice.Kind.Should().Be(NoticeKind.Info);
        notice.Title.Should().Be("Nenhuma nota lida nesta competência");
    }

    [AvaloniaFact]
    public async Task WithInvoices_ShowsTheTableWithTheItemsActionAndNoNotice()
    {
        var window = await ShowAsync(InvoiceSamples.Nfe(number: 1), InvoiceSamples.Nfe(number: 2, issuerCnpj: InvoiceSamples.OtherCnpj, recipientCnpj: InvoiceSamples.CompanyCnpj));

        var grid = window.GetVisualDescendants().OfType<InvoicesView>().Single().GetVisualDescendants().OfType<DataGrid>().Single();
        grid.IsEffectivelyVisible.Should().BeTrue();
        grid.Columns.Select(column => column.Header).Should().Equal("Ações", "Operação", "Tipo", "Nº / série", "Emissão", "Emitente", "Destinatário", "Valor", "Impostos");
        PageNotices(window).Should().BeEmpty();
    }

    [AvaloniaFact]
    public async Task IssuesAppearAsWarningNoticeWithTheirDescriptions()
    {
        var window = await ShowAsync(InvoiceSamples.Nfe(number: 1, issuedAt: "2026-10-31T10:00:00-03:00"));

        var notice = PageNotices(window).Should().ContainSingle().Subject;
        notice.Kind.Should().Be(NoticeKind.Warning);
        notice.Title.Should().Be("1 pendência fiscal nesta competência");
        notice.Message.Should().Contain("fora da competência 11/2026");
    }
}
