using ContabilDesk.Core.Entities;

namespace ContabilDesk.Core.Companies;

public interface ICompanyRepository
{
    Task<IReadOnlyList<Company>> ListAsync();

    Task<Company?> FindAsync(int id);

    Task<Company?> FindAsync(string cnpj);

    Task AddAsync(Company company);

    Task UpdateAsync(Company company);
}
