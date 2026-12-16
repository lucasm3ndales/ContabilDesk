using System.Runtime.CompilerServices;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AwesomeAssertions;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Periods;
using ContabilDesk.Tests.Shared;
using ContabilDesk.UI.ViewModels;
using ContabilDesk.UI.Views;

namespace ContabilDesk.UI.Tests.Views;

public sealed class MemoryLeakTests : IDisposable
{
    private const int Cycles = 40;

    private readonly TestContext _context = new();
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"contabildesk-leak-{Guid.NewGuid():N}");

    public MemoryLeakTests()
    {
        Directory.CreateDirectory(_folder);
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private static void CollectEverything()
    {
        for (var attempt = 0; attempt < 4; attempt++)
        {
            Dispatcher.UIThread.RunJobs();
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Track<T>(Window window, List<WeakReference> references) where T : Control
    {
        foreach (var control in window.GetVisualDescendants().OfType<T>())
        {
            if (!references.Any(reference => ReferenceEquals(reference.Target, control)))
            {
                references.Add(new WeakReference(control));
            }
        }
    }

    [AvaloniaFact]
    public async Task NavigatingBetweenPagesManyTimes_DoesNotKeepOldViewsAlive()
    {
        var company = await _context.AddCompanyAsync();
        var window = new MainWindow { DataContext = _context.MainWindow };
        window.Show();
        await _context.MainWindow.StartAsync();
        await _context.Selection.SelectCompanyAsync(company);
        var path = Path.Combine(_folder, "nota.xml");
        await File.WriteAllTextAsync(path, InvoiceSamples.Nfe());
        await _context.MainWindow.NavigateAsync(PageKeys.Period, "Competência");
        await _context.Documents.AddFilesAsync([path]);

        var views = new List<WeakReference>();

        for (var cycle = 0; cycle < Cycles; cycle++)
        {
            await _context.MainWindow.NavigateAsync(PageKeys.Period, "Competência");
            Dispatcher.UIThread.RunJobs();
            Track<DocumentsView>(window, views);
            await _context.MainWindow.NavigateAsync(PageKeys.Invoices, "Notas fiscais");
            Dispatcher.UIThread.RunJobs();
            Track<InvoicesView>(window, views);
            await _context.MainWindow.NavigateAsync(PageKeys.Statement, "Extrato bancário");
            Dispatcher.UIThread.RunJobs();
            Track<StatementView>(window, views);
            await _context.MainWindow.NavigateAsync(PageKeys.Journal, "Lançamentos");
            Dispatcher.UIThread.RunJobs();
            Track<JournalView>(window, views);
            await _context.MainWindow.NavigateAsync(PageKeys.Payroll, "Folha");
            Dispatcher.UIThread.RunJobs();
            Track<PayrollView>(window, views);
            await _context.MainWindow.NavigateAsync(PageKeys.Settings, "Configurações");
            Dispatcher.UIThread.RunJobs();
            Track<SettingsView>(window, views);
            await _context.MainWindow.NavigateAsync(PageKeys.Obligations, "Obrigações");
            Dispatcher.UIThread.RunJobs();
            Track<ObligationsView>(window, views);
            await _context.MainWindow.NavigateAsync(PageKeys.History, "Histórico e lixeira");
            Dispatcher.UIThread.RunJobs();
            Track<HistoryView>(window, views);
            await _context.MainWindow.NavigateAsync(PageKeys.Companies, "Empresas");
            Dispatcher.UIThread.RunJobs();
            _context.Companies.NewCompanyCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();
            await _context.Companies.BackCommand.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();
        }

        await _context.MainWindow.NavigateAsync(PageKeys.Period, "Competência");
        Dispatcher.UIThread.RunJobs();
        CollectEverything();

        views.Count.Should().BeGreaterThanOrEqualTo(Cycles);
        views.Count(reference => reference.IsAlive).Should().BeLessThanOrEqualTo(3, "views de páginas já fechadas não podem ficar presas na memória");
    }

    [AvaloniaFact]
    public async Task ManyNotificationsAndPanelToggles_KeepTheListBoundedAndReleaseItems()
    {
        var window = new MainWindow { DataContext = _context.MainWindow };
        window.Show();
        await _context.MainWindow.StartAsync();
        var center = _context.NotificationCenter;
        center.ToastDuration = TimeSpan.FromMilliseconds(1);

        for (var index = 0; index < 400; index++)
        {
            await _context.Notifications.PublishAsync(NotificationKind.Info, $"Aviso {index}", "mensagem");

            if (index % 20 == 0)
            {
                center.ToggleCommand.Execute(null);
                Dispatcher.UIThread.RunJobs();
                center.CloseCommand.Execute(null);
                Dispatcher.UIThread.RunJobs();
            }
        }

        await Task.Delay(50, Xunit.TestContext.Current.CancellationToken);
        Dispatcher.UIThread.RunJobs();

        center.Items.Count.Should().BeLessThanOrEqualTo(200);
        _context.NotificationRepository.Stored.Count.Should().BeLessThanOrEqualTo(200);
    }

    [AvaloniaFact]
    public async Task ManyImportsAndRefreshes_DoNotGrowTheManagedHeapWithoutBound()
    {
        var company = await _context.AddCompanyAsync();
        var window = new MainWindow { DataContext = _context.MainWindow };
        window.Show();
        await _context.MainWindow.StartAsync();
        await _context.Selection.SelectCompanyAsync(company);
        await _context.MainWindow.NavigateAsync(PageKeys.Period, "Competência");

        for (var index = 0; index < 5; index++)
        {
            await _context.Documents.RefreshAsync();
            Dispatcher.UIThread.RunJobs();
        }

        CollectEverything();
        var before = GC.GetTotalMemory(forceFullCollection: true);

        for (var cycle = 0; cycle < 300; cycle++)
        {
            await _context.Documents.RefreshAsync();
            await _context.Invoices.RefreshAsync();
            await _context.SelectionBar.RefreshAsync();
            await _context.Selection.SelectPeriodAsync(new YearMonth(2026, cycle % 12 + 1));
            Dispatcher.UIThread.RunJobs();
        }

        await _context.Selection.SelectPeriodAsync(new YearMonth(2026, 11));
        CollectEverything();
        var after = GC.GetTotalMemory(forceFullCollection: true);

        (after - before).Should().BeLessThan(8 * 1024 * 1024, "300 trocas de competência não devem acumular memória");
    }
}
