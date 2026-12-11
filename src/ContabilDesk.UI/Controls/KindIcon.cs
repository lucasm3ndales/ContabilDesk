using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using FluentAvalonia.UI.Controls;

namespace ContabilDesk.UI.Controls;

public class KindIcon : TemplatedControl
{
    public static readonly StyledProperty<NoticeKind> KindProperty =
        AvaloniaProperty.Register<KindIcon, NoticeKind>(nameof(Kind));

    public static readonly StyledProperty<FASymbol> SymbolProperty =
        AvaloniaProperty.Register<KindIcon, FASymbol>(nameof(Symbol), NoticeKindSymbols.For(NoticeKind.Info));

    public KindIcon()
    {
        ApplyKind(Kind);
    }

    public NoticeKind Kind
    {
        get => GetValue(KindProperty);
        set => SetValue(KindProperty, value);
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
