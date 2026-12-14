namespace ContabilDesk.UI.ViewModels;

public interface ISearchableOption
{
    IEnumerable<string> SearchFields { get; }
}
