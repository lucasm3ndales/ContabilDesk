using ContabilDesk.Core.Accounting;
using ContabilDesk.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ContabilDesk.Data.Configurations;

internal sealed class LedgerAccountConfiguration : IEntityTypeConfiguration<LedgerAccount>
{
    public void Configure(EntityTypeBuilder<LedgerAccount> builder)
    {
        builder.ToTable("LedgerAccounts");

        builder.HasKey(account => account.Id);

        builder.Property(account => account.Code).IsRequired().HasMaxLength(LedgerService.CodeMaxLength);
        builder.HasIndex(account => account.Code).IsUnique();

        builder.Property(account => account.Name).IsRequired().HasMaxLength(LedgerService.NameMaxLength);
    }
}
