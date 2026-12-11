using System.Globalization;
using ContabilDesk.Core.Companies;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Periods;
using ContabilDesk.Core.Settings;

namespace ContabilDesk.Core.Selection;

public sealed class WorkSelection(CompanyService companyService, ISettingStore settings, TimeProvider timeProvider)
{
    public Company? Company { get; private set; }

    public YearMonth Period { get; private set; }

    public event Action? Changed;

    public async Task InitializeAsync()
    {
        var storedPeriod = await settings.GetAsync(SettingKeys.SelectedPeriod);
        Period = YearMonth.TryParse(storedPeriod, out var period) ? period : DefaultPeriod();

        var storedCompany = await settings.GetAsync(SettingKeys.SelectedCompany);

        if (int.TryParse(storedCompany, NumberStyles.None, CultureInfo.InvariantCulture, out var id))
        {
            var company = await companyService.FindAsync(id);
            Company = company is { IsActive: true } ? company : null;
        }
    }

    public async Task SelectCompanyAsync(Company? company)
    {
        if (company?.Id == Company?.Id)
        {
            return;
        }

        Company = company;

        if (company is null)
        {
            await settings.RemoveAsync(SettingKeys.SelectedCompany);
        }
        else
        {
            await settings.SetAsync(SettingKeys.SelectedCompany, company.Id.ToString(CultureInfo.InvariantCulture));
        }

        Changed?.Invoke();
    }

    public async Task SelectPeriodAsync(YearMonth period)
    {
        if (period == Period)
        {
            return;
        }

        Period = period;
        await settings.SetAsync(SettingKeys.SelectedPeriod, period.ToString());
        Changed?.Invoke();
    }

    public async Task RevalidateAsync()
    {
        if (Company is null)
        {
            return;
        }

        var current = await companyService.FindAsync(Company.Id);

        if (current is not { IsActive: true })
        {
            await SelectCompanyAsync(null);
            return;
        }

        Company = current;
    }

    private YearMonth DefaultPeriod() => YearMonth.From(timeProvider.GetLocalNow()).AddMonths(-1);
}
