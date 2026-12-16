using CommunityToolkit.Mvvm.Input;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Validation;

namespace ContabilDesk.UI.ViewModels;

public sealed partial class CompanyRowViewModel(
    Company company,
    Action<CompanyRowViewModel> edit,
    Func<CompanyRowViewModel, Task> toggleActive,
    Func<CompanyRowViewModel, Task> openPeriod)
{
    public Company Company { get; } = company;

    public int Id => Company.Id;

    public string CnpjText => Cnpj.Format(Company.Cnpj);

    public string LegalName => Company.LegalName;

    public string Regime => RegimeOption.Find(Company.TaxRegime).Label;

    public bool IsActive => Company.IsActive;

    public string Situation => IsActive ? "Ativa" : "Inativa";

    [RelayCommand]
    private void Edit() => edit(this);

    [RelayCommand]
    private Task OpenPeriod() => openPeriod(this);

    [RelayCommand]
    private Task ToggleActive() => toggleActive(this);
}
