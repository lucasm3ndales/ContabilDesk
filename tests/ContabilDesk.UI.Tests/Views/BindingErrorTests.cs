using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Logging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AwesomeAssertions;
using ContabilDesk.UI.ViewModels;
using ContabilDesk.UI.Views;

namespace ContabilDesk.UI.Tests.Views;

public class BindingErrorTests
{
    private readonly TestContext _context = new();

    private sealed class CapturingSink : ILogSink
    {
        public List<string> Errors { get; } = [];

        public bool IsEnabled(LogEventLevel level, string area) => area == LogArea.Binding && level >= LogEventLevel.Warning;

        public void Log(LogEventLevel level, string area, object? source, string messageTemplate)
        {
            Errors.Add(messageTemplate);
        }

        public void Log(LogEventLevel level, string area, object? source, string messageTemplate, params object?[] propertyValues)
        {
            Errors.Add(messageTemplate + " | " + string.Join(" | ", propertyValues.Select(value => value?.ToString())));
        }
    }

    [AvaloniaFact]
    public async Task CompaniesAndFormNavigation_ProducesNoBindingErrors()
    {
        var sink = new CapturingSink();
        var previous = Logger.Sink;
        Logger.Sink = sink;

        try
        {
            var company = await _context.AddCompanyAsync();
            var window = new MainWindow { DataContext = _context.MainWindow };
            window.Show();
            await _context.MainWindow.StartAsync();
            Dispatcher.UIThread.RunJobs();

            _context.Companies.NewCompanyCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();
            await _context.Companies.BackCommand.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();

            await _context.Selection.SelectCompanyAsync(company);
            await _context.MainWindow.NavigateAsync(PageKeys.Period, "Competência");
            Dispatcher.UIThread.RunJobs();
            await _context.MainWindow.NavigateAsync(PageKeys.Invoices, "Notas fiscais");
            Dispatcher.UIThread.RunJobs();
            await _context.MainWindow.NavigateAsync(PageKeys.Statement, "Extrato bancário");
            Dispatcher.UIThread.RunJobs();
            await _context.MainWindow.NavigateAsync(PageKeys.Journal, "Lançamentos");
            Dispatcher.UIThread.RunJobs();
            await _context.MainWindow.NavigateAsync(PageKeys.Payroll, "Folha");
            Dispatcher.UIThread.RunJobs();
            await _context.MainWindow.NavigateAsync(PageKeys.Issues, "Pendências");
            Dispatcher.UIThread.RunJobs();
            await _context.MainWindow.NavigateAsync(PageKeys.Obligations, "Obrigações");
            Dispatcher.UIThread.RunJobs();
            _context.ObligationsPage.Rows[0].OpenCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();
            _context.ObligationsPage.Form!.SelectedStatus = ObligationStatusOption.Choices[1];
            Dispatcher.UIThread.RunJobs();
            _context.ObligationsPage.Form.Note = "conferido";
            _context.Dialogs.ConfirmAnswer = true;
            await _context.ObligationsPage.BackCommand.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();
            await _context.MainWindow.NavigateAsync(PageKeys.History, "Histórico e lixeira");
            Dispatcher.UIThread.RunJobs();
            var historyTabs = window.GetVisualDescendants().OfType<TabControl>().Single();
            historyTabs.SelectedIndex = 1;
            Dispatcher.UIThread.RunJobs();
            await _context.Notifications.PublishAsync(ContabilDesk.Core.Entities.NotificationKind.Info, "Aviso", "mensagem");
            Dispatcher.UIThread.RunJobs();
            await _context.MainWindow.NavigateAsync(PageKeys.Settings, "Configurações");
            Dispatcher.UIThread.RunJobs();
            var tabs = window.GetVisualDescendants().OfType<TabControl>().Single();

            for (var index = 0; index < tabs.ItemCount; index++)
            {
                tabs.SelectedIndex = index;
                Dispatcher.UIThread.RunJobs();
            }

            _context.Preferences.NewAccountCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();
            await _context.Preferences.BackCommand.ExecuteAsync(null);
            _context.Preferences.NewRuleCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();
            await _context.Preferences.BackCommand.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();
            await _context.MainWindow.NavigateAsync(PageKeys.Companies, "Empresas");
            Dispatcher.UIThread.RunJobs();
        }
        finally
        {
            Logger.Sink = previous;
        }

        sink.Errors.Should().BeEmpty();
    }
}
