using Avalonia;
using Avalonia.Controls;
using ContabilDesk.UI.ViewModels;

namespace ContabilDesk.UI.Controls;

public class TableToolbar : ContentControl
{
    public static readonly StyledProperty<TableViewModel?> TableProperty =
        AvaloniaProperty.Register<TableToolbar, TableViewModel?>(nameof(Table));

    public static readonly StyledProperty<string> SearchPlaceholderProperty =
        AvaloniaProperty.Register<TableToolbar, string>(nameof(SearchPlaceholder), "Buscar");

    public TableViewModel? Table
    {
        get => GetValue(TableProperty);
        set => SetValue(TableProperty, value);
    }

    public string SearchPlaceholder
    {
        get => GetValue(SearchPlaceholderProperty);
        set => SetValue(SearchPlaceholderProperty, value);
    }
}
