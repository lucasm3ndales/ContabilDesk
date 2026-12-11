using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using ContabilDesk.UI.ViewModels;

namespace ContabilDesk.UI.Controls;

public static class NumberMask
{
    public static readonly AttachedProperty<NumberKind> KindProperty =
        AvaloniaProperty.RegisterAttached<TextBox, TextBox, NumberKind>("Kind");

    private static readonly AttachedProperty<bool> ApplyingProperty =
        AvaloniaProperty.RegisterAttached<TextBox, TextBox, bool>("Applying");

    static NumberMask()
    {
        KindProperty.Changed.AddClassHandler<TextBox>(OnKindChanged);
    }

    public static NumberKind GetKind(TextBox box) => box.GetValue(KindProperty);

    public static void SetKind(TextBox box, NumberKind value) => box.SetValue(KindProperty, value);

    public static string Format(string? text, NumberKind kind, CultureInfo culture)
    {
        if (kind == NumberKind.None || !DecimalInput.TryParse(text, kind == NumberKind.Money, culture, out var value) || value is null)
        {
            return text ?? string.Empty;
        }

        return kind == NumberKind.Money
            ? value.Value.ToString("N2", culture)
            : value.Value.ToString("0.##", culture);
    }

    public static string RemoveInvalidCharacters(string text, int caret, out int newCaret)
    {
        var kept = new System.Text.StringBuilder();
        newCaret = 0;

        for (var index = 0; index < text.Length; index++)
        {
            if (index == caret)
            {
                newCaret = kept.Length;
            }

            if (char.IsAsciiDigit(text[index]) || text[index] is '.' or ',')
            {
                kept.Append(text[index]);
            }
        }

        if (caret >= text.Length)
        {
            newCaret = kept.Length;
        }

        return kept.ToString();
    }

    private static void OnKindChanged(TextBox box, AvaloniaPropertyChangedEventArgs change)
    {
        box.TextChanged -= OnTextChanged;
        box.LostFocus -= OnLostFocus;

        if (change.NewValue is NumberKind kind && kind != NumberKind.None)
        {
            box.TextChanged += OnTextChanged;
            box.LostFocus += OnLostFocus;
        }
    }

    private static void OnTextChanged(object? sender, TextChangedEventArgs e)
    {
        if (sender is not TextBox box || box.GetValue(ApplyingProperty))
        {
            return;
        }

        var text = box.Text ?? string.Empty;
        var cleaned = RemoveInvalidCharacters(text, box.CaretIndex, out var caret);

        if (cleaned != text)
        {
            Replace(box, cleaned, caret);
        }
    }

    private static void OnLostFocus(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (sender is not TextBox box)
        {
            return;
        }

        var text = box.Text ?? string.Empty;
        var formatted = Format(text, box.GetValue(KindProperty), CultureInfo.CurrentCulture);

        if (formatted != text)
        {
            Replace(box, formatted, formatted.Length);
        }
    }

    private static void Replace(TextBox box, string text, int caret)
    {
        box.SetValue(ApplyingProperty, true);

        try
        {
            box.Text = text;
            box.CaretIndex = caret;
        }
        finally
        {
            box.SetValue(ApplyingProperty, false);
        }
    }
}
