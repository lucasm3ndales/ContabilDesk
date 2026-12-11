using ContabilDesk.Core.Periods;
using ContabilDesk.UI.Services;

namespace ContabilDesk.UI.Tests;

public sealed class FakeDialogService : IDialogService
{
    public bool ConfirmAnswer { get; set; }

    public TaskCompletionSource<bool>? Gate { get; set; }

    public List<(string Title, string Message, string ConfirmText, string CancelText)> Confirmations { get; } = [];

    public List<(string Title, string Message)> Errors { get; } = [];

    public YearMonth? PeriodAnswer { get; set; }

    public List<(string Title, string Message, YearMonth Initial)> PeriodRequests { get; } = [];

    public Task<YearMonth?> PickPeriodAsync(string title, string message, YearMonth initial, string confirmText, string cancelText)
    {
        PeriodRequests.Add((title, message, initial));
        return Task.FromResult(PeriodAnswer);
    }

    public async Task<bool> ConfirmAsync(string title, string message, string confirmText, string cancelText)
    {
        Confirmations.Add((title, message, confirmText, cancelText));

        return Gate is null ? ConfirmAnswer : await Gate.Task;
    }

    public Task ShowErrorAsync(string title, string message)
    {
        Errors.Add((title, message));
        return Task.CompletedTask;
    }
}
