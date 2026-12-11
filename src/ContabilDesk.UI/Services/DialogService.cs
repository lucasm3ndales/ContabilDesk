using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Notifications;
using ContabilDesk.Core.Periods;
using ContabilDesk.UI.ViewModels;
using FluentAvalonia.UI.Controls;

namespace ContabilDesk.UI.Services;

public sealed class DialogService(Func<Window?> ownerProvider, NotificationService notifications) : IDialogService
{
    private const int PickerYearsBefore = 5;
    private const int PickerYearsAfter = 2;

    private readonly SemaphoreSlim _queue = new(1, 1);

    public async Task<bool> ConfirmAsync(string title, string message, string confirmText, string cancelText)
    {
        var dialog = Build(title, message);
        dialog.PrimaryButtonText = confirmText;
        dialog.CloseButtonText = cancelText;
        dialog.DefaultButton = FAContentDialogButton.Close;

        return await ShowAsync(dialog) == FAContentDialogResult.Primary;
    }

    public async Task<YearMonth?> PickPeriodAsync(string title, string message, YearMonth initial, string confirmText, string cancelText)
    {
        var months = new ComboBox
        {
            Width = 170,
            ItemsSource = MonthOption.All,
            SelectedItem = MonthOption.All.First(option => option.Number == initial.Month)
        };
        var years = new ComboBox
        {
            Width = 110,
            ItemsSource = Enumerable.Range(initial.Year - PickerYearsBefore, PickerYearsBefore + PickerYearsAfter + 1).ToList(),
            SelectedItem = initial.Year
        };
        var content = new StackPanel { Spacing = 16, MaxWidth = 440 };
        content.Children.Add(new TextBlock { Text = message, TextWrapping = Avalonia.Media.TextWrapping.Wrap });
        var row = new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 12 };
        row.Children.Add(months);
        row.Children.Add(years);
        content.Children.Add(row);

        var dialog = Build(title, message);
        dialog.Content = content;
        dialog.PrimaryButtonText = confirmText;
        dialog.CloseButtonText = cancelText;
        dialog.DefaultButton = FAContentDialogButton.Primary;

        if (await ShowAsync(dialog) != FAContentDialogResult.Primary || months.SelectedItem is not MonthOption month || years.SelectedItem is not int year)
        {
            return null;
        }

        return new YearMonth(year, month.Number);
    }

    public async Task ShowErrorAsync(string title, string message)
    {
        await notifications.PublishAsync(NotificationKind.Error, title, message, highlight: false);

        var dialog = Build(title, message);
        dialog.CloseButtonText = "Fechar";
        dialog.DefaultButton = FAContentDialogButton.Close;

        await ShowAsync(dialog);
    }

    private static FAContentDialog Build(string title, string message)
    {
        var dialog = new FAContentDialog
        {
            Title = title,
            Content = new TextBlock { Text = message, TextWrapping = Avalonia.Media.TextWrapping.Wrap, MaxWidth = 440 }
        };

        dialog.KeyDown += (_, args) =>
        {
            if (args.Key == Key.Escape)
            {
                args.Handled = true;
                dialog.Hide(FAContentDialogResult.None);
            }
        };

        return dialog;
    }

    private async Task<FAContentDialogResult> ShowAsync(FAContentDialog dialog)
    {
        await _queue.WaitAsync();

        try
        {
            return await Dispatcher.UIThread.InvokeAsync(() =>
            {
                var window = ownerProvider();
                return window is null ? dialog.ShowAsync() : dialog.ShowAsync(window);
            });
        }
        finally
        {
            _queue.Release();
        }
    }
}
