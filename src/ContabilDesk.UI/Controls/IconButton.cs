using System;
using Avalonia;
using Avalonia.Controls;
using FluentAvalonia.UI.Controls;

namespace ContabilDesk.UI.Controls;

public class IconButton : Button
{
    public static readonly StyledProperty<FASymbol> SymbolProperty =
        AvaloniaProperty.Register<IconButton, FASymbol>(nameof(Symbol));

    public IconButton()
    {
        Classes.Add("icon-button");
    }

    public FASymbol Symbol
    {
        get => GetValue(SymbolProperty);
        set => SetValue(SymbolProperty, value);
    }

    protected override Type StyleKeyOverride => typeof(Button);
}
