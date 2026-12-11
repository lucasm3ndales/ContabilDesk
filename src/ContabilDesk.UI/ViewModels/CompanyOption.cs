using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Validation;

namespace ContabilDesk.UI.ViewModels;

public sealed record CompanyOption(Company Company)
{
    public int Id => Company.Id;

    public override string ToString() => $"{Company.LegalName} · {Cnpj.Format(Company.Cnpj)}";
}
