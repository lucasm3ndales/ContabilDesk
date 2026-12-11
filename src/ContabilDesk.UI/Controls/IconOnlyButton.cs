using System;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using FluentAvalonia.UI.Controls;

namespace ContabilDesk.UI.Controls;

public class IconOnlyButton : Button
{
    public static readonly StyledProperty<FASymbol> SymbolProperty =
        AvaloniaProperty.Register<IconOnlyButton, FASymbol>(nameof(Symbol));

    public static readonly StyledProperty<string?> LabelProperty =
        AvaloniaProperty.Register<IconOnlyButton, string?>(nameof(Label));

    private readonly FASymbolIcon _icon = new() { FontSize = 16 };

    public IconOnlyButton()
    {
        Classes.Add("icon-only");
        Content = _icon;
    }

    public FASymbol Symbol
    {
        get => GetValue(SymbolProperty);
        set => SetValue(SymbolProperty, value);
    }

    public string? Label
    {
        get => GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
    }

    protected override Type StyleKeyOverride => typeof(Button);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == SymbolProperty)
        {
            _icon.Symbol = change.GetNewValue<FASymbol>();
        }
        else if (change.Property == LabelProperty)
        {
            var label = change.GetNewValue<string?>();
            ToolTip.SetTip(this, label);
            AutomationProperties.SetName(this, label);
        }
    }
}
