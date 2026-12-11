namespace ContabilDesk.UI.ViewModels;

public sealed class PlaceholderPageViewModel(string title, bool requiresSelection = false) : PageViewModel
{
    public override string Title { get; } = title;

    public override bool RequiresSelection { get; } = requiresSelection;
}
