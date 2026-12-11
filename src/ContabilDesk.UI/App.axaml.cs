using System.Diagnostics;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using ContabilDesk.Data;
using ContabilDesk.UI.Services;
using ContabilDesk.UI.ViewModels;
using ContabilDesk.UI.Views;
using Microsoft.Extensions.DependencyInjection;

namespace ContabilDesk.UI;

public partial class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var databasePath = DatabaseLocation.DefaultPath();
            var provider = Composition.Build(databasePath);
            Composition.Initialize(provider, databasePath);

            var viewModel = provider.GetRequiredService<MainWindowViewModel>();
            desktop.MainWindow = new MainWindow { DataContext = viewModel };

            var dialogs = provider.GetRequiredService<IDialogService>();
            Dispatcher.UIThread.UnhandledException += (_, args) =>
            {
                args.Handled = true;
                Report(dialogs, args.Exception);
            };

            viewModel.StartAsync().ContinueWith(
                task => Report(dialogs, task.Exception!),
                CancellationToken.None,
                TaskContinuationOptions.OnlyOnFaulted,
                TaskScheduler.Default);
        }

        base.OnFrameworkInitializationCompleted();
    }

    private static void Report(IDialogService dialogs, Exception exception)
    {
        Trace.TraceError(exception.ToString());
        _ = dialogs.ShowErrorAsync(
            "Algo deu errado",
            "Ocorreu um erro inesperado. Tente novamente; se o problema continuar, feche e abra o aplicativo.");
    }
}
