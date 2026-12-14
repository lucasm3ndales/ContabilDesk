using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Layout;
using ContabilDesk.UI.ViewModels;

namespace ContabilDesk.UI.Controls;

public class DatePickerBox : CalendarDatePicker
{
    private const string Mask = "00/00/0000";

    public static readonly StyledProperty<TableViewModel?> TableProperty =
        AvaloniaProperty.Register<DatePickerBox, TableViewModel?>(nameof(Table));

    public DatePickerBox()
    {
        SelectedDateFormat = CalendarDatePickerFormat.Custom;
        CustomDateFormatString = "dd/MM/yyyy";
        VerticalContentAlignment = VerticalAlignment.Center;
        Bind(PlaceholderForegroundProperty, this.GetResourceObservable("TextControlPlaceholderForeground"));
        CalendarOpened += (_, _) => DisplayDate = SelectedDate ?? Table?.SuggestedDate ?? DisplayDate;
        DateValidationError += (_, _) => Table?.RejectDate();
        SelectedDateChanged += (_, _) => Table?.AcceptDate();
    }

    public TableViewModel? Table
    {
        get => GetValue(TableProperty);
        set => SetValue(TableProperty, value);
    }

    protected override Type StyleKeyOverride => typeof(CalendarDatePicker);

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);

        if (e.NameScope.Find<TextBox>("PART_TextBox") is { } textBox)
        {
            TextMask.SetPattern(textBox, Mask);
            textBox.VerticalContentAlignment = VerticalAlignment.Center;
            textBox.Bind(TextBox.PlaceholderTextProperty, this.GetObservable(PlaceholderTextProperty));
        }
    }
}
