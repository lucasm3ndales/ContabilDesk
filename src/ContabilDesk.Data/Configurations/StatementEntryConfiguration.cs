using ContabilDesk.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ContabilDesk.Data.Configurations;

internal sealed class StatementEntryConfiguration : IEntityTypeConfiguration<StatementEntry>
{
    public void Configure(EntityTypeBuilder<StatementEntry> builder)
    {
        builder.ToTable("StatementEntries");

        builder.HasKey(entry => entry.Id);

        builder.Property(entry => entry.Description).IsRequired().HasMaxLength(300);
        builder.Property(entry => entry.Amount).HasPrecision(18, 2);
        builder.Property(entry => entry.Kind).HasConversion<string>().HasMaxLength(10);
        builder.Property(entry => entry.Source).HasConversion<string>().HasMaxLength(10);
        builder.Property(entry => entry.Classification).HasConversion<string>().HasMaxLength(20);
        builder.Property(entry => entry.ExternalId).IsRequired().HasMaxLength(100);
        builder.Property(entry => entry.Category).IsRequired().HasMaxLength(100);
        builder.Property(entry => entry.AccountCode).IsRequired().HasMaxLength(30);

        builder.HasIndex(entry => entry.PeriodId);

        builder.HasOne<Document>().WithMany().HasForeignKey(entry => entry.DocumentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Period>().WithMany().HasForeignKey(entry => entry.PeriodId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Invoice>().WithMany().HasForeignKey(entry => entry.InvoiceId).OnDelete(DeleteBehavior.SetNull);
    }
}
