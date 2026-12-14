using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ContabilDesk.Core.Search;
using ContabilDesk.UI.ViewModels;
using FluentAvalonia.UI.Controls;

namespace ContabilDesk.UI.Controls;

public class SearchSelect : Button
{
    public const string PlaceholderClass = "placeholder";

    private const double MinimumPopupWidth = 280;

    public static readonly StyledProperty<IEnumerable?> ItemsSourceProperty =
        AvaloniaProperty.Register<SearchSelect, IEnumerable?>(nameof(ItemsSource));

    public static readonly StyledProperty<object?> SelectedItemProperty =
        AvaloniaProperty.Register<SearchSelect, object?>(nameof(SelectedItem), defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<string?> PlaceholderTextProperty =
        AvaloniaProperty.Register<SearchSelect, string?>(nameof(PlaceholderText));

    private readonly TextBlock _text = new() { TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBox _search = new() { PlaceholderText = "Buscar" };
    private readonly ListBox _list = new() { MaxHeight = 280 };
    private readonly Notice _empty = new() { Kind = NoticeKind.Info, Title = "Nenhum resultado", Message = "Ajuste a busca." };
    private readonly Flyout _flyout;
    private readonly StackPanel _panel;

    public SearchSelect()
    {
        Classes.Add("search-select");
        AutomationProperties.SetName(_search, _search.PlaceholderText);

        var chevron = new FASymbolIcon { Symbol = FASymbol.ChevronDown, FontSize = 12, Margin = new Thickness(8, 0, 0, 0) };
        Grid.SetColumn(chevron, 1);
        Content = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { _text, chevron } };

        _panel = new StackPanel { Spacing = 8, Children = { _search, _list, _empty } };
        _panel.AddHandler(KeyDownEvent, OnPopupKeyDown, RoutingStrategies.Tunnel);
        _search.TextChanged += (_, _) => ApplySearch();
        _list.AddHandler(TappedEvent, OnTapped);

        _flyout = new Flyout { Content = _panel, Placement = PlacementMode.BottomEdgeAlignedLeft };
        _flyout.FlyoutPresenterClasses.Add("search-select");
        _flyout.Opened += OnOpened;
        Flyout = _flyout;

        ShowSelection();
    }

    public IEnumerable? ItemsSource
    {
        get => GetValue(ItemsSourceProperty);
        set => SetValue(ItemsSourceProperty, value);
    }

    public object? SelectedItem
    {
        get => GetValue(SelectedItemProperty);
        set => SetValue(SelectedItemProperty, value);
    }

    public string? PlaceholderText
    {
        get => GetValue(PlaceholderTextProperty);
        set => SetValue(PlaceholderTextProperty, value);
    }

    public bool IsOpen => _flyout.IsOpen;

    public string Text => _text.Text ?? string.Empty;

    public TextBox SearchBox => _search;

    public IReadOnlyList<object> FoundItems => _list.ItemsSource?.Cast<object>().ToList() ?? [];

    public object? HighlightedItem => _list.SelectedItem;

    protected override Type StyleKeyOverride => typeof(Button);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == SelectedItemProperty || change.Property == PlaceholderTextProperty)
        {
            ShowSelection();
        }
        else if (change.Property == ItemsSourceProperty && IsOpen)
        {
            ApplySearch();
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key is Key.Down or Key.Up && !IsOpen)
        {
            _flyout.ShowAt(this);
            e.Handled = true;
            return;
        }

        base.OnKeyDown(e);
    }

    private static IEnumerable<string> Fields(object item) =>
        item is ISearchableOption option ? option.SearchFields : [item.ToString() ?? string.Empty];

    private void ShowSelection()
    {
        _text.Text = SelectedItem?.ToString() ?? PlaceholderText;
        _text.Classes.Set(PlaceholderClass, SelectedItem is null);
    }

    private void OnOpened(object? sender, EventArgs e)
    {
        _panel.Width = Math.Max(Bounds.Width, MinimumPopupWidth);
        _search.Text = string.Empty;
        ApplySearch();
        Dispatcher.UIThread.Post(() => _search.Focus());
    }

    private void ApplySearch()
    {
        var all = ItemsSource?.Cast<object>().ToList() ?? [];
        var found = all.Where(item => TextSearch.Matches(_search.Text, Fields(item))).ToList();
        _list.ItemsSource = found;
        _list.SelectedItem = string.IsNullOrWhiteSpace(_search.Text) && SelectedItem is { } selected && found.Contains(selected)
            ? selected
            : found.FirstOrDefault();
        _list.IsVisible = found.Count > 0;
        _empty.IsVisible = found.Count == 0;

        if (_list.SelectedItem is { } highlighted)
        {
            Dispatcher.UIThread.Post(() => _list.ScrollIntoView(highlighted));
        }
    }

    private void Move(int step)
    {
        if (_list.ItemCount == 0)
        {
            return;
        }

        _list.SelectedIndex = Math.Clamp(_list.SelectedIndex + step, 0, _list.ItemCount - 1);
        _list.ScrollIntoView(_list.SelectedIndex);
    }

    private void Choose(object item)
    {
        SetCurrentValue(SelectedItemProperty, item);
        Close();
    }

    private void Close()
    {
        _flyout.Hide();
        Focus();
    }

    private void OnTapped(object? sender, TappedEventArgs e)
    {
        if ((e.Source as Visual)?.FindAncestorOfType<ListBoxItem>(includeSelf: true)?.DataContext is { } item)
        {
            Choose(item);
        }
    }

    private void OnPopupKeyDown(object? sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Down:
                Move(1);
                break;
            case Key.Up:
                Move(-1);
                break;
            case Key.Enter:
                if (_list.SelectedItem is { } item)
                {
                    Choose(item);
                }

                break;
            case Key.Escape:
                Close();
                break;
            case Key.Tab:
                Close();
                return;
            default:
                return;
        }

        e.Handled = true;
    }
}
