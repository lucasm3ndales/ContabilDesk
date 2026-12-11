using ContabilDesk.Core.Companies;
using ContabilDesk.Core.Entities;

namespace ContabilDesk.Tests.Shared;

public sealed class FakeCompanyRepository : ICompanyRepository
{
    private readonly List<Company> _companies = [];
    private int _nextId = 1;

    public IReadOnlyList<Company> Stored => _companies;

    public Exception? FailWith { get; set; }

    public Task<IReadOnlyList<Company>> ListAsync()
    {
        ThrowIfFailing();
        return Task.FromResult<IReadOnlyList<Company>>(_companies.Select(company => company.Clone()).ToList());
    }

    public Task<Company?> FindAsync(int id) =>
        Task.FromResult(_companies.FirstOrDefault(company => company.Id == id)?.Clone());

    public Task<Company?> FindAsync(string cnpj) =>
        Task.FromResult(_companies.FirstOrDefault(company => company.Cnpj == cnpj)?.Clone());

    public Task AddAsync(Company company)
    {
        ThrowIfFailing();
        company.Id = _nextId++;
        _companies.Add(company.Clone());
        return Task.CompletedTask;
    }

    public Task UpdateAsync(Company company)
    {
        ThrowIfFailing();
        var index = _companies.FindIndex(stored => stored.Id == company.Id);
        _companies[index] = company.Clone();
        return Task.CompletedTask;
    }

    private void ThrowIfFailing()
    {
        if (FailWith is not null)
        {
            throw FailWith;
        }
    }
}
