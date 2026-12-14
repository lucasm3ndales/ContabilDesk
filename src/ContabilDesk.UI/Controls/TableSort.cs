using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.VisualTree;
using ContabilDesk.UI.ViewModels;

namespace ContabilDesk.UI.Controls;

public static class TableSort
{
    public const string AscendingClass = "sort-ascending";
    public const string DescendingClass = "sort-descending";

    public static readonly AttachedProperty<TableViewModel?> TableProperty =
        AvaloniaProperty.RegisterAttached<DataGrid, TableViewModel?>("Table", typeof(TableSort));

    static TableSort()
    {
        TableProperty.Changed.AddClassHandler<DataGrid>(OnTableChanged);
    }

    public static TableViewModel? GetTable(DataGrid grid) => grid.GetValue(TableProperty);

    public static void SetTable(DataGrid grid, TableViewModel? table) => grid.SetValue(TableProperty, table);

    private static void OnTableChanged(DataGrid grid, AvaloniaPropertyChangedEventArgs change)
    {
        grid.Sorting -= OnSorting;
        grid.LayoutUpdated -= grid.GetValue(MarkerProperty);
        grid.SetValue(MarkerProperty, null);

        if (change.NewValue is not TableViewModel)
        {
            return;
        }

        EventHandler mark = (_, _) => MarkHeaders(grid);
        grid.SetValue(MarkerProperty, mark);
        grid.Sorting += OnSorting;
        grid.LayoutUpdated += mark;
    }

    private static readonly AttachedProperty<EventHandler?> MarkerProperty =
        AvaloniaProperty.RegisterAttached<DataGrid, EventHandler?>("Marker", typeof(TableSort));

    private static void OnSorting(object? sender, DataGridColumnEventArgs e)
    {
        if (sender is not DataGrid grid || GetTable(grid) is not { } table)
        {
            return;
        }

        e.Handled = true;
        table.Sort(e.Column.SortMemberPath);
        MarkHeaders(grid);
    }

    private static void MarkHeaders(DataGrid grid)
    {
        var presenter = grid.GetVisualDescendants().OfType<DataGridColumnHeadersPresenter>().FirstOrDefault();

        if (presenter is null || GetTable(grid) is not { } table)
        {
            return;
        }

        foreach (var header in presenter.Children.OfType<DataGridColumnHeader>())
        {
            var key = grid.Columns.FirstOrDefault(column => ReferenceEquals(column.Header, header.Content))?.SortMemberPath;
            var isSorted = key is not null && key == table.SortKey;
            header.Classes.Set(AscendingClass, isSorted && !table.IsSortDescending);
            header.Classes.Set(DescendingClass, isSorted && table.IsSortDescending);
        }
    }
}
