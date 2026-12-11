using System.Globalization;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Validation;

namespace ContabilDesk.Core.Companies;

public sealed class CompanyService(ICompanyRepository repository)
{
    public const int LegalNameMaxLength = 150;
    public const decimal Rbt12Max = 9_999_999_999_999_999.99m;

    public async Task<IReadOnlyList<Company>> ListAsync(CompanyFilter filter)
    {
        var companies = await repository.ListAsync();
        var terms = (filter.Search ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var searchCnpj = Cnpj.Normalize(filter.Search);

        return companies
            .Where(company => company.IsActive != filter.InactiveOnly)
            .Where(company => filter.Regime is null || company.TaxRegime == filter.Regime)
            .Where(company => terms.Length == 0
                || terms.All(term => ContainsText(company.LegalName, term))
                || (searchCnpj.Length > 0 && company.Cnpj.Contains(searchCnpj, StringComparison.Ordinal)))
            .OrderBy(company => company.LegalName, StringComparer.Create(CultureInfo.CurrentCulture, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace))
            .ToList();
    }

    public Task<Company?> FindAsync(int id) => repository.FindAsync(id);

    public async Task<IReadOnlyList<ValidationError>> ValidateAsync(Company company)
    {
        company.Cnpj = Cnpj.Normalize(company.Cnpj);
        company.LegalName = company.LegalName.Trim();
        ClearInapplicableFields(company);

        var errors = Validate(company);

        if (Cnpj.IsValid(company.Cnpj))
        {
            var existing = await repository.FindAsync(company.Cnpj);

            if (existing is not null && existing.Id != company.Id)
            {
                errors.Add(new ValidationError(nameof(Company.Cnpj), existing.IsActive
                    ? "Já existe uma empresa cadastrada com este CNPJ."
                    : "Já existe uma empresa inativa com este CNPJ. Marque \"Mostrar inativas\" na lista para reativá-la."));
            }
        }

        return errors;
    }

    public async Task<SaveResult> SaveAsync(Company company)
    {
        var errors = await ValidateAsync(company);

        if (errors.Count > 0)
        {
            return SaveResult.Failure(errors);
        }

        if (company.Id == 0)
        {
            await repository.AddAsync(company);
        }
        else
        {
            await repository.UpdateAsync(company);
        }

        return SaveResult.Success();
    }

    public async Task SetActiveAsync(int id, bool isActive)
    {
        var company = await repository.FindAsync(id);

        if (company is null || company.IsActive == isActive)
        {
            return;
        }

        company.IsActive = isActive;
        await repository.UpdateAsync(company);
    }

    private static List<ValidationError> Validate(Company company)
    {
        var errors = new List<ValidationError>();

        if (company.Cnpj.Length == 0)
        {
            errors.Add(new ValidationError(nameof(Company.Cnpj), "Informe o CNPJ."));
        }
        else if (!Cnpj.IsValid(company.Cnpj))
        {
            errors.Add(new ValidationError(nameof(Company.Cnpj), "CNPJ inválido. Confira os dígitos."));
        }

        if (company.LegalName.Length == 0)
        {
            errors.Add(new ValidationError(nameof(Company.LegalName), "Informe a razão social."));
        }
        else if (company.LegalName.Length > LegalNameMaxLength)
        {
            errors.Add(new ValidationError(nameof(Company.LegalName), $"A razão social aceita até {LegalNameMaxLength} caracteres."));
        }

        if (!Enum.IsDefined(company.TaxRegime))
        {
            errors.Add(new ValidationError(nameof(Company.TaxRegime), "Selecione o regime tributário."));
        }

        if (company.Rbt12 is < 0)
        {
            errors.Add(new ValidationError(nameof(Company.Rbt12), "O RBT12 não pode ser negativo."));
        }
        else if (company.Rbt12 > Rbt12Max)
        {
            errors.Add(new ValidationError(nameof(Company.Rbt12), "O RBT12 informado é grande demais."));
        }
        else if (HasMoreThanTwoDecimals(company.Rbt12))
        {
            errors.Add(new ValidationError(nameof(Company.Rbt12), "O RBT12 aceita até duas casas decimais."));
        }

        if (company.PresumedProfitRate is < 0 or > 100)
        {
            errors.Add(new ValidationError(nameof(Company.PresumedProfitRate), "A presunção deve ficar entre 0% e 100%."));
        }
        else if (HasMoreThanTwoDecimals(company.PresumedProfitRate))
        {
            errors.Add(new ValidationError(nameof(Company.PresumedProfitRate), "A presunção aceita até duas casas decimais."));
        }

        return errors;
    }

    private static void ClearInapplicableFields(Company company)
    {
        if (company.TaxRegime != TaxRegime.SimplesNacional)
        {
            company.Annex = null;
            company.Rbt12 = null;
        }

        if (company.TaxRegime != TaxRegime.LucroPresumido)
        {
            company.PresumedProfitRate = null;
        }
    }

    private static bool HasMoreThanTwoDecimals(decimal? value) => value is { } number && decimal.Round(number, 2) != number;

    private static bool ContainsText(string text, string search) =>
        CultureInfo.CurrentCulture.CompareInfo.IndexOf(text, search, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;
}
