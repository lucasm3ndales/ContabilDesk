namespace ContabilDesk.UI.ViewModels;

public sealed record AccountOption(string Code, string Label)
{
    public override string ToString() => Label;
}
