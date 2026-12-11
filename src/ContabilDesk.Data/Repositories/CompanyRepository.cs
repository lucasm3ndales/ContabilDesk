using ContabilDesk.Core.Companies;
using ContabilDesk.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace ContabilDesk.Data.Repositories;

public sealed class CompanyRepository(IDbContextFactory<ContabilDeskContext> contextFactory) : ICompanyRepository
{
    public async Task<IReadOnlyList<Company>> ListAsync()
    {
        await using var context = await contextFactory.CreateDbContextAsync();
        return await context.Companies.AsNoTracking().ToListAsync();
    }

    public async Task<Company?> FindAsync(int id)
    {
        await using var context = await contextFactory.CreateDbContextAsync();
        return await context.Companies.AsNoTracking().FirstOrDefaultAsync(company => company.Id == id);
    }

    public async Task<Company?> FindAsync(string cnpj)
    {
        await using var context = await contextFactory.CreateDbContextAsync();
        return await context.Companies.AsNoTracking().FirstOrDefaultAsync(company => company.Cnpj == cnpj);
    }

    public async Task AddAsync(Company company)
    {
        await using var context = await contextFactory.CreateDbContextAsync();
        context.Companies.Add(company);
        await context.SaveChangesAsync();
    }

    public async Task UpdateAsync(Company company)
    {
        await using var context = await contextFactory.CreateDbContextAsync();
        context.Companies.Update(company);
        await context.SaveChangesAsync();
    }
}
