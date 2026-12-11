using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.Platform;
using Avalonia.Styling;
using ContabilDesk.UI.ViewModels;
using FluentAvalonia.UI.Controls;

namespace ContabilDesk.UI.Views;

public partial class MainWindow : Window
{
    private const string DarkIconUri = "avares://ContabilDesk.UI/Assets/icon-dark.png";
    private const string LightIconUri = "avares://ContabilDesk.UI/Assets/icon-light.png";

    private MainWindowViewModel? _observed;
    private WindowIcon? _darkIcon;
    private WindowIcon? _lightIcon;

    public MainWindow()
    {
        InitializeComponent();
        ApplyIcon();
        ActualThemeVariantChanged += (_, _) => ApplyIcon();
        DataContextChanged += (_, _) => ObserveCurrentPage();
        AddHandler(KeyDownEvent, OnPreviewKeyDown, RoutingStrategies.Tunnel);
    }

    private void OnPreviewKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && DataContext is MainWindowViewModel { NotificationCenter.IsOpen: true } viewModel)
        {
            viewModel.NotificationCenter.CloseCommand.Execute(null);
            e.Handled = true;
        }
    }

    private void ObserveCurrentPage()
    {
        if (_observed is not null)
        {
            _observed.PropertyChanged -= OnViewModelPropertyChanged;
        }

        _observed = DataContext as MainWindowViewModel;

        if (_observed is not null)
        {
            _observed.PropertyChanged += OnViewModelPropertyChanged;
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(MainWindowViewModel.CurrentPage) && sender is MainWindowViewModel viewModel)
        {
            SelectMenuItem(viewModel.CurrentPage.Title);
        }
    }

    private void SelectMenuItem(string title)
    {
        Navigation.SelectedItem = Navigation.MenuItems
            .Concat(Navigation.FooterMenuItems)
            .OfType<FANavigationViewItem>()
            .FirstOrDefault(item => item.Tag as string != "theme" && item.Content as string == title);
    }

    private async void OnNavigationItemInvoked(object? sender, FANavigationViewItemInvokedEventArgs e)
    {
        if (e.InvokedItemContainer is not FANavigationViewItem item || DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        if (item.Tag as string == "theme")
        {
            viewModel.ToggleThemeCommand.Execute(null);
            return;
        }

        await viewModel.NavigateAsync(item.Tag as string, item.Content as string);
        Dispatcher.UIThread.Post(() => SelectMenuItem(viewModel.CurrentPage.Title), DispatcherPriority.Background);
    }

    private void ApplyIcon()
    {
        var isDark = ActualThemeVariant == ThemeVariant.Dark;

        if (isDark)
        {
            _darkIcon ??= LoadIcon(DarkIconUri);
            Icon = _darkIcon;
        }
        else
        {
            _lightIcon ??= LoadIcon(LightIconUri);
            Icon = _lightIcon;
        }
    }

    private static WindowIcon LoadIcon(string uri)
    {
        using var stream = AssetLoader.Open(new System.Uri(uri));
        return new WindowIcon(stream);
    }
}
