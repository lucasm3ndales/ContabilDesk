using ContabilDesk.UI.Services;

namespace ContabilDesk.UI.Tests;

public sealed class FakeThemeService : IThemeService
{
    public bool IsDark { get; set; }
}
