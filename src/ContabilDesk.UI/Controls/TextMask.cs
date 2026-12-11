using Avalonia;
using Avalonia.Controls;

namespace ContabilDesk.UI.Controls;

public static class TextMask
{
    public static readonly AttachedProperty<string?> PatternProperty =
        AvaloniaProperty.RegisterAttached<TextBox, TextBox, string?>("Pattern");

    private static readonly AttachedProperty<MaskPattern?> EngineProperty =
        AvaloniaProperty.RegisterAttached<TextBox, TextBox, MaskPattern?>("Engine");

    private static readonly AttachedProperty<bool> ApplyingProperty =
        AvaloniaProperty.RegisterAttached<TextBox, TextBox, bool>("Applying");

    static TextMask()
    {
        PatternProperty.Changed.AddClassHandler<TextBox>(OnPatternChanged);
    }

    public static string? GetPattern(TextBox box) => box.GetValue(PatternProperty);

    public static void SetPattern(TextBox box, string? value) => box.SetValue(PatternProperty, value);

    private static void OnPatternChanged(TextBox box, AvaloniaPropertyChangedEventArgs change)
    {
        box.TextChanged -= OnTextChanged;

        if (change.NewValue is not string pattern || pattern.Length == 0)
        {
            box.SetValue(EngineProperty, null);
            return;
        }

        box.SetValue(EngineProperty, new MaskPattern(pattern));
        box.TextChanged += OnTextChanged;
        Reformat(box);
    }

    private static void OnTextChanged(object? sender, TextChangedEventArgs e)
    {
        if (sender is TextBox box)
        {
            Reformat(box);
        }
    }

    private static void Reformat(TextBox box)
    {
        if (box.GetValue(ApplyingProperty) || box.GetValue(EngineProperty) is not { } engine)
        {
            return;
        }

        var text = box.Text ?? string.Empty;
        var result = engine.Apply(text, box.CaretIndex);

        if (result.Text == text)
        {
            return;
        }

        box.SetValue(ApplyingProperty, true);

        try
        {
            box.Text = result.Text;
            box.CaretIndex = result.Caret;
        }
        finally
        {
            box.SetValue(ApplyingProperty, false);
        }
    }
}
