using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Validation;

namespace ContabilDesk.UI.ViewModels;

public sealed record CompanyOption(Company Company) : ISearchableOption
{
    public int Id => Company.Id;

    public IEnumerable<string> SearchFields => [ToString(), Company.Cnpj];

    public override string ToString() => $"{Company.LegalName} · {Cnpj.Format(Company.Cnpj)}";
}
