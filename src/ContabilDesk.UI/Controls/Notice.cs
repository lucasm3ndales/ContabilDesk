using Avalonia;
using Avalonia.Controls;
using FluentAvalonia.UI.Controls;

namespace ContabilDesk.UI.Controls;

public class Notice : ContentControl
{
    public static readonly StyledProperty<NoticeKind> KindProperty =
        AvaloniaProperty.Register<Notice, NoticeKind>(nameof(Kind));

    public static readonly StyledProperty<string?> TitleProperty =
        AvaloniaProperty.Register<Notice, string?>(nameof(Title));

    public static readonly StyledProperty<string?> MessageProperty =
        AvaloniaProperty.Register<Notice, string?>(nameof(Message));

    public static readonly StyledProperty<FASymbol> SymbolProperty =
        AvaloniaProperty.Register<Notice, FASymbol>(nameof(Symbol), FASymbol.CommentFilled);

    public Notice()
    {
        ApplyKind(Kind);
    }

    public NoticeKind Kind
    {
        get => GetValue(KindProperty);
        set => SetValue(KindProperty, value);
    }

    public string? Title
    {
        get => GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public string? Message
    {
        get => GetValue(MessageProperty);
        set => SetValue(MessageProperty, value);
    }

    public FASymbol Symbol => GetValue(SymbolProperty);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == KindProperty)
        {
            ApplyKind(change.GetNewValue<NoticeKind>());
        }
    }

    private void ApplyKind(NoticeKind kind)
    {
        PseudoClasses.Set(":info", kind == NoticeKind.Info);
        PseudoClasses.Set(":success", kind == NoticeKind.Success);
        PseudoClasses.Set(":warning", kind == NoticeKind.Warning);
        PseudoClasses.Set(":error", kind == NoticeKind.Error);

        SetValue(SymbolProperty, NoticeKindSymbols.For(kind));
    }
}
