using Avalonia;
using Avalonia.Controls;
using ContabilDesk.UI.ViewModels;

namespace ContabilDesk.UI.Controls;

public class TablePager : ContentControl
{
    public static readonly StyledProperty<TableViewModel?> TableProperty =
        AvaloniaProperty.Register<TablePager, TableViewModel?>(nameof(Table));

    public TableViewModel? Table
    {
        get => GetValue(TableProperty);
        set => SetValue(TableProperty, value);
    }
}
