using System.Text;

namespace ContabilDesk.UI.Controls;

public sealed class MaskPattern
{
    private const char DigitSlot = '0';
    private const char AlphanumericSlot = 'A';

    private readonly string _pattern;
    private readonly int _slotCount;

    public MaskPattern(string pattern)
    {
        _pattern = pattern;
        _slotCount = pattern.Count(IsSlot);
    }

    public string Format(string? text) => Apply(text, 0).Text;

    public MaskResult Apply(string? text, int caret)
    {
        text ??= string.Empty;
        caret = Math.Clamp(caret, 0, text.Length);

        var accepted = Filter(text);
        var acceptedBeforeCaret = Filter(text[..caret]).Length;

        var formatted = new StringBuilder();
        var caretPosition = 0;
        var used = 0;

        foreach (var symbol in _pattern)
        {
            if (used == accepted.Length)
            {
                break;
            }

            if (IsSlot(symbol))
            {
                formatted.Append(accepted[used]);
                used++;

                if (used == acceptedBeforeCaret)
                {
                    caretPosition = formatted.Length;
                }
            }
            else
            {
                formatted.Append(symbol);
            }
        }

        return new MaskResult(formatted.ToString(), caretPosition);
    }

    private string Filter(string text)
    {
        var accepted = new StringBuilder();

        foreach (var character in text)
        {
            if (accepted.Length == _slotCount)
            {
                break;
            }

            var slot = SlotAt(accepted.Length);

            if (slot == DigitSlot && char.IsAsciiDigit(character))
            {
                accepted.Append(character);
            }
            else if (slot == AlphanumericSlot && char.IsAsciiLetterOrDigit(character))
            {
                accepted.Append(char.ToUpperInvariant(character));
            }
        }

        return accepted.ToString();
    }

    private char SlotAt(int index) => _pattern.Where(IsSlot).ElementAt(index);

    private static bool IsSlot(char symbol) => symbol is DigitSlot or AlphanumericSlot;
}
