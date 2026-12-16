using ContabilDesk.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace ContabilDesk.Data;

public sealed class ContabilDeskContext(DbContextOptions<ContabilDeskContext> options) : DbContext(options)
{
    public DbSet<Company> Companies => Set<Company>();

    public DbSet<Setting> Settings => Set<Setting>();

    public DbSet<Notification> Notifications => Set<Notification>();

    public DbSet<Period> Periods => Set<Period>();

    public DbSet<Document> Documents => Set<Document>();

    public DbSet<Invoice> Invoices => Set<Invoice>();

    public DbSet<Issue> Issues => Set<Issue>();

    public DbSet<StatementEntry> StatementEntries => Set<StatementEntry>();

    public DbSet<JournalEntry> JournalEntries => Set<JournalEntry>();

    public DbSet<LedgerAccount> LedgerAccounts => Set<LedgerAccount>();

    public DbSet<KeywordRule> KeywordRules => Set<KeywordRule>();

    public DbSet<PayrollRecord> PayrollRecords => Set<PayrollRecord>();

    public DbSet<ProcessingRun> ProcessingRuns => Set<ProcessingRun>();

    public DbSet<ObligationDelivery> ObligationDeliveries => Set<ObligationDelivery>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ContabilDeskContext).Assembly);
    }
}
