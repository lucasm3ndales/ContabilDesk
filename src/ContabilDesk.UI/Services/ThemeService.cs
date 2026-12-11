using System.Linq;
using Avalonia;
using Avalonia.Media;
using Avalonia.Styling;
using FluentAvalonia.Styling;

namespace ContabilDesk.UI.Services;

public sealed class ThemeService : IThemeService
{
    private static readonly Color DarkAccent = Colors.White;
    private static readonly Color LightAccent = Colors.Black;

    public bool IsDark
    {
        get => Application.Current!.ActualThemeVariant == ThemeVariant.Dark;
        set => Apply(value ? ThemeVariant.Dark : ThemeVariant.Light);
    }

    public void Initialize(string? stored)
    {
        var isDark = stored switch
        {
            "dark" => true,
            "light" => false,
            _ => IsDark
        };

        Apply(isDark ? ThemeVariant.Dark : ThemeVariant.Light);
    }

    private static void Apply(ThemeVariant variant)
    {
        var application = Application.Current!;
        application.RequestedThemeVariant = variant;

        var theme = application.Styles.OfType<FluentAvaloniaTheme>().FirstOrDefault();
        if (theme is not null)
        {
            theme.CustomAccentColor = variant == ThemeVariant.Dark ? DarkAccent : LightAccent;
        }
    }
}
