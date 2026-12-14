using System;
using System.Diagnostics;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Threading;
using FluentAvalonia.UI.Controls;

namespace ContabilDesk.UI.Controls;

public class CopyButton : IconOnlyButton
{
    public const string CopiedMessage = "Copiado";

    public const string FailureMessage = "Não foi possível copiar";

    public static readonly StyledProperty<string?> TextProperty =
        AvaloniaProperty.Register<CopyButton, string?>(nameof(Text));

    private IDisposable? _restoration;

    public CopyButton()
    {
        Symbol = FASymbol.Copy;
    }

    public string? Text
    {
        get => GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public TimeSpan FeedbackDuration { get; set; } = TimeSpan.FromSeconds(2);

    protected override async void OnClick()
    {
        base.OnClick();

        var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;

        if (clipboard is null || string.IsNullOrEmpty(Text))
        {
            return;
        }

        try
        {
            await clipboard.SetTextAsync(Text);
            ShowFeedback(FASymbol.Accept, CopiedMessage);
        }
        catch (Exception exception)
        {
            Trace.TraceError(exception.ToString());
            ShowFeedback(FASymbol.Important, FailureMessage);
        }
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == TextProperty)
        {
            Restore();
        }
    }

    private void ShowFeedback(FASymbol symbol, string message)
    {
        _restoration?.Dispose();
        Symbol = symbol;
        Describe(message);
        _restoration = DispatcherTimer.RunOnce(Restore, FeedbackDuration);
    }

    private void Restore()
    {
        _restoration?.Dispose();
        _restoration = null;
        Symbol = FASymbol.Copy;
        Describe(Label);
    }

    private void Describe(string? description)
    {
        ToolTip.SetTip(this, description);
        AutomationProperties.SetName(this, description);
    }
}
