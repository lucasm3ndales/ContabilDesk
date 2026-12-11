using ContabilDesk.Core.Periods;

namespace ContabilDesk.UI.Services;

public interface IDialogService
{
    Task<bool> ConfirmAsync(string title, string message, string confirmText, string cancelText);

    Task<YearMonth?> PickPeriodAsync(string title, string message, YearMonth initial, string confirmText, string cancelText);

    Task ShowErrorAsync(string title, string message);
}
