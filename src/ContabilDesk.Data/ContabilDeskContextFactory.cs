using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace ContabilDesk.Data;

internal sealed class ContabilDeskContextFactory : IDesignTimeDbContextFactory<ContabilDeskContext>
{
    public ContabilDeskContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<ContabilDeskContext>()
            .UseSqlite("Data Source=design.db")
            .Options;

        return new ContabilDeskContext(options);
    }
}
