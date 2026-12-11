using ContabilDesk.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ContabilDesk.Data.Configurations;

internal sealed class JournalEntryConfiguration : IEntityTypeConfiguration<JournalEntry>
{
    public void Configure(EntityTypeBuilder<JournalEntry> builder)
    {
        builder.ToTable("JournalEntries");

        builder.HasKey(entry => entry.Id);

        builder.Property(entry => entry.DebitAccount).IsRequired().HasMaxLength(30);
        builder.Property(entry => entry.CreditAccount).IsRequired().HasMaxLength(30);
        builder.Property(entry => entry.Amount).HasPrecision(18, 2);
        builder.Property(entry => entry.Description).IsRequired().HasMaxLength(500);
        builder.Property(entry => entry.Note).IsRequired().HasMaxLength(500);

        builder.HasIndex(entry => entry.PeriodId);

        builder.HasOne<Period>().WithMany().HasForeignKey(entry => entry.PeriodId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<StatementEntry>().WithMany().HasForeignKey(entry => entry.StatementEntryId).OnDelete(DeleteBehavior.SetNull);
    }
}
